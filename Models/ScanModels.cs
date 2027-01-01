namespace LocalImageViewer.Models;

public class ScanOptions
{
    public bool IncludeSubfolders { get; set; }
    public bool CollectItems { get; set; }
}

public class ScannedFileInfo
{
    public string FileName { get; set; }
    public string Extension { get; set; }
    public long Length { get; set; }
    public DateTime LastWriteTime { get; set; }
}

public class ScanResult
{
    public int AvailableCount { get; set; }
    public int InsertedCount { get; set; }
    public int UpdatedCount { get; set; }
    public int UnchangedCount { get; set; }
    public int DecodeFailedCount { get; set; }
    public int KeptUnreadableCount => DecodeFailedCount;
    public int FailedMetadataCount { get; set; }
    public int DisappearedFileCount { get; set; }
    public int MarkedUnavailableCount { get; set; }
    public int SkippedLinkCount { get; set; }
    public int WriteBatchCount { get; set; }
    public List<string> FailedDirectories { get; } = new();
    public List<string> SkippedLinkDirectories { get; } = new();
    public List<string> FailedFilePaths { get; } = new();
    public List<string> DisappearedFilePaths { get; } = new();
    public List<ImageItem> Items { get; set; }
    public bool IsPartial => FailedDirectories.Count > 0;
}

public class BatchResult
{
    public int Succeeded { get; set; }
    public int Failed { get; set; }
    public List<string> Errors { get; } = new();
    public List<int> SucceededImageIds { get; } = new();
    public List<int> FailedImageIds { get; } = new();
}
