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

    public int SetFavoriteBatch(IEnumerable<int> imageIds, bool favorite)
    {
        var ids = imageIds?.Distinct().ToList() ?? new List<int>();
        if (ids.Count == 0) return 0;

        using var conn = SqlConnectionFactory.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            int changed = 0;
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = favorite
                ? @"IF NOT EXISTS (SELECT 1 FROM dbo.Favorites WHERE ImageId = @imageId)
BEGIN
    INSERT INTO dbo.Favorites (ImageId) VALUES (@imageId);
    SELECT 1;
END
ELSE
    SELECT 0;"
                : @"DELETE FROM dbo.Favorites WHERE ImageId = @imageId;
SELECT @@ROWCOUNT;";
            var idParam = cmd.Parameters.Add("@imageId", SqlDbType.Int);
            foreach (int id in ids)
            {
                idParam.Value = id;
                changed += Convert.ToInt32(cmd.ExecuteScalar());
            }
            tx.Commit();
            return changed;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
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
