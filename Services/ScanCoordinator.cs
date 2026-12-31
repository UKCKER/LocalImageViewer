using LocalImageViewer.Models;

namespace LocalImageViewer.Services;

public class ScanCoordinator
{
    public sealed class ScanRequest
    {
        public int Version { get; }
        public CancellationToken Token { get; }

        internal ScanRequest(int version, CancellationToken token)
        {
            Version = version;
            Token = token;
        }
    }

    private readonly ImageScanService _scanService;
    private readonly RequestTracker _requests = new();

    public ScanCoordinator(ImageScanService scanService)
    {
        _scanService = scanService;
    }

    public ScanRequest Begin()
    {
        int version = _requests.Begin(out CancellationToken token);
        return new ScanRequest(version, token);
    }

    public void CancelPending()
    {
        _requests.CancelPending();
    }

    public bool IsCurrent(ScanRequest request)
    {
        return request != null && _requests.IsCurrent(request.Version, request.Token);
    }

    public Task<ScanResult> RunAsync(ScanRequest request, string folder, ScanOptions options, Action<int, int> reportProgress)
    {
        return Task.Run(() => _scanService.Scan(folder, options, reportProgress, request.Token), request.Token);
    }
}
