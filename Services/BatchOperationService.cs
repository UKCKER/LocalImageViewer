using LocalImageViewer.Data;
using LocalImageViewer.Models;

namespace LocalImageViewer.Services;

public class BatchOperationService
{
    private readonly FavoriteRepository _favoriteRepo;
    private readonly TagRepository _tagRepo;
    private readonly ImageRepository _imageRepo;
    private readonly FileOperationService _fileOps;

    public BatchOperationService()
        : this(new FavoriteRepository(), new TagRepository(), new ImageRepository(), new FileOperationService())
    {
    }

    public BatchOperationService(FavoriteRepository favoriteRepo, TagRepository tagRepo, ImageRepository imageRepo, FileOperationService fileOps)
    {
        _favoriteRepo = favoriteRepo;
        _tagRepo = tagRepo;
        _imageRepo = imageRepo;
        _fileOps = fileOps;
    }

    public BatchResult SetFavorite(IEnumerable<int> imageIds, bool favorite)
    {
        List<int> ids = imageIds?.Distinct().ToList() ?? new List<int>();
        var result = new BatchResult();
        if (ids.Count == 0) return result;

        try
        {
            _favoriteRepo.SetFavoriteBatch(ids, favorite);
            result.Succeeded = ids.Count;
            result.SucceededImageIds.AddRange(ids);
        }
        catch (Exception ex)
        {
            result.Failed = ids.Count;
            result.FailedImageIds.AddRange(ids);
            result.Errors.Add(ex.Message);
        }
        return result;
    }

    public BatchResult AddTags(IEnumerable<int> imageIds, IEnumerable<int> tagIds)
    {
        return ApplyTagChange(imageIds, tagIds, adding: true);
    }

    public BatchResult RemoveTags(IEnumerable<int> imageIds, IEnumerable<int> tagIds)
    {
        return ApplyTagChange(imageIds, tagIds, adding: false);
    }

    private BatchResult ApplyTagChange(IEnumerable<int> imageIds, IEnumerable<int> tagIds, bool adding)
    {
        List<int> ids = imageIds?.Distinct().ToList() ?? new List<int>();
        List<int> tags = tagIds?.Distinct().ToList() ?? new List<int>();
        var result = new BatchResult();
        if (ids.Count == 0 || tags.Count == 0) return result;

        try
        {
            if (adding) _tagRepo.AddTagsToImages(ids, tags);
            else _tagRepo.RemoveTagsFromImages(ids, tags);
            result.Succeeded = ids.Count;
            result.SucceededImageIds.AddRange(ids);
        }
        catch (Exception ex)
        {
            result.Failed = ids.Count;
            result.FailedImageIds.AddRange(ids);
            result.Errors.Add(ex.Message);
        }
        return result;
    }

    public BatchResult DeleteToRecycleBin(IEnumerable<ImageItem> items)
    {
        List<ImageItem> list = items?.ToList() ?? new List<ImageItem>();
        var result = new BatchResult();
        foreach (ImageItem item in list)
        {
            try
            {
                _fileOps.DeleteToRecycleBin(item.FilePath);
                _imageRepo.SetAvailable(item.ImageId, false);
                result.Succeeded++;
                result.SucceededImageIds.Add(item.ImageId);
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.FailedImageIds.Add(item.ImageId);
                result.Errors.Add($"{item.FileName}：{ex.Message}");
            }
        }
        return result;
    }
}
