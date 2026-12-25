using System.Data;
using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Data;

public class FavoriteRepository
{
    public bool IsFavorite(int imageId)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM dbo.Favorites WHERE ImageId = @imageId;";
        cmd.Parameters.AddWithValue("@imageId", imageId);
        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
    }

    public void SetFavorite(int imageId, bool favorite)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        if (favorite)
        {
            cmd.CommandText = @"
IF NOT EXISTS (SELECT 1 FROM dbo.Favorites WHERE ImageId = @imageId)
    INSERT INTO dbo.Favorites (ImageId) VALUES (@imageId);";
        }
        else
        {
            cmd.CommandText = "DELETE FROM dbo.Favorites WHERE ImageId = @imageId;";
        }
        cmd.Parameters.AddWithValue("@imageId", imageId);
        cmd.ExecuteNonQuery();
    }

    public HashSet<int> GetFavoriteIds()
    {
        var set = new HashSet<int>();
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT ImageId FROM dbo.Favorites;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) set.Add(reader.GetInt32(0));
        return set;
    }
}
