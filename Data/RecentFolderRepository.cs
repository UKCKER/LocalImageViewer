using System.Data;
using LocalImageViewer.Models;
using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Data;

public class RecentFolderRepository
{
    public void Touch(string folderPath)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
UPDATE dbo.RecentFolders SET LastOpenedAt = SYSDATETIME() WHERE FolderPath = @path;
IF @@ROWCOUNT = 0
    INSERT INTO dbo.RecentFolders (FolderPath, LastOpenedAt) VALUES (@path, SYSDATETIME());";
        cmd.Parameters.AddWithValue("@path", folderPath);
        cmd.ExecuteNonQuery();
    }

    public List<RecentFolderItem> GetRecent(int limit = 10)
    {
        var list = new List<RecentFolderItem>();
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
SELECT TOP (@limit) FolderPath, LastOpenedAt FROM dbo.RecentFolders
ORDER BY LastOpenedAt DESC;";
        cmd.Parameters.AddWithValue("@limit", limit);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new RecentFolderItem
            {
                FolderPath = reader.GetString(0),
                LastOpenedAt = reader.GetDateTime(1)
            });
        }
        return list;
    }
}
