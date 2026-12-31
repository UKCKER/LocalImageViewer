using LocalImageViewer.Data;
using LocalImageViewer.Models;

namespace LocalImageViewer.Services;

public class ImageQueryService
{
    private readonly ImageRepository _repo;

    public ImageQueryService(ImageRepository repo)
    {
        _repo = repo;
    }

    public List<ImageItem> QueryPage(ImageQuery query, int offset, int limit)
    {
        return _repo.QueryPage(query, offset, limit);
    }

    public int Count(ImageQuery query)
    {
        return _repo.Count(query);
    }
}
