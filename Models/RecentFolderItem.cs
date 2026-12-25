namespace LocalImageViewer.Models;

public class RecentFolderItem
{
    public string FolderPath { get; set; } = string.Empty;
    public DateTime LastOpenedAt { get; set; }

    public override string ToString() => FolderPath;
}
