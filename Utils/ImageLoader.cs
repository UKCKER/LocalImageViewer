using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LocalImageViewer.Utils;

public static class ImageLoader
{

    public static readonly string[] SupportedExtensions =
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff"
    };

    public static bool IsSupportedExtension(string path)
    {
        var ext = Path.GetExtension(path);
        if (string.IsNullOrEmpty(ext)) return false;
        return Array.IndexOf(SupportedExtensions, ext.ToLowerInvariant()) >= 0;
    }

    public static Bitmap Load(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var img = Image.FromStream(fs, useEmbeddedColorManagement: false, validateImageData: true);
        return new Bitmap(img);
    }

    public static bool TryGetSize(string path, out int width, out int height)
    {
        width = 0;
        height = 0;
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var img = Image.FromStream(fs, useEmbeddedColorManagement: false, validateImageData: false);
            width = img.Width;
            height = img.Height;
            return width > 0 && height > 0;
        }
        catch
        {
            return false;
        }
    }

    public static Bitmap FitToCanvas(Bitmap source, int canvasSize)
    {
        if (canvasSize < 16) canvasSize = 16;
        var bmp = new Bitmap(canvasSize, canvasSize, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;

        double scale = Math.Min(1.0, Math.Min((double)canvasSize / source.Width, (double)canvasSize / source.Height));
        int w = Math.Max(1, (int)Math.Round(source.Width * scale));
        int h = Math.Max(1, (int)Math.Round(source.Height * scale));
        int x = (canvasSize - w) / 2;
        int y = (canvasSize - h) / 2;
        g.DrawImage(source, new Rectangle(x, y, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
        return bmp;
    }

    public static Bitmap CreateThumbnail(string path, int maxSize)
    {
        if (maxSize < 16) maxSize = 16;
        using var src = Load(path);

        double scale = Math.Min((double)maxSize / src.Width, (double)maxSize / src.Height);
        if (scale > 1.0) scale = 1.0;

        int tw = Math.Max(1, (int)Math.Round(src.Width * scale));
        int th = Math.Max(1, (int)Math.Round(src.Height * scale));

        var bmp = new Bitmap(tw, th, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.DrawImage(src, new Rectangle(0, 0, tw, th), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
        return bmp;
    }
}
