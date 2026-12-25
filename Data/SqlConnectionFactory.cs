using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Data;

public static class SqlConnectionFactory
{
    public static string ConnectionString { get; set; } =
        "Server=.;Database=LocalImageViewer;Integrated Security=True;TrustServerCertificate=True;";

    public static SqlConnection Create()
    {
        return new SqlConnection(ConnectionString);
    }

    public static SqlConnection Open()
    {
        var conn = Create();
        conn.Open();
        return conn;
    }
}
