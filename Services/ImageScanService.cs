using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Utils;

namespace LocalImageViewer.Services;

public class ImageScanService
{
    private readonly ImageRepository _imageRepo;

    public ImageScanService(ImageRepository imageRepo)
    {
        _imageRepo = imageRepo;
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
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            throw new DirectoryNotFoundException("文件夹不存在：" + folder);

        string fullFolder = NormalizeFolder(folder);
        ct.ThrowIfCancellationRequested();

        var existing = new Dictionary<string, ImageItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _imageRepo.GetByFolderPrefix(fullFolder))
            existing[row.FilePath] = row;

        ct.ThrowIfCancellationRequested();

        var files = Directory.EnumerateFiles(fullFolder, "*", SearchOption.TopDirectoryOnly)
                             .Where(ImageLoader.IsSupportedExtension)
                             .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                             .ToList();

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<ImageItem>();
        int index = 0;

        foreach (string path in files)
        {
            ct.ThrowIfCancellationRequested();
            reportProgress?.Invoke(++index, files.Count);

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
                    result.Add(row);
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
                    _imageRepo.Update(row);
                    seen.Add(path);
                    result.Add(row);
                }
                else
                {
                    kept.Add(path);
                    if (row.IsAvailable) result.Add(row);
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
                    item.ImageId = _imageRepo.Insert(item);
                    seen.Add(path);
                    result.Add(item);
                }
                else
                {
                    kept.Add(path);
                }
            }
        }

        ct.ThrowIfCancellationRequested();

        foreach (var kv in existing)
        {
            ct.ThrowIfCancellationRequested();
            if (!seen.Contains(kv.Key) && !kept.Contains(kv.Key) && kv.Value.IsAvailable)
                _imageRepo.SetAvailable(kv.Value.ImageId, false);
        }

        return result;
    }
}
