using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Data;

public static class DatabaseInitializer
{
    private static readonly string[] RequiredTables =
    {
        "ImageIndex", "Tags", "ImageTags", "Favorites", "BrowseHistory", "AppSettings", "RecentFolders"
    };

    public static void EnsureDatabaseAvailable()
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            @"SELECT COUNT(*) FROM sys.tables
              WHERE name IN ('ImageIndex','Tags','ImageTags','Favorites','BrowseHistory','AppSettings','RecentFolders')";

        int found = Convert.ToInt32(cmd.ExecuteScalar());
        if (found < RequiredTables.Length)
        {
            throw new InvalidOperationException(
                $"数据库 LocalImageViewer 中缺少数据表（找到 {found}/{RequiredTables.Length} 张），" +
                "请先在 SSMS 中执行 Scripts\\CreateDatabase.sql。");
        }
    }
}
