using System.Data;
using System.Text;
using LocalImageViewer.Models;
using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Data;

public class ImageBatch
{
    public List<ImageItem> Inserts { get; } = new();
    public List<ImageItem> Updates { get; } = new();
    public List<int> UnavailableIds { get; } = new();

    public bool IsEmpty => Inserts.Count == 0 && Updates.Count == 0 && UnavailableIds.Count == 0;
}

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

    public List<ImageItem> GetScanSnapshot(string folder)
    {
        string prefix = EnsureTrailingSeparator(folder);
        var list = new List<ImageItem>();
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT i.ImageId, i.FilePath, i.FileSize, i.LastModified, i.IsAvailable
FROM dbo.ImageIndex i
WHERE i.FilePath LIKE @prefix ESCAPE '\';";
        cmd.Parameters.AddWithValue("@prefix", EscapeLike(prefix) + "%");
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new ImageItem
            {
                ImageId = reader.GetInt32(0),
                FilePath = reader.GetString(1),
                FileSize = reader.GetInt64(2),
                LastModified = reader.GetDateTime(3),
                IsAvailable = reader.GetBoolean(4)
            });
        }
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
        var query = new ImageQuery
        {
            Scope = ImageScope.Folder,
            Folder = folder,
            IncludeSubfolders = true,
            Keyword = keyword,
            Extension = extension,
            MinSize = minSize,
            MaxSize = maxSize,
            ModifiedFrom = modifiedFrom,
            ModifiedTo = modifiedTo
        };
        return QueryPage(query, offset, limit);
    }

    public int CountQuery(string folder, string keyword, string extension,
        long minSize, long maxSize, DateTime? modifiedFrom, DateTime? modifiedTo)
    {
        var query = new ImageQuery
        {
            Scope = ImageScope.Folder,
            Folder = folder,
            IncludeSubfolders = true,
            Keyword = keyword,
            Extension = extension,
            MinSize = minSize,
            MaxSize = maxSize,
            ModifiedFrom = modifiedFrom,
            ModifiedTo = modifiedTo
        };
        return Count(query);
    }

    public List<ImageItem> QueryPage(ImageQuery query, int offset, int limit)
    {
        query ??= new ImageQuery();
        if (offset < 0) offset = 0;
        var list = new List<ImageItem>();
        if (limit <= 0) return list;

        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        var sql = new StringBuilder();
        sql.Append("SELECT ").Append(SelectColumns).Append(" FROM dbo.ImageIndex i");
        AppendScopeJoin(sql, query);
        sql.Append(" WHERE i.IsAvailable = 1");
        AppendScopeFilter(sql, cmd, query);
        AppendFilters(sql, cmd, query);
        AppendOrderBy(sql, query);
        sql.Append(" OFFSET @offset ROWS FETCH NEXT @limit ROWS ONLY;");
        cmd.CommandText = sql.ToString();
        cmd.Parameters.AddWithValue("@offset", offset);
        cmd.Parameters.AddWithValue("@limit", limit);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var item = Map(reader);
            if (query.Scope == ImageScope.Favorites) item.IsFavorite = true;
            list.Add(item);
        }
        return list;
    }

    public int Count(ImageQuery query)
    {
        query ??= new ImageQuery();
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        var sql = new StringBuilder();
        sql.Append("SELECT COUNT(*) FROM dbo.ImageIndex i");
        AppendScopeJoin(sql, query);
        sql.Append(" WHERE i.IsAvailable = 1");
        AppendScopeFilter(sql, cmd, query);
        AppendFilters(sql, cmd, query);
        cmd.CommandText = sql.ToString();
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void AppendScopeJoin(StringBuilder sql, ImageQuery query)
    {
        if (query.Scope == ImageScope.Favorites)
            sql.Append(" INNER JOIN dbo.Favorites f ON f.ImageId = i.ImageId");
        else if (query.Scope == ImageScope.Tag)
            sql.Append(" INNER JOIN dbo.ImageTags it ON it.ImageId = i.ImageId");
    }

    private static void AppendScopeFilter(StringBuilder sql, SqlCommand cmd, ImageQuery query)
    {
        switch (query.Scope)
        {
            case ImageScope.Folder:
                if (!string.IsNullOrWhiteSpace(query.Folder))
                {
                    string prefix = EnsureTrailingSeparator(query.Folder);
                    sql.Append(@" AND i.FilePath LIKE @prefix ESCAPE '\'");
                    cmd.Parameters.AddWithValue("@prefix", EscapeLike(prefix) + "%");
                    if (!query.IncludeSubfolders)
                    {
                        sql.Append(@" AND i.FilePath NOT LIKE @childPattern ESCAPE '\'");
                        cmd.Parameters.AddWithValue("@childPattern", EscapeLike(prefix) + "%\\\\%");
                    }
                }
                break;
            case ImageScope.Tag:
                sql.Append(" AND it.TagId = @tagId");
                cmd.Parameters.AddWithValue("@tagId", query.TagId);
                break;
        }
    }

    private static void AppendFilters(StringBuilder sql, SqlCommand cmd, ImageQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            sql.Append(@" AND i.FileName LIKE @keyword ESCAPE '\'");
            cmd.Parameters.AddWithValue("@keyword", "%" + EscapeLike(query.Keyword.Trim()) + "%");
        }
        if (!string.IsNullOrWhiteSpace(query.Extension))
        {
            sql.Append(" AND i.Extension = @extension");
            cmd.Parameters.AddWithValue("@extension", query.Extension.ToLowerInvariant());
        }
        if (query.MinSize > 0)
        {
            sql.Append(" AND i.FileSize >= @minSize");
            cmd.Parameters.AddWithValue("@minSize", query.MinSize);
        }
        if (query.MaxSize > 0)
        {
            sql.Append(" AND i.FileSize <= @maxSize");
            cmd.Parameters.AddWithValue("@maxSize", query.MaxSize);
        }
        if (query.ModifiedFrom.HasValue)
        {
            sql.Append(" AND i.LastModified >= @from");
            cmd.Parameters.Add(new SqlParameter("@from", SqlDbType.DateTime2) { Value = query.ModifiedFrom.Value });
        }
        if (query.ModifiedTo.HasValue)
        {
            sql.Append(" AND i.LastModified < @to");
            cmd.Parameters.Add(new SqlParameter("@to", SqlDbType.DateTime2) { Value = query.ModifiedTo.Value.Date.AddDays(1) });
        }
        if (query.MinWidth > 0)
        {
            sql.Append(" AND i.Width >= @minWidth");
            cmd.Parameters.AddWithValue("@minWidth", query.MinWidth);
        }
        if (query.MaxWidth > 0)
        {
            sql.Append(" AND i.Width <= @maxWidth");
            cmd.Parameters.AddWithValue("@maxWidth", query.MaxWidth);
        }
        if (query.MinHeight > 0)
        {
            sql.Append(" AND i.Height >= @minHeight");
            cmd.Parameters.AddWithValue("@minHeight", query.MinHeight);
        }
        if (query.MaxHeight > 0)
        {
            sql.Append(" AND i.Height <= @maxHeight");
            cmd.Parameters.AddWithValue("@maxHeight", query.MaxHeight);
        }
        if (query.Orientation.HasValue)
        {
            switch (query.Orientation.Value)
            {
                case ImageOrientation.Landscape:
                    sql.Append(" AND i.Width > i.Height");
                    break;
                case ImageOrientation.Portrait:
                    sql.Append(" AND i.Height > i.Width");
                    break;
                case ImageOrientation.Square:
                    sql.Append(" AND i.Width = i.Height");
                    break;
            }
        }
    }

    private static void AppendOrderBy(StringBuilder sql, ImageQuery query)
    {
        string dir = query.SortDirection == SortDirection.Descending ? "DESC" : "ASC";
        string sortExpr;
        switch (query.SortField)
        {
            case ImageSortField.FileSize:
                sortExpr = "i.FileSize";
                break;
            case ImageSortField.LastModified:
                sortExpr = "i.LastModified";
                break;
            case ImageSortField.Resolution:
                sortExpr = "CONVERT(BIGINT, i.Width) * i.Height";
                break;
            case ImageSortField.Width:
                sortExpr = "i.Width";
                break;
            case ImageSortField.Height:
                sortExpr = "i.Height";
                break;
            case ImageSortField.FavoriteAddedAt when query.Scope == ImageScope.Favorites:
                sortExpr = "f.AddedAt";
                break;
            case ImageSortField.FavoriteAddedAt:
                sortExpr = "i.FileName";
                dir = "ASC";
                break;
            default:
                sortExpr = "i.FileName";
                break;
        }
        sql.Append(" ORDER BY ").Append(sortExpr).Append(' ').Append(dir)
           .Append(", i.ImageId ").Append(dir);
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
        return QueryPage(new ImageQuery
        {
            Scope = ImageScope.Favorites,
            SortField = ImageSortField.FavoriteAddedAt,
            SortDirection = SortDirection.Descending
        }, offset, limit);
    }

    public int CountFavorites()
    {
        return Count(new ImageQuery { Scope = ImageScope.Favorites });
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
        return QueryPage(new ImageQuery
        {
            Scope = ImageScope.Tag,
            TagId = tagId,
            SortField = ImageSortField.FileName,
            SortDirection = SortDirection.Ascending
        }, offset, limit);
    }

    public int CountByTag(int tagId)
    {
        return Count(new ImageQuery { Scope = ImageScope.Tag, TagId = tagId });
    }

    public void ApplyBatch(ImageBatch batch)
    {
        if (batch == null || batch.IsEmpty) return;

        using var conn = SqlConnectionFactory.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            using (var create = conn.CreateCommand())
            {
                create.Transaction = tx;
                create.CommandText = @"
CREATE TABLE #ScanBatch (
    Action TINYINT NOT NULL,
    ImageId INT NULL,
    FilePath NVARCHAR(450) NULL,
    FileName NVARCHAR(260) NULL,
    Extension NVARCHAR(20) NULL,
    FileSize BIGINT NULL,
    Width INT NULL,
    Height INT NULL,
    LastModified DATETIME2(0) NULL
);";
                create.ExecuteNonQuery();
            }

            var table = new DataTable();
            table.Columns.Add("Action", typeof(byte));
            table.Columns.Add("ImageId", typeof(int));
            table.Columns.Add("FilePath", typeof(string));
            table.Columns.Add("FileName", typeof(string));
            table.Columns.Add("Extension", typeof(string));
            table.Columns.Add("FileSize", typeof(long));
            table.Columns.Add("Width", typeof(int));
            table.Columns.Add("Height", typeof(int));
            table.Columns.Add("LastModified", typeof(DateTime));
            foreach (var it in batch.Inserts)
                table.Rows.Add((byte)1, DBNull.Value, it.FilePath, it.FileName, it.Extension, it.FileSize, it.Width, it.Height, it.LastModified);
            foreach (var it in batch.Updates)
                table.Rows.Add((byte)2, it.ImageId, DBNull.Value, it.FileName, it.Extension, it.FileSize, it.Width, it.Height, it.LastModified);
            foreach (int id in batch.UnavailableIds)
                table.Rows.Add((byte)3, id, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value);

            using (var bulk = new SqlBulkCopy(conn, SqlBulkCopyOptions.Default, tx))
            {
                bulk.DestinationTableName = "#ScanBatch";
                foreach (DataColumn col in table.Columns)
                    bulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                bulk.WriteToServer(table);
            }

            if (batch.Inserts.Count > 0)
            {
                var insertedIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                using (var ins = conn.CreateCommand())
                {
                    ins.Transaction = tx;
                    ins.CommandText = @"
INSERT INTO dbo.ImageIndex
    (FilePath, FileName, Extension, FileSize, Width, Height, LastModified, IsAvailable, IndexedAt)
OUTPUT INSERTED.ImageId, INSERTED.FilePath
SELECT b.FilePath, b.FileName, b.Extension, b.FileSize, b.Width, b.Height, b.LastModified, 1, SYSDATETIME()
FROM #ScanBatch b
WHERE b.Action = 1
  AND NOT EXISTS (SELECT 1 FROM dbo.ImageIndex i WHERE i.FilePath = b.FilePath);";
                    using var reader = ins.ExecuteReader();
                    while (reader.Read())
                        insertedIds[reader.GetString(1)] = reader.GetInt32(0);
                }
                foreach (var it in batch.Inserts)
                {
                    if (insertedIds.TryGetValue(it.FilePath, out int id)) it.ImageId = id;
                }
            }

            if (batch.Updates.Count > 0)
            {
                using var upd = conn.CreateCommand();
                upd.Transaction = tx;
                upd.CommandText = @"
UPDATE i
SET FileName = b.FileName, Extension = b.Extension, FileSize = b.FileSize,
    Width = b.Width, Height = b.Height, LastModified = b.LastModified, IsAvailable = 1
FROM dbo.ImageIndex i
INNER JOIN #ScanBatch b ON b.Action = 2 AND b.ImageId = i.ImageId;";
                upd.ExecuteNonQuery();
            }

            if (batch.UnavailableIds.Count > 0)
            {
                using var inv = conn.CreateCommand();
                inv.Transaction = tx;
                inv.CommandText = @"
UPDATE i
SET IsAvailable = 0
FROM dbo.ImageIndex i
INNER JOIN #ScanBatch b ON b.Action = 3 AND b.ImageId = i.ImageId
WHERE i.IsAvailable = 1;";
                inv.ExecuteNonQuery();
            }

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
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
