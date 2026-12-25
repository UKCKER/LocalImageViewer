namespace LocalImageViewer.Models;

public class BrowseHistoryItem
{
    public int HistoryId { get; set; }
    public int ImageId { get; set; }
    public DateTime ViewedAt { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;

    public override string ToString() => FileName;
}
