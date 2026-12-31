using LocalImageViewer.Data;

namespace LocalImageViewer.Forms;

public partial class SettingsForm : Form
{
    private readonly SettingsRepository _repo = new();

    public SettingsForm()
    {
        InitializeComponent();

        cboOpenMode.Items.AddRange(new object[]
        {
            "打开文件夹后停在缩略图列表",
            "打开文件夹后自动预览第一张"
        });

        int size;
        if (!int.TryParse(_repo.Get("ThumbnailSize", "120"), out size)) size = 120;
        size = Math.Clamp(size, 64, 256);

        trackBarThumbSize.Value = size;
        lblThumbValue.Text = size + " px";

        cboOpenMode.SelectedIndex = _repo.Get("OpenFolderMode", "0") == "1" ? 1 : 0;
        chkReopen.Checked = _repo.Get("ReopenLastFolder", "0") == "1";
        chkHistory.Checked = _repo.Get("RecordHistory", "1") == "1";
        chkSubfolders.Checked = _repo.Get("IncludeSubfolders", "0") == "1";
    }

    private void trackBarThumbSize_Scroll(object sender, EventArgs e)
    {
        lblThumbValue.Text = trackBarThumbSize.Value + " px";
    }

    private void btnOk_Click(object sender, EventArgs e)
    {
        try
        {
            _repo.Set("ThumbnailSize", trackBarThumbSize.Value.ToString());
            _repo.Set("OpenFolderMode", cboOpenMode.SelectedIndex == 1 ? "1" : "0");
            _repo.Set("ReopenLastFolder", chkReopen.Checked ? "1" : "0");
            _repo.Set("RecordHistory", chkHistory.Checked ? "1" : "0");
            _repo.Set("IncludeSubfolders", chkSubfolders.Checked ? "1" : "0");
        }
        catch (Exception ex)
        {
            MessageBox.Show("保存设置失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
