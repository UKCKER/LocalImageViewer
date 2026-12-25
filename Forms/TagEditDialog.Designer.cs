namespace LocalImageViewer.Forms;

partial class TagEditDialog
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null)) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        lblHint = new Label();
        checkedListBoxTags = new CheckedListBox();
        txtNewTag = new TextBox();
        btnAddTag = new Button();
        btnOk = new Button();
        btnCancel = new Button();
        SuspendLayout();
        // 
        // lblHint
        // 
        lblHint.AutoSize = true;
        lblHint.Location = new Point(12, 12);
        lblHint.Name = "lblHint";
        lblHint.Size = new Size(226, 19);
        lblHint.TabIndex = 0;
        lblHint.Text = "勾选要关联到当前图片的标签：";
        // 
        // checkedListBoxTags
        // 
        checkedListBoxTags.CheckOnClick = true;
        checkedListBoxTags.FormattingEnabled = true;
        checkedListBoxTags.IntegralHeight = false;
        checkedListBoxTags.Location = new Point(12, 38);
        checkedListBoxTags.Name = "checkedListBoxTags";
        checkedListBoxTags.Size = new Size(396, 250);
        checkedListBoxTags.TabIndex = 1;
        // 
        // txtNewTag
        // 
        txtNewTag.Location = new Point(12, 300);
        txtNewTag.Name = "txtNewTag";
        txtNewTag.PlaceholderText = "输入新标签名称";
        txtNewTag.Size = new Size(240, 27);
        txtNewTag.TabIndex = 2;
        // 
        // btnAddTag
        // 
        btnAddTag.Location = new Point(260, 298);
        btnAddTag.Name = "btnAddTag";
        btnAddTag.Size = new Size(148, 31);
        btnAddTag.TabIndex = 3;
        btnAddTag.Text = "添加并勾选";
        btnAddTag.UseVisualStyleBackColor = true;
        btnAddTag.Click += btnAddTag_Click;
        // 
        // btnOk
        // 
        btnOk.Location = new Point(228, 342);
        btnOk.Name = "btnOk";
        btnOk.Size = new Size(84, 30);
        btnOk.TabIndex = 4;
        btnOk.Text = "确定";
        btnOk.UseVisualStyleBackColor = true;
        btnOk.Click += btnOk_Click;
        // 
        // btnCancel
        // 
        btnCancel.DialogResult = DialogResult.Cancel;
        btnCancel.Location = new Point(324, 342);
        btnCancel.Name = "btnCancel";
        btnCancel.Size = new Size(84, 30);
        btnCancel.TabIndex = 5;
        btnCancel.Text = "取消";
        btnCancel.UseVisualStyleBackColor = true;
        // 
        // TagEditDialog
        // 
        AcceptButton = btnOk;
        AutoScaleDimensions = new SizeF(7F, 17F);
        AutoScaleMode = AutoScaleMode.Font;
        CancelButton = btnCancel;
        ClientSize = new Size(420, 384);
        Controls.Add(btnCancel);
        Controls.Add(btnOk);
        Controls.Add(btnAddTag);
        Controls.Add(txtNewTag);
        Controls.Add(checkedListBoxTags);
        Controls.Add(lblHint);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "TagEditDialog";
        StartPosition = FormStartPosition.CenterParent;
        Text = "编辑标签";
        ResumeLayout(false);
        PerformLayout();
    }

    private Label lblHint;
    private CheckedListBox checkedListBoxTags;
    private TextBox txtNewTag;
    private Button btnAddTag;
    private Button btnOk;
    private Button btnCancel;
}
