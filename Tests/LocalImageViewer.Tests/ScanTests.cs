using System.Diagnostics;
using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Services;

namespace LocalImageViewer.Tests;

internal static class ScanTests
{
    public static void Run(ImageRepository repo, ImageQueryService queryService)
    {
        RecursiveTests(repo, queryService);
        CancelTests(repo);
        LoopTests(repo);
        PartialFailureTests(repo, queryService);
        SkippedLinkProtectionTests(repo, queryService);
        MetadataFaultTests(repo, queryService);
    }

    private static ImageQuery Query(string folder, bool recursive) => new()
    {
        Scope = ImageScope.Folder,
        Folder = folder,
        IncludeSubfolders = recursive
    };

    private static string Names(System.Collections.Generic.List<ImageItem> items) =>
        string.Join(",", items.Select(x => x.FileName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

    private static void RecursiveTests(ImageRepository repo, ImageQueryService svc)
    {
        string root = TestEnv.RecDir;
        TestEnv.DeleteDir(root);
        TestEnv.MakePng(Path.Combine(root, "top1.png"), 16, 16);
        TestEnv.MakePng(Path.Combine(root, "top2.png"), 20, 20);
        TestEnv.MakePng(Path.Combine(root, "sub1", "s1a.png"), 24, 24);
        TestEnv.MakePng(Path.Combine(root, "sub1", "s1b.png"), 28, 28);
        TestEnv.MakePng(Path.Combine(root, "sub1", "nested", "n1.png"), 32, 32);
        TestEnv.MakePng(Path.Combine(root, "sub2", "s2a.png"), 36, 36);

        var scan = new ImageScanService(repo);

        var topOnly = scan.Scan(root, new ScanOptions { IncludeSubfolders = false });
        var rowsTop = repo.GetByFolderPrefix(root);
        TestEnv.Check("recursive：仅当前文件夹扫描索引 2 张",
            topOnly.AvailableCount == 2 && topOnly.InsertedCount == 2 && rowsTop.Count == 2,
            $"available={topOnly.AvailableCount} inserted={topOnly.InsertedCount} rows={rowsTop.Count}");
        TestEnv.Check("recursive：仅当前文件夹视图只含顶层图片",
            svc.Count(Query(root, false)) == 2
            && Names(svc.QueryPage(Query(root, false), 0, 100)) == "top1.png,top2.png");

        var recScan = scan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        var rowsRec = repo.GetByFolderPrefix(root);
        TestEnv.Check("recursive：递归扫描索引全部 6 张",
            recScan.AvailableCount == 6 && recScan.InsertedCount == 4 && recScan.UnchangedCount == 2
            && rowsRec.Count == 6 && rowsRec.All(x => x.IsAvailable),
            $"available={recScan.AvailableCount} inserted={recScan.InsertedCount} unchanged={recScan.UnchangedCount} rows={rowsRec.Count}");
        TestEnv.Check("recursive：递归视图 6 张且仅当前文件夹视图仍为 2 张",
            svc.Count(Query(root, true)) == 6 && svc.Count(Query(root, false)) == 2,
            $"rec={svc.Count(Query(root, true))} top={svc.Count(Query(root, false))}");
        TestEnv.Check("recursive：子目录图片可按名称/元数据筛选",
            svc.Count(new ImageQuery { Scope = ImageScope.Folder, Folder = root, IncludeSubfolders = true, MinWidth = 32 }) == 2
            && Names(svc.QueryPage(new ImageQuery { Scope = ImageScope.Folder, Folder = root, IncludeSubfolders = true, Keyword = "s1" }, 0, 100)) == "s1a.png,s1b.png");

        var recAgain = scan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        TestEnv.Check("recursive：重复递归扫描全部未变化",
            recAgain.AvailableCount == 6 && recAgain.InsertedCount == 0 && recAgain.UpdatedCount == 0
            && recAgain.UnchangedCount == 6 && recAgain.MarkedUnavailableCount == 0,
            $"available={recAgain.AvailableCount} unchanged={recAgain.UnchangedCount}");

        var topAgain = scan.Scan(root, new ScanOptions { IncludeSubfolders = false });
        var rowsAfterTop = repo.GetByFolderPrefix(root);
        TestEnv.Check("recursive：仅扫描顶层不使子目录索引失效",
            topAgain.AvailableCount == 2 && topAgain.MarkedUnavailableCount == 0
            && rowsAfterTop.Count == 6 && rowsAfterTop.All(x => x.IsAvailable),
            $"marked={topAgain.MarkedUnavailableCount} rows={rowsAfterTop.Count} available={rowsAfterTop.Count(x => x.IsAvailable)}");

        TestEnv.MakePng(Path.Combine(root, "sub1", "nested", "n2.png"), 40, 40);
        var added = scan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        TestEnv.Check("recursive：新增子目录图片被增量索引",
            added.AvailableCount == 7 && added.InsertedCount == 1, $"available={added.AvailableCount} inserted={added.InsertedCount}");

        File.Delete(Path.Combine(root, "sub2", "s2a.png"));
        var removed = scan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        var stale = repo.GetByFolderPrefix(root).FirstOrDefault(x => x.FileName == "s2a.png");
        TestEnv.Check("recursive：删除子目录图片标记不可用",
            removed.AvailableCount == 6 && removed.MarkedUnavailableCount == 1
            && stale != null && !stale.IsAvailable,
            $"available={removed.AvailableCount} marked={removed.MarkedUnavailableCount}");

        var progress = new List<(int done, int total)>();
        scan.Scan(root, new ScanOptions { IncludeSubfolders = true }, (d, t) => progress.Add((d, t)));
        bool progressOk = progress.Count == 6
                          && progress.Last().total == 6
                          && progress.Last().done == 6
                          && progress.Select((p, i) => p.done == i + 1).All(x => x);
        TestEnv.Check("recursive：进度反映已处理文件数量（含子目录）", progressOk,
            $"calls={progress.Count} last={(progress.Count > 0 ? progress[^1].ToString() : "-")}");

        var rowsFinal = repo.GetByFolderPrefix(root);
        TestEnv.Check("recursive：同一路径重复扫描不产生重复记录",
            rowsFinal.Select(x => x.FilePath.ToLowerInvariant()).Distinct().Count() == rowsFinal.Count);
    }

    private static void CancelTests(ImageRepository repo)
    {
        string dir = Path.Combine(TestEnv.Root, "cancel_new");
        TestEnv.DeleteDir(dir);
        for (int i = 1; i <= 10; i++) TestEnv.MakePng(Path.Combine(dir, $"n{i:00}.png"), 12, 12);

        var scan = new ImageScanService(repo);
        var cts = new CancellationTokenSource();
        bool threw = false;
        try
        {
            scan.Scan(dir, new ScanOptions(), (done, total) =>
            {
                if (done >= 3) cts.Cancel();
            }, cts.Token);
        }
        catch (OperationCanceledException) { threw = true; }
        var rows = repo.GetByFolderPrefix(dir);
        TestEnv.Check("cancel：中途取消停止后续写入且保留已完成批次",
            threw && rows.Count == 3 && rows.All(x => x.IsAvailable), $"threw={threw} rows={rows.Count}");

        string dir2 = Path.Combine(TestEnv.Root, "cancel_cleanup");
        TestEnv.DeleteDir(dir2);
        for (int i = 1; i <= 8; i++) TestEnv.MakePng(Path.Combine(dir2, $"k{i:00}.png"), 12, 12);
        var full = scan.Scan(dir2, new ScanOptions());
        string victim = Path.Combine(dir2, "k06.png");
        File.Delete(victim);
        var cleanupCts = new CancellationTokenSource();
        bool cleanupThrew = false;
        try
        {
            scan.Scan(dir2, new ScanOptions(), (done, total) =>
            {
                if (done >= 4) cleanupCts.Cancel();
            }, cleanupCts.Token);
        }
        catch (OperationCanceledException) { cleanupThrew = true; }
        var victimRow = repo.GetByFolderPrefix(dir2).FirstOrDefault(x => x.FileName == "k06.png");
        TestEnv.Check("cancel：取消扫描时不执行失效清理（未扫描文件不误标不可用）",
            full.AvailableCount == 8 && cleanupThrew && victimRow != null && victimRow.IsAvailable,
            $"threw={cleanupThrew} available={victimRow?.IsAvailable}");
    }

    private static void LoopTests(ImageRepository repo)
    {
        string root = Path.Combine(TestEnv.Root, "loopcase");
        TestEnv.DeleteDir(root);
        TestEnv.MakePng(Path.Combine(root, "f1.png"), 16, 16);
        TestEnv.MakePng(Path.Combine(root, "inner", "f2.png"), 18, 18);
        string link = Path.Combine(root, "looplink");
        bool junctionCreated = false;
        try
        {
            var psi = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{root}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(psi);
            p.WaitForExit(5000);
            junctionCreated = Directory.Exists(link) && (File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            junctionCreated = false;
        }

        try
        {
            if (junctionCreated)
            {
                var scan = new ImageScanService(repo);
                var result = scan.Scan(root, new ScanOptions { IncludeSubfolders = true });
                TestEnv.Check("loop：目录联接（reparse point）被跳过且不会循环扫描",
                    result.SkippedLinkCount >= 1 && result.AvailableCount == 2 && repo.GetByFolderPrefix(root).Count == 2,
                    $"skipped={result.SkippedLinkCount} available={result.AvailableCount}");
            }
            else
            {
                var fakeLink = Path.GetFullPath(Path.Combine(root, "inner"));
                var discovery = new FileDiscoveryService(getAttributes: path =>
                    string.Equals(Path.GetFullPath(path), fakeLink, StringComparison.OrdinalIgnoreCase)
                        ? FileAttributes.Directory | FileAttributes.ReparsePoint
                        : File.GetAttributes(path));
                var scan = new ImageScanService(repo, discovery);
                var result = scan.Scan(root, new ScanOptions { IncludeSubfolders = true });
                TestEnv.Check("loop：模拟 reparse point 目录被跳过", result.SkippedLinkCount == 1 && result.AvailableCount == 1,
                    $"skipped={result.SkippedLinkCount} available={result.AvailableCount}");
            }
        }
        finally
        {
            if (junctionCreated)
            {
                try
                {
                    var psi = new ProcessStartInfo("cmd.exe", $"/c rmdir \"{link}\"") { CreateNoWindow = true, UseShellExecute = false };
                    using var p = Process.Start(psi);
                    p.WaitForExit(5000);
                }
                catch { }
            }
        }

        if (junctionCreated)
        {
            TestEnv.Check("loop：移除联接后原目录文件仍存在",
                File.Exists(Path.Combine(root, "f1.png")) && File.Exists(Path.Combine(root, "inner", "f2.png")));
        }
    }

    private static void PartialFailureTests(ImageRepository repo, ImageQueryService svc)
    {
        string root = Path.Combine(TestEnv.Root, "partial");
        TestEnv.DeleteDir(root);
        TestEnv.MakePng(Path.Combine(root, "p_ok1.png"), 16, 16);
        TestEnv.MakePng(Path.Combine(root, "sub1", "p_in1.png"), 20, 20);
        TestEnv.MakePng(Path.Combine(root, "sub1", "p_in2.png"), 22, 22);
        TestEnv.MakePng(Path.Combine(root, "sub2", "p_ok2.png"), 24, 24);

        var realScan = new ImageScanService(repo);
        var initial = realScan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        TestEnv.Check("partial：初始递归扫描 4 张", initial.AvailableCount == 4 && repo.GetByFolderPrefix(root).Count == 4);

        File.Delete(Path.Combine(root, "sub1", "p_in2.png"));
        TestEnv.MakePng(Path.Combine(root, "sub2", "p_new.png"), 26, 26);

        string blockedDir = Path.GetFullPath(Path.Combine(root, "sub1"));
        var discovery = new FileDiscoveryService(
            enumerateFiles: dir => string.Equals(Path.GetFullPath(dir), blockedDir, StringComparison.OrdinalIgnoreCase)
                ? throw new UnauthorizedAccessException("模拟无权限目录")
                : Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly),
            enumerateDirectories: dir => Directory.EnumerateDirectories(dir, "*", SearchOption.TopDirectoryOnly),
            getAttributes: File.GetAttributes);
        var partialScan = new ImageScanService(repo, discovery);
        var res = partialScan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        var rows = repo.GetByFolderPrefix(root).ToDictionary(x => x.FileName, x => x);

        TestEnv.Check("partial：无权限子目录被报告为部分失败",
            res.IsPartial && res.FailedDirectories.Any(d => string.Equals(Path.GetFullPath(d), blockedDir, StringComparison.OrdinalIgnoreCase)),
            $"failed=[{string.Join(",", res.FailedDirectories)}]");

        TestEnv.Check("partial：其余可访问目录继续扫描并写入新图片",
            rows.ContainsKey("p_ok1.png") && rows.ContainsKey("p_ok2.png") && rows.ContainsKey("p_new.png")
            && rows["p_new.png"].IsAvailable,
            $"rows={rows.Count}");

        TestEnv.Check("partial：失败目录下的既有图片不被误标失效",
            rows["p_in1.png"].IsAvailable && rows["p_in2.png"].IsAvailable,
            $"in1={rows["p_in1.png"].IsAvailable} in2={rows["p_in2.png"].IsAvailable}");

        TestEnv.Check("partial：部分失败时视图仍可查询",
            svc.Count(Query(root, true)) == 5, $"count={svc.Count(Query(root, true))}");

        var recovered = realScan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        var rowsAfter = repo.GetByFolderPrefix(root).ToDictionary(x => x.FileName, x => x);
        TestEnv.Check("partial：恢复可访问后完整扫描正确清理缺失图片",
            !recovered.IsPartial && recovered.AvailableCount == 4 && recovered.MarkedUnavailableCount == 1
            && !rowsAfter["p_in2.png"].IsAvailable,
            $"available={recovered.AvailableCount} marked={recovered.MarkedUnavailableCount}");
    }

    private static void SkippedLinkProtectionTests(ImageRepository repo, ImageQueryService svc)
    {
        string root = Path.Combine(TestEnv.Root, "link_guard");
        TestEnv.DeleteDir(root);
        TestEnv.MakePng(Path.Combine(root, "top.png"), 16, 16);
        TestEnv.MakePng(Path.Combine(root, "normal", "keep.png"), 18, 18);
        TestEnv.MakePng(Path.Combine(root, "normal", "drop.png"), 20, 20);
        TestEnv.MakePng(Path.Combine(root, "linked", "l1.png"), 22, 22);
        TestEnv.MakePng(Path.Combine(root, "linked", "l2.png"), 24, 24);

        var realScan = new ImageScanService(repo);
        var initial = realScan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        TestEnv.Check("#12 初始递归扫描索引链接目录内图片",
            initial.AvailableCount == 5 && repo.GetByFolderPrefix(root).Count == 5,
            $"available={initial.AvailableCount} rows={repo.GetByFolderPrefix(root).Count}");

        string linkedDir = Path.GetFullPath(Path.Combine(root, "linked"));
        var discovery = new FileDiscoveryService(
            enumerateFiles: dir => Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly),
            enumerateDirectories: dir => Directory.EnumerateDirectories(dir, "*", SearchOption.TopDirectoryOnly),
            getAttributes: path => string.Equals(Path.GetFullPath(path), linkedDir, StringComparison.OrdinalIgnoreCase)
                ? FileAttributes.Directory | FileAttributes.ReparsePoint
                : File.GetAttributes(path));

        TestEnv.MakePng(Path.Combine(root, "normal", "fresh.png"), 26, 26);
        File.Delete(Path.Combine(root, "normal", "drop.png"));

        var scan = new ImageScanService(repo, discovery);
        var res = scan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        var rows = repo.GetByFolderPrefix(root).ToDictionary(x => x.FileName, x => x, StringComparer.OrdinalIgnoreCase);

        TestEnv.Check("#12 跳过链接目录被记录路径",
            res.SkippedLinkCount == 1 && res.SkippedLinkDirectories.Count == 1
            && string.Equals(Path.GetFullPath(res.SkippedLinkDirectories[0]), linkedDir, StringComparison.OrdinalIgnoreCase),
            $"skipped={res.SkippedLinkCount} dirs=[{string.Join(",", res.SkippedLinkDirectories)}]");

        TestEnv.Check("#12 链接目录下既有图片不因跳过而被误标不可用",
            rows.ContainsKey("l1.png") && rows.ContainsKey("l2.png")
            && rows["l1.png"].IsAvailable && rows["l2.png"].IsAvailable
            && res.MarkedUnavailableCount == 1,
            $"l1={rows.GetValueOrDefault("l1.png")?.IsAvailable} l2={rows.GetValueOrDefault("l2.png")?.IsAvailable} marked={res.MarkedUnavailableCount}");

        TestEnv.Check("#12 同级正常目录仍正常新增与失效标记",
            rows.ContainsKey("fresh.png") && rows["fresh.png"].IsAvailable && rows.ContainsKey("drop.png") && !rows["drop.png"].IsAvailable
            && rows["keep.png"].IsAvailable && rows["top.png"].IsAvailable,
            $"fresh={rows.GetValueOrDefault("fresh.png")?.IsAvailable} drop={rows.GetValueOrDefault("drop.png")?.IsAvailable}");

        TestEnv.Check("#12 跳过链接后视图仍可查询正常数量（链接内图片保持可用）",
            svc.Count(Query(root, true)) == 5, $"count={svc.Count(Query(root, true))}");

        var fullAgain = realScan.Scan(root, new ScanOptions { IncludeSubfolders = true });
        var rowsFull = repo.GetByFolderPrefix(root).ToDictionary(x => x.FileName, x => x, StringComparer.OrdinalIgnoreCase);
        TestEnv.Check("#12 恢复为普通目录后完整扫描结果一致",
            !fullAgain.IsPartial && fullAgain.SkippedLinkCount == 0 && fullAgain.AvailableCount == 5
            && rowsFull.Values.Count(x => x.IsAvailable) == 5,
            $"available={fullAgain.AvailableCount} skipped={fullAgain.SkippedLinkCount}");
    }

    private static ScannedFileInfo DefaultMeta(string path)
    {
        var fi = new FileInfo(path);
        if (!fi.Exists) return null;
        return new ScannedFileInfo
        {
            FileName = fi.Name,
            Extension = fi.Extension,
            Length = fi.Length,
            LastWriteTime = fi.LastWriteTime
        };
    }

    private static void MetadataFaultTests(ImageRepository repo, ImageQueryService svc)
    {
        string root = Path.Combine(TestEnv.Root, "metadata_fault");
        TestEnv.DeleteDir(root);
        string p1 = Path.Combine(root, "a1.png");
        string p2 = Path.Combine(root, "a2.png");
        string p3 = Path.Combine(root, "a3_gone.png");
        TestEnv.MakePng(p1, 16, 16);
        TestEnv.MakePng(p2, 18, 18);
        TestEnv.MakePng(p3, 20, 20);

        var realScan = new ImageScanService(repo);
        var initial = realScan.Scan(root, new ScanOptions());
        TestEnv.Check("#14 初始扫描 3 张", initial.AvailableCount == 3 && initial.InsertedCount == 3,
            $"available={initial.AvailableCount}");

        TestEnv.MakePng(Path.Combine(root, "ok_new.png"), 22, 22);
        File.WriteAllText(Path.Combine(root, "corrupt.png"), "not an image");

        var reader = new Func<string, ScannedFileInfo>(path =>
        {
            if (string.Equals(path, p1, StringComparison.OrdinalIgnoreCase))
                throw new IOException("模拟文件被占用/瞬时 I/O 错误");
            if (string.Equals(path, p2, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("模拟瞬时拒绝访问");
            if (string.Equals(path, p3, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(path);
                throw new FileNotFoundException("模拟扫描期间文件被删除", path);
            }
            return DefaultMeta(path);
        });
        var scan = new ImageScanService(repo, fileInfoReader: reader);
        ScanResult res = null;
        Exception fatal = null;
        try
        {
            res = scan.Scan(root, new ScanOptions { CollectItems = true });
        }
        catch (Exception ex)
        {
            fatal = ex;
        }

        var rows = repo.GetByFolderPrefix(root).ToDictionary(x => x.FileName, x => x, StringComparer.OrdinalIgnoreCase);
        TestEnv.Check("#14 单文件元数据读取异常不中断整次扫描",
            fatal == null && res != null && rows.ContainsKey("ok_new.png") && rows["ok_new.png"].IsAvailable,
            fatal != null ? fatal.GetType().Name + ": " + fatal.Message : $"available={res?.AvailableCount}");

        if (res != null)
        {
            TestEnv.Check("#14 已有索引瞬时读取失败不被标记不可用并计入结果",
                rows["a1.png"].IsAvailable && rows["a2.png"].IsAvailable
                && res.FailedMetadataCount == 2
                && res.FailedFilePaths.Count == 2
                && res.FailedFilePaths.Any(p => string.Equals(p, p1, StringComparison.OrdinalIgnoreCase))
                && res.FailedFilePaths.Any(p => string.Equals(p, p2, StringComparison.OrdinalIgnoreCase))
                && res.MarkedUnavailableCount == 1,
                $"a1={rows["a1.png"].IsAvailable} a2={rows["a2.png"].IsAvailable} failed={res.FailedMetadataCount} marked={res.MarkedUnavailableCount}");

            TestEnv.Check("#14 扫描期间消失的文件被单独计数并正常失效",
                res.DisappearedFileCount == 1
                && res.DisappearedFilePaths.Any(p => string.Equals(p, p3, StringComparison.OrdinalIgnoreCase))
                && !rows["a3_gone.png"].IsAvailable,
                $"disappeared={res.DisappearedFileCount} a3avail={rows["a3_gone.png"].IsAvailable}");

            TestEnv.Check("#14 图片解码失败单独计数且不影响其余图片",
                res.DecodeFailedCount == 1 && res.InsertedCount == 1 && res.UpdatedCount == 0
                && !rows.ContainsKey("corrupt.png")
                && res.Items != null && res.Items.Select(x => x.FileName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .SequenceEqual(new[] { "a1.png", "a2.png", "ok_new.png" }),
                $"decode={res.DecodeFailedCount} inserted={res.InsertedCount} updated={res.UpdatedCount} items={(res.Items == null ? "null" : string.Join(",", res.Items.Select(x => x.FileName)))}");

            TestEnv.Check("#14 瞬时失败图片仍在可用结果中并可查询",
                res.AvailableCount == 3 && svc.Count(Query(root, false)) == 3,
                $"available={res.AvailableCount} count={svc.Count(Query(root, false))}");
        }

        var recover = realScan.Scan(root, new ScanOptions());
        var rows2 = repo.GetByFolderPrefix(root).ToDictionary(x => x.FileName, x => x, StringComparer.OrdinalIgnoreCase);
        TestEnv.Check("#14 故障恢复后重扫稳定（无重复写入与误失效）",
            recover.FailedMetadataCount == 0 && recover.DisappearedFileCount == 0 && recover.DecodeFailedCount == 1
            && recover.UnchangedCount == 3 && recover.InsertedCount == 0 && recover.UpdatedCount == 0
            && recover.MarkedUnavailableCount == 0
            && rows2["a1.png"].IsAvailable && rows2["a2.png"].IsAvailable && !rows2["a3_gone.png"].IsAvailable,
            $"unchanged={recover.UnchangedCount} inserted={recover.InsertedCount} updated={recover.UpdatedCount} marked={recover.MarkedUnavailableCount} decode={recover.DecodeFailedCount}");
    }
}
