namespace LocalImageViewer.Utils;

public static class AppPaths
{

    public static string RootDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LocalImageViewer");

    public static string ThumbnailDir => Path.Combine(RootDir, "Thumbnails");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(ThumbnailDir);
    }
}
