using System.Data;
using LocalImageViewer.Models;
using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Data;

public class TagRepository
{
    public List<Tag> GetAll()
    {
        var list = new List<Tag>();
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT TagId, TagName, CreatedAt FROM dbo.Tags ORDER BY TagName;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Tag
            {
                TagId = reader.GetInt32(0),
                TagName = reader.GetString(1),
                CreatedAt = reader.GetDateTime(2)
            });
        }
        return list;
    }

    public int GetOrCreate(string tagName)
    {
        tagName = tagName.Trim();
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
DECLARE @id INT;
SELECT @id = TagId FROM dbo.Tags WHERE TagName = @name;
IF @id IS NULL
BEGIN
    INSERT INTO dbo.Tags (TagName) VALUES (@name);
    SET @id = SCOPE_IDENTITY();
END
SELECT @id;";
        cmd.Parameters.AddWithValue("@name", tagName);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public List<Tag> GetForImage(int imageId)
    {
        var list = new List<Tag>();
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
SELECT t.TagId, t.TagName, t.CreatedAt
FROM dbo.Tags t INNER JOIN dbo.ImageTags it ON it.TagId = t.TagId
WHERE it.ImageId = @imageId
ORDER BY t.TagName;";
        cmd.Parameters.AddWithValue("@imageId", imageId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Tag
            {
                TagId = reader.GetInt32(0),
                TagName = reader.GetString(1),
                CreatedAt = reader.GetDateTime(2)
            });
        }
        return list;
    }

    public void SetImageTags(int imageId, IEnumerable<int> tagIds)
    {
        using var conn = SqlConnectionFactory.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            using (var del = conn.CreateCommand())
            {
                del.Transaction = tx;
                del.CommandText = "DELETE FROM dbo.ImageTags WHERE ImageId = @imageId;";
                del.Parameters.AddWithValue("@imageId", imageId);
                del.ExecuteNonQuery();
            }
            foreach (int tagId in tagIds.Distinct())
            {
                using var ins = conn.CreateCommand();
                ins.Transaction = tx;
                ins.CommandText = "INSERT INTO dbo.ImageTags (ImageId, TagId) VALUES (@imageId, @tagId);";
                ins.Parameters.AddWithValue("@imageId", imageId);
                ins.Parameters.AddWithValue("@tagId", tagId);
                ins.ExecuteNonQuery();
            }
            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}
