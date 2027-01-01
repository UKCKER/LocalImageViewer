using LocalImageViewer.Models;
using LocalImageViewer.Utils;

namespace LocalImageViewer.Services;

public class ThumbnailService
{
    private readonly SemaphoreSlim _gate = new SemaphoreSlim(4, 4);

    public virtual Task<Bitmap> GetThumbnailAsync(ImageItem item, int thumbSize, CancellationToken ct)
    {
        return GetThumbnailAsync(item.FilePath, item.FileSize, item.LastModified, thumbSize, ct);
    }

    public async Task<Bitmap> GetThumbnailAsync(string filePath, long fileSize, DateTime lastModified, int thumbSize, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        string key = ThumbnailCache.BuildKey(filePath, fileSize, lastModified, thumbSize);
        Bitmap cached = ThumbnailCache.TryGet(key);
        if (cached != null) return cached;

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ct.ThrowIfCancellationRequested();

            return await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();

                Bitmap again = ThumbnailCache.TryGet(key);
                if (again != null) return again;

                using var thumb = ImageLoader.CreateThumbnail(filePath, thumbSize);
                ThumbnailCache.Save(key, thumb);
                return new Bitmap(thumb);
            }, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {

            return null;
        }
        finally
        {
            _gate.Release();
        }
    }
}
