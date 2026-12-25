namespace LocalImageViewer.Models;

public class ImageItem
{
    public int ImageId { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public DateTime LastModified { get; set; }
    public bool IsAvailable { get; set; } = true;
    public DateTime IndexedAt { get; set; }

    public bool IsFavorite { get; set; }

    public string SizeDisplay => FileSize switch
    {
        >= 1048576 => $"{FileSize / 1048576.0:0.##} MB",
        >= 1024 => $"{FileSize / 1024.0:0.#} KB",
        _ => $"{FileSize} B"
    };
}
