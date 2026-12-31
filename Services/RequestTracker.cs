namespace LocalImageViewer.Services;

public sealed class RequestTracker
{
    private readonly object _gate = new();
    private int _version;
    private CancellationTokenSource _cts;

    public int Begin(out CancellationToken token)
    {
        lock (_gate)
        {
            _version++;
            CancelCurrentLocked();
            _cts = new CancellationTokenSource();
            token = _cts.Token;
            return _version;
        }
    }

    public CancellationToken Token
    {
        get
        {
            lock (_gate)
            {
                return _cts != null ? _cts.Token : CancellationToken.None;
            }
        }
    }

    public int Version
    {
        get
        {
            lock (_gate)
            {
                return _version;
            }
        }
    }

    public void CancelPending()
    {
        lock (_gate)
        {
            _version++;
            CancelCurrentLocked();
        }
    }

    public bool IsCurrent(int version, CancellationToken token)
    {
        lock (_gate)
        {
            return version == _version && !token.IsCancellationRequested;
        }
    }

    private void CancelCurrentLocked()
    {
        var cts = _cts;
        _cts = null;
        if (cts == null) return;
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
