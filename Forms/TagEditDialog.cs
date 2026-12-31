using LocalImageViewer.Models;

namespace LocalImageViewer.Forms;

public partial class TagEditDialog : Form
{
    private readonly List<Tag> _tags;

    public List<int> CheckedTagIds { get; } = new();

    public List<string> NewTagNames { get; } = new();

    public TagEditDialog(List<Tag> allTags, List<int> checkedTagIds)
        : this(allTags, checkedTagIds, "编辑标签", "勾选要关联到当前图片的标签：", true)
    {
    }

    public TagEditDialog(List<Tag> allTags, List<int> checkedTagIds, string title, string hint, bool allowNewTags)
    {
        InitializeComponent();

        if (!string.IsNullOrEmpty(title)) Text = title;
        if (!string.IsNullOrEmpty(hint)) lblHint.Text = hint;
        txtNewTag.Visible = allowNewTags;
        btnAddTag.Visible = allowNewTags;

        _tags = allTags ?? new List<Tag>();
        var checkedSet = new HashSet<int>(checkedTagIds ?? new List<int>());

        foreach (var tag in _tags)
            checkedListBoxTags.Items.Add(tag, checkedSet.Contains(tag.TagId));
    }

    private void btnAddTag_Click(object sender, EventArgs e)
    {
        string name = txtNewTag.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show("请输入标签名称。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (name.Length > 50)
        {
            MessageBox.Show("标签名称不能超过 50 个字符。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        for (int i = 0; i < checkedListBoxTags.Items.Count; i++)
        {
            if (checkedListBoxTags.Items[i] is Tag t &&
                string.Equals(t.TagName, name, StringComparison.OrdinalIgnoreCase))
            {
                checkedListBoxTags.SetItemChecked(i, true);
                txtNewTag.Clear();
                return;
            }
        }

        checkedListBoxTags.Items.Add(new Tag { TagId = 0, TagName = name }, true);
        txtNewTag.Clear();
    }

    private void btnOk_Click(object sender, EventArgs e)
    {
        CheckedTagIds.Clear();
        NewTagNames.Clear();

        foreach (object obj in checkedListBoxTags.CheckedItems)
        {
            if (obj is Tag t)
            {
                if (t.TagId > 0) CheckedTagIds.Add(t.TagId);
                else NewTagNames.Add(t.TagName);
            }
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
