namespace LocalImageViewer.Services;

public class ImageTransformService
{

    public Bitmap Rotate(Image source, int degrees)
    {
        degrees = ((degrees % 360) + 360) % 360;
        if (degrees % 90 != 0)
            degrees = ((degrees + 45) / 90 * 90) % 360;
        if (degrees == 0) return new Bitmap(source);

        int sw = source.Width, sh = source.Height;
        bool swap = degrees == 90 || degrees == 270;
        int dw = swap ? sh : sw;
        int dh = swap ? sw : sh;

        var bmp = new Bitmap(dw, dh);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;

        g.TranslateTransform(dw / 2f, dh / 2f);
        g.RotateTransform(degrees);
        g.TranslateTransform(-sw / 2f, -sh / 2f);
        g.DrawImage(source, 0, 0, sw, sh);

        return bmp;
    }
}
