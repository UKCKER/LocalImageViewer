using LocalImageViewer.Models;
using LocalImageViewer.Utils;

namespace LocalImageViewer.Services;

public class ImageMetadataService
{
    public ImageItem Read(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new FileNotFoundException("图片文件不存在", filePath);

        var fi = new FileInfo(filePath);
        if (!ImageLoader.TryGetSize(filePath, out int w, out int h))
            throw new InvalidDataException("无法解析该图片的尺寸，文件可能已损坏：" + fi.Name);

        return new ImageItem
        {
            FilePath = filePath,
            FileName = fi.Name,
            Extension = fi.Extension.ToLowerInvariant(),
            FileSize = fi.Length,
            Width = w,
            Height = h,
            LastModified = fi.LastWriteTime,
            IsAvailable = true
        };
    }

    public static string FormatSize(long bytes)
    {
        return bytes switch
        {
            >= 1048576 => $"{bytes / 1048576.0:0.##} MB",
            >= 1024 => $"{bytes / 1024.0:0.#} KB",
            _ => $"{bytes} B"
        };
    }
}
