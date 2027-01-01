using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using LocalImageViewer.Data;
using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Tests;

internal static class TestEnv
{
    public static readonly string Root = Path.Combine(Path.GetTempPath(), "LocalImageViewerTests");
    public static readonly string QueryDir = Path.Combine(Root, "query");
    public static readonly string RecDir = Path.Combine(Root, "recursive");
    public static readonly string BatchDir = Path.Combine(Root, "batch");
    public static readonly string PagingDir = Path.Combine(Root, "paging_images");
    public static readonly string BenchDir = Path.Combine(Root, "bench");

    public static int Pass;
    public static int Fail;

    public static void Check(string name, bool ok, string detail = "")
    {
        if (ok) Pass++; else Fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}  {detail}");
    }

    public static int ScalarInt(string sql, params (string, object)[] ps)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public static void Exec(string sql, params (string, object)[] ps)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v);
        cmd.ExecuteNonQuery();
    }

    public static int Count(string table) => ScalarInt($"SELECT COUNT(*) FROM dbo.{table}");

    public static string EscapeLike(string value)
    {
        return value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("[", @"\[");
    }

    public static void DeleteRowsUnder(string folder)
    {
        string pattern = EscapeLike(folder.TrimEnd('\\') + "\\") + "%";
        Exec(@"DELETE FROM dbo.ImageTags WHERE ImageId IN (SELECT ImageId FROM dbo.ImageIndex WHERE FilePath LIKE @p ESCAPE '\');
DELETE FROM dbo.Favorites WHERE ImageId IN (SELECT ImageId FROM dbo.ImageIndex WHERE FilePath LIKE @p ESCAPE '\');
DELETE FROM dbo.ImageIndex WHERE FilePath LIKE @p ESCAPE '\';", ("@p", pattern));
    }

    public static void CleanupAllRowsAndTags()
    {
        DeleteRowsUnder(Root);
        DeleteRowsUnder(PagingDir);
        Exec("DELETE FROM dbo.Tags WHERE TagName LIKE N'lotest[_]%' ESCAPE N'\\';");
        DeleteRowsUnder(BenchDir);
    }

    public static void DeleteDir(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        catch { }
    }

    public static void MakePng(string path, int width, int height, DateTime? modified = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using var bmp = new Bitmap(width, height);
        using (var g = Graphics.FromImage(bmp))
            g.Clear(Color.FromArgb(40 + width % 200, 80 + height % 150, 120));
        bmp.Save(path, ImageFormat.Png);
        if (modified.HasValue) File.SetLastWriteTime(path, modified.Value);
    }
}
