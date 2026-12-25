using System.Data;
using System.Text;
using LocalImageViewer.Models;
using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Data;

public class ImageRepository
{
    private const string SelectColumns =
        "i.ImageId, i.FilePath, i.FileName, i.Extension, i.FileSize, i.Width, i.Height, i.LastModified, i.IsAvailable, i.IndexedAt";

    public int Insert(ImageItem item)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
INSERT INTO dbo.ImageIndex
    (FilePath, FileName, Extension, FileSize, Width, Height, LastModified, IsAvailable, IndexedAt)
OUTPUT INSERTED.ImageId
VALUES
    (@FilePath, @FileName, @Extension, @FileSize, @Width, @Height, @LastModified, @IsAvailable, SYSDATETIME());";
        AddCommonParameters(cmd, item);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void Update(ImageItem item)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
UPDATE dbo.ImageIndex
SET FileName = @FileName, Extension = @Extension, FileSize = @FileSize,
    Width = @Width, Height = @Height, LastModified = @LastModified, IsAvailable = 1
WHERE ImageId = @ImageId;";
        AddCommonParameters(cmd, item);
        cmd.Parameters.Add("@ImageId", SqlDbType.Int).Value = item.ImageId;
        cmd.ExecuteNonQuery();
    }

    public void SetAvailable(int imageId, bool available)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE dbo.ImageIndex SET IsAvailable = @available WHERE ImageId = @imageId;";
        cmd.Parameters.Add("@available", SqlDbType.Bit).Value = available;
        cmd.Parameters.Add("@imageId", SqlDbType.Int).Value = imageId;
        cmd.ExecuteNonQuery();
    }

    public List<ImageItem> GetByFolderPrefix(string folder)
    {
        string prefix = EnsureTrailingSeparator(folder);
        var list = new List<ImageItem>();
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"SELECT {SelectColumns} FROM dbo.ImageIndex i
WHERE i.FilePath LIKE @prefix ESCAPE '\'
ORDER BY i.ImageId;";
        cmd.Parameters.AddWithValue("@prefix", EscapeLike(prefix) + "%");
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(Map(reader));
        return list;
    }

    public List<ImageItem> Query(string folder, string keyword, string extension,
        long minSize, long maxSize, DateTime? modifiedFrom, DateTime? modifiedTo, int limit = 500)
    {
        return QueryPage(folder, keyword, extension, minSize, maxSize, modifiedFrom, modifiedTo, 0, limit);
    }

    public List<ImageItem> QueryPage(string folder, string keyword, string extension,
        long minSize, long maxSize, DateTime? modifiedFrom, DateTime? modifiedTo, int offset, int limit)
    {
        if (offset < 0) offset = 0;
        var list = new List<ImageItem>();
        if (limit <= 0) return list;

        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        var sql = new StringBuilder();
        sql.Append("SELECT ").Append(SelectColumns).Append(" FROM dbo.ImageIndex i WHERE i.IsAvailable = 1");
        AppendFilters(sql, cmd, folder, keyword, extension, minSize, maxSize, modifiedFrom, modifiedTo);
        sql.Append(" ORDER BY i.FileName, i.ImageId OFFSET @offset ROWS FETCH NEXT @limit ROWS ONLY;");
        cmd.CommandText = sql.ToString();
        cmd.Parameters.AddWithValue("@offset", offset);
        cmd.Parameters.AddWithValue("@limit", limit);

        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(Map(reader));
        return list;
    }

    public int CountQuery(string folder, string keyword, string extension,
        long minSize, long maxSize, DateTime? modifiedFrom, DateTime? modifiedTo)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        var sql = new StringBuilder();
        sql.Append("SELECT COUNT(*) FROM dbo.ImageIndex i WHERE i.IsAvailable = 1");
        AppendFilters(sql, cmd, folder, keyword, extension, minSize, maxSize, modifiedFrom, modifiedTo);
        cmd.CommandText = sql.ToString();
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void AppendFilters(StringBuilder sql, SqlCommand cmd, string folder, string keyword,
        string extension, long minSize, long maxSize, DateTime? modifiedFrom, DateTime? modifiedTo)
    {
        if (!string.IsNullOrWhiteSpace(folder))
        {
            sql.Append(@" AND i.FilePath LIKE @prefix ESCAPE '\'");
            cmd.Parameters.AddWithValue("@prefix", EscapeLike(EnsureTrailingSeparator(folder)) + "%");
        }
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            sql.Append(@" AND i.FileName LIKE @keyword ESCAPE '\'");
            cmd.Parameters.AddWithValue("@keyword", "%" + EscapeLike(keyword.Trim()) + "%");
        }
        if (!string.IsNullOrWhiteSpace(extension))
        {
            sql.Append(" AND i.Extension = @extension");
            cmd.Parameters.AddWithValue("@extension", extension.ToLowerInvariant());
        }
        if (minSize > 0)
        {
            sql.Append(" AND i.FileSize >= @minSize");
            cmd.Parameters.AddWithValue("@minSize", minSize);
        }
        if (maxSize > 0)
        {
            sql.Append(" AND i.FileSize <= @maxSize");
            cmd.Parameters.AddWithValue("@maxSize", maxSize);
        }
        if (modifiedFrom.HasValue)
        {
            sql.Append(" AND i.LastModified >= @from");
            cmd.Parameters.Add(new SqlParameter("@from", SqlDbType.DateTime2) { Value = modifiedFrom.Value });
        }
        if (modifiedTo.HasValue)
        {
            sql.Append(" AND i.LastModified < @to");
            cmd.Parameters.Add(new SqlParameter("@to", SqlDbType.DateTime2) { Value = modifiedTo.Value.Date.AddDays(1) });
        }
    }

    public ImageItem GetById(int imageId)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT {SelectColumns} FROM dbo.ImageIndex i WHERE i.ImageId = @id;";
        cmd.Parameters.AddWithValue("@id", imageId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    public List<ImageItem> GetFavorites()
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"SELECT {SelectColumns} FROM dbo.ImageIndex i
INNER JOIN dbo.Favorites f ON f.ImageId = i.ImageId
WHERE i.IsAvailable = 1
ORDER BY f.AddedAt DESC, i.ImageId DESC;";
        var list = new List<ImageItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var item = Map(reader);
            item.IsFavorite = true;
            list.Add(item);
        }
        return list;
    }

    public List<ImageItem> GetFavoritesPage(int offset, int limit)
    {
        if (offset < 0) offset = 0;
        var list = new List<ImageItem>();
        if (limit <= 0) return list;

        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"SELECT {SelectColumns} FROM dbo.ImageIndex i
INNER JOIN dbo.Favorites f ON f.ImageId = i.ImageId
WHERE i.IsAvailable = 1
ORDER BY f.AddedAt DESC, i.ImageId DESC
OFFSET @offset ROWS FETCH NEXT @limit ROWS ONLY;";
        cmd.Parameters.AddWithValue("@offset", offset);
        cmd.Parameters.AddWithValue("@limit", limit);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var item = Map(reader);
            item.IsFavorite = true;
            list.Add(item);
        }
        return list;
    }

    public int CountFavorites()
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT COUNT(*) FROM dbo.ImageIndex i
INNER JOIN dbo.Favorites f ON f.ImageId = i.ImageId
WHERE i.IsAvailable = 1;";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public List<ImageItem> GetByTag(int tagId)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"SELECT {SelectColumns} FROM dbo.ImageIndex i
INNER JOIN dbo.ImageTags it ON it.ImageId = i.ImageId
WHERE it.TagId = @tagId AND i.IsAvailable = 1
ORDER BY i.FileName, i.ImageId;";
        cmd.Parameters.AddWithValue("@tagId", tagId);
        var list = new List<ImageItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(Map(reader));
        return list;
    }

    public List<ImageItem> GetByTagPage(int tagId, int offset, int limit)
    {
        if (offset < 0) offset = 0;
        var list = new List<ImageItem>();
        if (limit <= 0) return list;

        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"SELECT {SelectColumns} FROM dbo.ImageIndex i
INNER JOIN dbo.ImageTags it ON it.ImageId = i.ImageId
WHERE it.TagId = @tagId AND i.IsAvailable = 1
ORDER BY i.FileName, i.ImageId
OFFSET @offset ROWS FETCH NEXT @limit ROWS ONLY;";
        cmd.Parameters.AddWithValue("@tagId", tagId);
        cmd.Parameters.AddWithValue("@offset", offset);
        cmd.Parameters.AddWithValue("@limit", limit);

        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(Map(reader));
        return list;
    }

    public int CountByTag(int tagId)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT COUNT(*) FROM dbo.ImageIndex i
