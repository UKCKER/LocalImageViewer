using System.Data;
using LocalImageViewer.Models;
using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Data;

public class HistoryRepository
{

    public const int MaxRecords = 200;

    public void Add(int imageId)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
INSERT INTO dbo.BrowseHistory (ImageId, ViewedAt) VALUES (@imageId, SYSDATETIME());
DELETE FROM dbo.BrowseHistory
WHERE HistoryId NOT IN (
    SELECT TOP (@keep) HistoryId FROM dbo.BrowseHistory ORDER BY ViewedAt DESC, HistoryId DESC
);";
        cmd.Parameters.AddWithValue("@imageId", imageId);
        cmd.Parameters.AddWithValue("@keep", MaxRecords);
        cmd.ExecuteNonQuery();
    }

    public List<BrowseHistoryItem> GetRecent(int limit = 100)
    {
        var list = new List<BrowseHistoryItem>();
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
SELECT TOP (@limit) h.HistoryId, h.ImageId, h.ViewedAt, i.FilePath, i.FileName
FROM dbo.BrowseHistory h
INNER JOIN dbo.ImageIndex i ON i.ImageId = h.ImageId
ORDER BY h.ViewedAt DESC, h.HistoryId DESC;";
        cmd.Parameters.AddWithValue("@limit", limit);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new BrowseHistoryItem
            {
                HistoryId = reader.GetInt32(0),
                ImageId = reader.GetInt32(1),
                ViewedAt = reader.GetDateTime(2),
                FilePath = reader.GetString(3),
                FileName = reader.GetString(4)
            });
        }
        return list;
    }
}
