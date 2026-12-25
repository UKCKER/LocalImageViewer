namespace LocalImageViewer.Models;

public class Tag
{
    public int TagId { get; set; }
    public string TagName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public override string ToString() => TagName;
}
