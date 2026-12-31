namespace LocalImageViewer.Models;

public enum ImageScope
{
    Folder,
    Favorites,
    Tag
}

public enum ImageOrientation
{
    Landscape,
    Portrait,
    Square
}

public enum ImageSortField
{
    FileName,
    FileSize,
    LastModified,
    Resolution,
    Width,
    Height,
    FavoriteAddedAt
}

public enum SortDirection
{
    Ascending,
    Descending
}

public class ImageQuery
{
    public ImageScope Scope { get; set; } = ImageScope.Folder;
    public string Folder { get; set; }
    public bool IncludeSubfolders { get; set; }
    public int TagId { get; set; }

    public string Keyword { get; set; }
    public string Extension { get; set; }
    public long MinSize { get; set; }
    public long MaxSize { get; set; }
    public DateTime? ModifiedFrom { get; set; }
    public DateTime? ModifiedTo { get; set; }
    public int MinWidth { get; set; }
    public int MaxWidth { get; set; }
    public int MinHeight { get; set; }
    public int MaxHeight { get; set; }
    public ImageOrientation? Orientation { get; set; }

    public ImageSortField SortField { get; set; } = ImageSortField.FileName;
    public SortDirection SortDirection { get; set; } = SortDirection.Ascending;

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(Keyword)
        || !string.IsNullOrWhiteSpace(Extension)
        || MinSize > 0 || MaxSize > 0
        || ModifiedFrom.HasValue || ModifiedTo.HasValue
        || MinWidth > 0 || MaxWidth > 0
        || MinHeight > 0 || MaxHeight > 0
        || Orientation.HasValue;

    public ImageQuery Clone() => (ImageQuery)MemberwiseClone();
}
