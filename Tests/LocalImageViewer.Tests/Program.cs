using System.Text;

namespace LocalImageViewer.Tests;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string connection = Environment.GetEnvironmentVariable("LOCALIMAGEVIEWER_CONNECTION");
        if (!string.IsNullOrWhiteSpace(connection))
            LocalImageViewer.Data.SqlConnectionFactory.ConnectionString = connection;

        if (args.Length > 0 && args[0] == "--bench")
        {
            Bench.Run(args.Length > 1 ? args[1] : null);
            return 0;
        }

        TestEnv.CleanupAllRowsAndTags();
        TestEnv.DeleteDir(TestEnv.Root);
        Directory.CreateDirectory(TestEnv.Root);

        string[] tables = { "ImageIndex", "Favorites", "Tags", "ImageTags", "BrowseHistory", "RecentFolders", "AppSettings" };
        var baseline = tables.ToDictionary(t => t, t => TestEnv.Count(t));

        try
        {
            var repo = new LocalImageViewer.Data.ImageRepository();
            var scan = new LocalImageViewer.Services.ImageScanService(repo);
            var queryService = new LocalImageViewer.Services.ImageQueryService(repo);

            QueryTests.Run(repo, scan, queryService);
            ScanTests.Run(repo, queryService);
            BatchTests.Run(repo, scan);
            ArchitectureTests.Run(repo);
        }
        catch (Exception ex)
        {
            TestEnv.Fail++;
            Console.WriteLine("FATAL  " + ex);
        }
        finally
        {
            TestEnv.CleanupAllRowsAndTags();
            TestEnv.DeleteDir(TestEnv.Root);
        }

        foreach (string table in tables)
        {
            int now = TestEnv.Count(table);
            TestEnv.Check($"清理后 {table} 恢复", now == baseline[table], $"now={now} base={baseline[table]}");
        }

        Console.WriteLine($"\n== 汇总：PASS {TestEnv.Pass} / FAIL {TestEnv.Fail} ==");
        return TestEnv.Fail == 0 ? 0 : 1;
    }
}
