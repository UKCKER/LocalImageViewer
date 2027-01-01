using System.Diagnostics;
using System.Text;
using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Services;
using LocalImageViewer.Utils;

namespace LocalImageViewer.Tests;

internal static class Bench
{
    private sealed class LegacyCounts
    {
        public int Inserted;
        public int Updated;
        public int Unavailable;
        public int Available;
        public long ElapsedMs;
        public int DbConnections => 1 + Inserted + Updated + Unavailable;
    }

    public static void Run(string outputPath = null)
    {
        var lines = new List<string>();
        void Out(string s)
        {
            Console.WriteLine(s);
            lines.Add(s);
        }

        TestEnv.CleanupAllRowsAndTags();
        TestEnv.DeleteDir(TestEnv.BenchDir);
        Directory.CreateDirectory(TestEnv.BenchDir);
        string template = Path.Combine(TestEnv.BenchDir, "_template.png");
        TestEnv.MakePng(template, 8, 8);

        Out("扫描性能对比（首次扫描 / 重复扫描）");
        Out($"测试时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Out("优化前：逐张打开连接执行 Insert/Update/SetAvailable（原实现逻辑）");
        Out("优化后：ImageScanService 批次写入（每批最多 200 条，单事务 + SqlBulkCopy 临时表）");
        Out("");

        foreach (int count in new[] { 1000, 10000 })
        {
            string dir = Path.Combine(TestEnv.BenchDir, count.ToString());
            Directory.CreateDirectory(dir);
            var swGen = Stopwatch.StartNew();
            for (int i = 1; i <= count; i++)
                File.Copy(template, Path.Combine(dir, $"img_{i:00000}.png"), overwrite: true);
            swGen.Stop();

            var repo = new ImageRepository();
            Out($"===== {count} 张图片（准备文件 {swGen.ElapsedMilliseconds} ms） =====");

            // ---------- 优化前 ----------
            TestEnv.DeleteRowsUnder(dir);
            var legacyFirst = LegacyScan(repo, dir);
            int legacyFirstRows = CountRows(dir);
            int legacyFirstAvail = CountAvailable(dir);
            var legacyRepeat = LegacyScan(repo, dir);
            int legacyRepeatRows = CountRows(dir);
            Out($"[优化前] 首次扫描：{legacyFirst.ElapsedMs} ms，新增 {legacyFirst.Inserted}，结果 {legacyFirst.Available}，" +
                $"数据库连接 {legacyFirst.DbConnections} 次，索引行 {legacyFirstRows}（可用 {legacyFirstAvail}）");
            Out($"[优化前] 重复扫描：{legacyRepeat.ElapsedMs} ms，新增 {legacyRepeat.Inserted}，更新 {legacyRepeat.Updated}，" +
                $"未变化 {legacyRepeat.Available}，数据库连接 {legacyRepeat.DbConnections} 次，索引行 {legacyRepeatRows}");

            // ---------- 优化后 ----------
            TestEnv.DeleteRowsUnder(dir);
            var scan = new ImageScanService(repo);
            var sw = Stopwatch.StartNew();
            var newFirst = scan.Scan(dir, new ScanOptions { IncludeSubfolders = false });
            sw.Stop();
            int newFirstRows = CountRows(dir);
            int newFirstAvail = CountAvailable(dir);
            int batchSize = ImageScanService.DefaultBatchSize;
            Out($"[优化后] 首次扫描：{sw.ElapsedMilliseconds} ms，新增 {newFirst.InsertedCount}，结果 {newFirst.AvailableCount}，" +
                $"写入批次 {newFirst.WriteBatchCount}（每批≤{batchSize} 条），数据库连接 {1 + newFirst.WriteBatchCount} 次，" +
                $"索引行 {newFirstRows}（可用 {newFirstAvail}）");

            sw.Restart();
            var newRepeat = scan.Scan(dir, new ScanOptions { IncludeSubfolders = false });
            sw.Stop();
            int newRepeatRows = CountRows(dir);
            Out($"[优化后] 重复扫描：{sw.ElapsedMilliseconds} ms，新增 {newRepeat.InsertedCount}，更新 {newRepeat.UpdatedCount}，" +
                $"未变化 {newRepeat.UnchangedCount}，写入批次 {newRepeat.WriteBatchCount}，数据库连接 {1 + newRepeat.WriteBatchCount} 次，" +
                $"索引行 {newRepeatRows}");

            bool consistent = legacyFirstRows == count && legacyFirstAvail == count
                              && legacyRepeatRows == count
                              && newFirstRows == count && newFirstAvail == count
                              && newRepeatRows == count;
            Out($"一致性：{(consistent ? "PASS" : "FAIL")}（首次/重复扫描结果数量均为 {count}）");
            Out("");

            TestEnv.DeleteRowsUnder(dir);
            TestEnv.DeleteDir(dir);
        }

        try { File.Delete(template); } catch { }
        TestEnv.DeleteDir(TestEnv.BenchDir);

        string outPath = string.IsNullOrWhiteSpace(outputPath)
            ? Path.Combine(Directory.GetCurrentDirectory(), "benchmark_result.txt")
            : Path.GetFullPath(outputPath);
        File.WriteAllLines(outPath, lines, new UTF8Encoding(true));
        Console.WriteLine("已写入：" + outPath);
    }

    private static int CountRows(string dir) => TestEnv.ScalarInt(
        @"SELECT COUNT(*) FROM dbo.ImageIndex WHERE FilePath LIKE @p ESCAPE '\';", ("@p", TestEnv.EscapeLike(dir + "\\") + "%"));

    private static int CountAvailable(string dir) => TestEnv.ScalarInt(
        @"SELECT COUNT(*) FROM dbo.ImageIndex WHERE IsAvailable = 1 AND FilePath LIKE @p ESCAPE '\';", ("@p", TestEnv.EscapeLike(dir + "\\") + "%"));

    private static LegacyCounts LegacyScan(ImageRepository repo, string folder)
    {
        var sw = Stopwatch.StartNew();
        var counts = new LegacyCounts();

        string fullFolder = ImageScanService.NormalizeFolder(folder);
        var existing = new Dictionary<string, ImageItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in repo.GetByFolderPrefix(fullFolder)) existing[row.FilePath] = row;

        var files = Directory.EnumerateFiles(fullFolder, "*", SearchOption.TopDirectoryOnly)
                             .Where(ImageLoader.IsSupportedExtension)
                             .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                             .ToList();

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string path in files)
        {
            if (seen.Contains(path) || kept.Contains(path)) continue;
            FileInfo fi;
            try { fi = new FileInfo(path); }
            catch { continue; }
            if (!fi.Exists) continue;
            DateTime lastModified = fi.LastWriteTime;

            if (existing.TryGetValue(path, out var row))
            {
                bool changed = row.FileSize != fi.Length
                               || Math.Abs((row.LastModified - lastModified).TotalSeconds) >= 1
                               || !row.IsAvailable;
                if (!changed)
                {
                    seen.Add(path);
                    counts.Available++;
                    continue;
                }
                if (ImageLoader.TryGetSize(path, out int w, out int h))
                {
                    row.FileSize = fi.Length;
                    row.Width = w;
                    row.Height = h;
                    row.LastModified = lastModified;
                    row.Extension = fi.Extension.ToLowerInvariant();
                    row.FileName = fi.Name;
                    row.IsAvailable = true;
                    repo.Update(row);
                    counts.Updated++;
                    counts.Available++;
                    seen.Add(path);
                }
                else
                {
                    kept.Add(path);
                    if (row.IsAvailable) counts.Available++;
                }
            }
            else
            {
                if (ImageLoader.TryGetSize(path, out int w, out int h))
                {
                    var item = new ImageItem
                    {
                        FilePath = path,
                        FileName = fi.Name,
                        Extension = fi.Extension.ToLowerInvariant(),
                        FileSize = fi.Length,
                        Width = w,
                        Height = h,
                        LastModified = lastModified,
                        IsAvailable = true
                    };
                    item.ImageId = repo.Insert(item);
                    counts.Inserted++;
                    counts.Available++;
                    seen.Add(path);
                }
                else
                {
                    kept.Add(path);
                }
            }
        }

        foreach (var kv in existing)
        {
            if (!seen.Contains(kv.Key) && !kept.Contains(kv.Key) && kv.Value.IsAvailable)
            {
                repo.SetAvailable(kv.Value.ImageId, false);
                counts.Unavailable++;
            }
        }

        sw.Stop();
        counts.ElapsedMs = sw.ElapsedMilliseconds;
        return counts;
    }
}
