using System.Data;
using Microsoft.Data.SqlClient;

namespace LocalImageViewer.Data;

public class SettingsRepository
{
    public string Get(string key, string defaultValue = null)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT SettingValue FROM dbo.AppSettings WHERE SettingKey = @key;";
        cmd.Parameters.AddWithValue("@key", key);
        object value = cmd.ExecuteScalar();
        return value == null || value == DBNull.Value ? defaultValue : Convert.ToString(value);
    }

    public void Set(string key, string value)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
UPDATE dbo.AppSettings SET SettingValue = @value WHERE SettingKey = @key;
IF @@ROWCOUNT = 0
    INSERT INTO dbo.AppSettings (SettingKey, SettingValue) VALUES (@key, @value);";
        cmd.Parameters.AddWithValue("@key", key);
        cmd.Parameters.AddWithValue("@value", (object)value ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }
}
