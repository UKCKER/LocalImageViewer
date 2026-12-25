using System.Security.Cryptography;
using System.Text;

namespace LocalImageViewer.Utils;

public static class ThumbnailCache
{
    public static string BuildKey(string filePath, long fileSize, DateTime lastModifiedUtc, int thumbSize)
    {
        string raw = $"{filePath.ToLowerInvariant()}|{fileSize}|{lastModifiedUtc.Ticks}|{thumbSize}";
        byte[] hash = SHA1.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash);
    }

    public static string GetCachePath(string key)
    {
        return Path.Combine(AppPaths.ThumbnailDir, key + ".png");
    }

    public static Bitmap TryGet(string key)
    {
        string path = GetCachePath(key);
        if (!File.Exists(path)) return null;
        try
        {
            return ImageLoader.Load(path);
        }
        catch
        {
            try { File.Delete(path); } catch { }
            return null;
        }
    }

    public static void Save(string key, Image thumbnail)
    {
        AppPaths.EnsureCreated();
        string finalPath = GetCachePath(key);
        string tempPath = finalPath + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
        try
        {
            thumbnail.Save(tempPath, System.Drawing.Imaging.ImageFormat.Png);
            File.Move(tempPath, finalPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { }
            }
        }
    }

    public static void Clear()
    {
        if (!Directory.Exists(AppPaths.ThumbnailDir)) return;
        foreach (var file in Directory.EnumerateFiles(AppPaths.ThumbnailDir, "*.png"))
        {
            try { File.Delete(file); } catch { }
        }
    }
}