INNER JOIN dbo.ImageTags it ON it.ImageId = i.ImageId
WHERE it.TagId = @tagId AND i.IsAvailable = 1;";
        cmd.Parameters.AddWithValue("@tagId", tagId);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void AddCommonParameters(SqlCommand cmd, ImageItem item)
    {
        cmd.Parameters.AddWithValue("@FilePath", item.FilePath);
        cmd.Parameters.AddWithValue("@FileName", item.FileName);
        cmd.Parameters.AddWithValue("@Extension", item.Extension);
        cmd.Parameters.AddWithValue("@FileSize", item.FileSize);
        cmd.Parameters.AddWithValue("@Width", item.Width);
        cmd.Parameters.AddWithValue("@Height", item.Height);
        cmd.Parameters.Add(new SqlParameter("@LastModified", SqlDbType.DateTime2) { Value = item.LastModified });
        cmd.Parameters.AddWithValue("@IsAvailable", item.IsAvailable);
    }

    private static ImageItem Map(SqlDataReader r) => new()
    {
        ImageId = r.GetInt32(0),
        FilePath = r.GetString(1),
        FileName = r.GetString(2),
        Extension = r.GetString(3),
        FileSize = r.GetInt64(4),
        Width = r.GetInt32(5),
        Height = r.GetInt32(6),
        LastModified = r.GetDateTime(7),
        IsAvailable = r.GetBoolean(8),
        IndexedAt = r.GetDateTime(9)
    };

    private static string EnsureTrailingSeparator(string folder)
    {
        folder = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return folder + Path.DirectorySeparatorChar;
    }

    private static string EscapeLike(string value)
    {
        return value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("[", @"\[");
    }
}
