using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Utils;

namespace LocalImageViewer.Services;

public class ImageScanService
{
    public const int DefaultBatchSize = 200;
    private const int InvalidationBatchSize = 500;

    private readonly ImageRepository _imageRepo;
    private readonly FileDiscoveryService _discovery;

    public ImageScanService(ImageRepository imageRepo, FileDiscoveryService discovery = null)
    {
        _imageRepo = imageRepo;
        _discovery = discovery ?? new FileDiscoveryService();
    }

    public static string NormalizeFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return folder;
        string full = Path.GetFullPath(folder);
        string root = Path.GetPathRoot(full);
        return string.Equals(full, root, StringComparison.OrdinalIgnoreCase)
            ? full
            : full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public List<ImageItem> Scan(string folder, Action<int, int> reportProgress = null, CancellationToken ct = default)
    {
        var result = Scan(folder, new ScanOptions { IncludeSubfolders = false, CollectItems = true }, reportProgress, ct);
        return result.Items ?? new List<ImageItem>();
    }

    public ScanResult Scan(string folder, ScanOptions options, Action<int, int> reportProgress = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            throw new DirectoryNotFoundException("文件夹不存在：" + folder);

        options ??= new ScanOptions();
        string fullFolder = NormalizeFolder(folder);
        ct.ThrowIfCancellationRequested();

        var result = new ScanResult
        {
            Items = options.CollectItems ? new List<ImageItem>() : null
        };

        var existing = new Dictionary<string, ImageItem>(StringComparer.OrdinalIgnoreCase);
        if (options.CollectItems)
        {
            foreach (var row in _imageRepo.GetByFolderPrefix(fullFolder)) existing[row.FilePath] = row;
        }
        else
        {
            foreach (var row in _imageRepo.GetScanSnapshot(fullFolder)) existing[row.FilePath] = row;
        }
        ct.ThrowIfCancellationRequested();

        FileDiscoveryService.DiscoveryResult discovery = _discovery.Discover(fullFolder, options.IncludeSubfolders, ct);
        result.FailedDirectories.AddRange(discovery.FailedDirectories);
        result.SkippedLinkCount = discovery.SkippedLinks;
        List<string> files = discovery.Files;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var batch = new ImageBatch();

        void FlushPending()
        {
            if (batch.IsEmpty) return;
            _imageRepo.ApplyBatch(batch);
            result.WriteBatchCount++;
            batch = new ImageBatch();
        }

        int index = 0;
        foreach (string path in files)
        {
            if (ct.IsCancellationRequested)
            {
                FlushPending();
                ct.ThrowIfCancellationRequested();
            }

            reportProgress?.Invoke(++index, files.Count);

            if (seen.Contains(path) || kept.Contains(path)) continue;

            FileInfo fi;
            try { fi = new FileInfo(path); }
            catch { continue; }
            if (!fi.Exists) continue;

            DateTime lastModified = fi.LastWriteTime;

            if (existing.TryGetValue(path, out ImageItem row))
            {
                bool changed = row.FileSize != fi.Length
                               || Math.Abs((row.LastModified - lastModified).TotalSeconds) >= 1
                               || !row.IsAvailable;

                if (!changed)
                {
                    seen.Add(path);
                    result.UnchangedCount++;
                    result.AvailableCount++;
                    if (result.Items != null) result.Items.Add(row);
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
                    batch.Updates.Add(row);
                    seen.Add(path);
                    result.UpdatedCount++;
                    result.AvailableCount++;
                    if (result.Items != null) result.Items.Add(row);
                }
                else
                {
                    kept.Add(path);
                    result.KeptUnreadableCount++;
                    if (row.IsAvailable)
                    {
                        result.AvailableCount++;
                        if (result.Items != null) result.Items.Add(row);
                    }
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
                    batch.Inserts.Add(item);
                    seen.Add(path);
                    result.InsertedCount++;
                    result.AvailableCount++;
                    if (result.Items != null) result.Items.Add(item);
                }
                else
                {
                    kept.Add(path);
                    result.KeptUnreadableCount++;
                }
            }

            if (batch.Inserts.Count + batch.Updates.Count >= DefaultBatchSize) FlushPending();
        }

        FlushPending();
        ct.ThrowIfCancellationRequested();

        var failedPrefixes = result.FailedDirectories
            .Select(d => d.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar)
            .ToList();
        string folderPrefix = fullFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        var stale = new List<int>();
        foreach (var kv in existing)
        {
            ImageItem row = kv.Value;
            if (seen.Contains(kv.Key) || kept.Contains(kv.Key)) continue;
            if (!row.IsAvailable) continue;
            if (!FileInScope(kv.Key, folderPrefix, options.IncludeSubfolders)) continue;
            if (failedPrefixes.Any(p => kv.Key.StartsWith(p, StringComparison.OrdinalIgnoreCase))) continue;
            stale.Add(row.ImageId);
        }

        for (int start = 0; start < stale.Count; start += InvalidationBatchSize)
        {
            ct.ThrowIfCancellationRequested();
            var invalidationBatch = new ImageBatch();
            int end = Math.Min(stale.Count, start + InvalidationBatchSize);
            for (int i = start; i < end; i++) invalidationBatch.UnavailableIds.Add(stale[i]);
            _imageRepo.ApplyBatch(invalidationBatch);
            result.WriteBatchCount++;
            result.MarkedUnavailableCount += invalidationBatch.UnavailableIds.Count;
        }

        return result;
    }

    private static bool FileInScope(string filePath, string folderPrefix, bool includeSubfolders)
    {
        if (!filePath.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase)) return false;
        if (includeSubfolders) return true;
        string rest = filePath.Substring(folderPrefix.Length);
        return rest.IndexOf(Path.DirectorySeparatorChar) < 0 && rest.IndexOf(Path.AltDirectorySeparatorChar) < 0;
    }
}
