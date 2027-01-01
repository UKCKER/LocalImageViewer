using LocalImageViewer.Utils;

namespace LocalImageViewer.Services;

public class FileDiscoveryService
{
    private readonly Func<string, IEnumerable<string>> _enumerateFiles;
    private readonly Func<string, IEnumerable<string>> _enumerateDirectories;
    private readonly Func<string, FileAttributes> _getAttributes;

    public FileDiscoveryService(
        Func<string, IEnumerable<string>> enumerateFiles = null,
        Func<string, IEnumerable<string>> enumerateDirectories = null,
        Func<string, FileAttributes> getAttributes = null)
    {
        _enumerateFiles = enumerateFiles ?? (dir => Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly));
        _enumerateDirectories = enumerateDirectories ?? (dir => Directory.EnumerateDirectories(dir, "*", SearchOption.TopDirectoryOnly));
        _getAttributes = getAttributes ?? File.GetAttributes;
    }

    public class DiscoveryResult
    {
        public List<string> Files { get; } = new();
        public List<string> FailedDirectories { get; } = new();
        public List<string> SkippedLinkDirectories { get; } = new();
        public int SkippedLinks { get; set; }
    }

    public DiscoveryResult Discover(string folder, bool includeSubfolders, CancellationToken ct)
    {
        var result = new DiscoveryResult();
        var failedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        queue.Enqueue(folder);
        visited.Add(folder);

        while (queue.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            string dir = queue.Dequeue();

            try
            {
                foreach (string file in _enumerateFiles(dir))
                {
                    ct.ThrowIfCancellationRequested();
                    if (!ImageLoader.IsSupportedExtension(file)) continue;
                    string full = Path.GetFullPath(file);
                    if (files.Add(full)) result.Files.Add(full);
                }
            }
            catch (Exception ex) when (IsExpectedIoFailure(ex))
            {
                AddFailed(result, failedSet, dir);
            }

            if (!includeSubfolders) continue;

            List<string> subDirs;
            try
            {
                subDirs = _enumerateDirectories(dir).ToList();
            }
            catch (Exception ex) when (IsExpectedIoFailure(ex))
            {
                AddFailed(result, failedSet, dir);
                continue;
            }

            foreach (string sub in subDirs)
            {
                ct.ThrowIfCancellationRequested();
                string fullSub = Path.GetFullPath(sub);
                try
                {
                    FileAttributes attr = _getAttributes(fullSub);
                    if ((attr & FileAttributes.ReparsePoint) != 0)
                    {
                        if (!result.SkippedLinkDirectories.Contains(fullSub, StringComparer.OrdinalIgnoreCase))
                            result.SkippedLinkDirectories.Add(fullSub);
                        result.SkippedLinks++;
                        continue;
                    }
                }
                catch (Exception ex) when (IsExpectedIoFailure(ex))
                {
                    AddFailed(result, failedSet, fullSub);
                    continue;
                }

                if (visited.Add(fullSub)) queue.Enqueue(fullSub);
            }
        }

        result.Files.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    private static void AddFailed(DiscoveryResult result, HashSet<string> failedSet, string dir)
    {
        if (failedSet.Add(dir)) result.FailedDirectories.Add(dir);
    }

    private static bool IsExpectedIoFailure(Exception ex)
    {
        return ex is UnauthorizedAccessException
            || ex is IOException
            || ex is System.Security.SecurityException;
    }
}
