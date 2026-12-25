using LocalImageViewer.Data;
using LocalImageViewer.Forms;

namespace LocalImageViewer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        try
        {
            DatabaseInitializer.EnsureDatabaseAvailable();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "无法连接 SQL Server 数据库 LocalImageViewer。\n\n" +
                "请确认：\n" +
                "  1. SQL Server 服务（MSSQLSERVER）已启动；\n" +
                "  2. 已在 SSMS 中执行 Scripts\\CreateDatabase.sql；\n" +
                "  3. 当前 Windows 账户有该数据库的访问权限。\n\n" +
                "详细信息：" + ex.Message,
                "数据库连接失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        Application.Run(new MainForm());
    }
}
