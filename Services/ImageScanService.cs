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

    public List<ImageItem> Scan(string folder, Action<int, int> reportProgress = null)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            throw new DirectoryNotFoundException("文件夹不存在：" + folder);

        string fullFolder = NormalizeFolder(folder);

        var existing = new Dictionary<string, ImageItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _imageRepo.GetByFolderPrefix(fullFolder))
            existing[row.FilePath] = row;

        var files = Directory.EnumerateFiles(fullFolder, "*", SearchOption.TopDirectoryOnly)
                             .Where(ImageLoader.IsSupportedExtension)
                             .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                             .ToList();

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<ImageItem>();
        int index = 0;

        foreach (string path in files)
        {
            reportProgress?.Invoke(++index, files.Count);
            if (!seen.Add(path)) continue;

            FileInfo fi;
            try { fi = new FileInfo(path); if (!fi.Exists) continue; }
            catch { continue; }

            DateTime lastModified = fi.LastWriteTime;

            if (existing.TryGetValue(path, out var row))
            {
                bool changed = row.FileSize != fi.Length
                               || Math.Abs((row.LastModified - lastModified).TotalSeconds) >= 1
                               || !row.IsAvailable;

                if (changed)
                {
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
                    }
                    else
                    {

                        if (row.IsAvailable) _imageRepo.SetAvailable(row.ImageId, false);
                        continue;
                    }
                }
                result.Add(row);
            }
            else
            {
                if (!ImageLoader.TryGetSize(path, out int w, out int h)) continue;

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
                result.Add(item);
            }
        }

        foreach (var kv in existing)
        {
            if (!seen.Contains(kv.Key) && kv.Value.IsAvailable)
                _imageRepo.SetAvailable(kv.Value.ImageId, false);
        }

        return result;
    }
}
