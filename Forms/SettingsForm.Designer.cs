namespace LocalImageViewer.Forms;

partial class SettingsForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null)) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        lblThumb = new Label();
        trackBarThumbSize = new TrackBar();
        lblThumbValue = new Label();
        lblOpenMode = new Label();
        cboOpenMode = new ComboBox();
        chkReopen = new CheckBox();
        chkHistory = new CheckBox();
        chkSubfolders = new CheckBox();
        btnOk = new Button();
        btnCancel = new Button();
        ((System.ComponentModel.ISupportInitialize)trackBarThumbSize).BeginInit();
        SuspendLayout();
        // 
        // lblThumb
        // 
        lblThumb.AutoSize = true;
        lblThumb.Location = new Point(24, 24);
        lblThumb.Name = "lblThumb";
        lblThumb.Size = new Size(98, 19);
        lblThumb.TabIndex = 0;
        lblThumb.Text = "缩略图大小：";
        // 
        // trackBarThumbSize
        // 
        trackBarThumbSize.LargeChange = 16;
        trackBarThumbSize.Location = new Point(140, 18);
        trackBarThumbSize.Maximum = 256;
        trackBarThumbSize.Minimum = 64;
        trackBarThumbSize.Name = "trackBarThumbSize";
        trackBarThumbSize.Size = new Size(220, 45);
        trackBarThumbSize.SmallChange = 8;
        trackBarThumbSize.TabIndex = 1;
        trackBarThumbSize.TickFrequency = 32;
        trackBarThumbSize.Value = 120;
        trackBarThumbSize.Scroll += trackBarThumbSize_Scroll;
        // 
        // lblThumbValue
        // 
        lblThumbValue.AutoSize = true;
        lblThumbValue.Location = new Point(366, 24);
        lblThumbValue.Name = "lblThumbValue";
        lblThumbValue.Size = new Size(48, 19);
        lblThumbValue.TabIndex = 2;
        lblThumbValue.Text = "120 px";
        // 
        // lblOpenMode
        // 
        lblOpenMode.AutoSize = true;
        lblOpenMode.Location = new Point(24, 78);
        lblOpenMode.Name = "lblOpenMode";
        lblOpenMode.Size = new Size(98, 19);
        lblOpenMode.TabIndex = 3;
        lblOpenMode.Text = "默认浏览模式：";
        // 
        // cboOpenMode
        // 
        cboOpenMode.DropDownStyle = ComboBoxStyle.DropDownList;
        cboOpenMode.FormattingEnabled = true;
        cboOpenMode.Location = new Point(140, 74);
        cboOpenMode.Name = "cboOpenMode";
        cboOpenMode.Size = new Size(280, 27);
        cboOpenMode.TabIndex = 4;
        // 
        // chkReopen
        // 
        chkReopen.AutoSize = true;
        chkReopen.Location = new Point(140, 122);
        chkReopen.Name = "chkReopen";
        chkReopen.Size = new Size(184, 23);
        chkReopen.TabIndex = 5;
        chkReopen.Text = "启动时自动打开上次的文件夹";
        chkReopen.UseVisualStyleBackColor = true;
        // 
        // chkHistory
        // 
        chkHistory.AutoSize = true;
        chkHistory.Location = new Point(140, 156);
        chkHistory.Name = "chkHistory";
        chkHistory.Size = new Size(160, 23);
        chkHistory.TabIndex = 6;
        chkHistory.Text = "记录浏览历史（预览时写入）";
        chkHistory.UseVisualStyleBackColor = true;
        // 
        // chkSubfolders
        // 
        chkSubfolders.AutoSize = true;
        chkSubfolders.Location = new Point(140, 190);
        chkSubfolders.Name = "chkSubfolders";
        chkSubfolders.Size = new Size(290, 23);
        chkSubfolders.TabIndex = 7;
        chkSubfolders.Text = "打开文件夹时包含子文件夹（递归扫描）";
        chkSubfolders.UseVisualStyleBackColor = true;
        // 
        // btnOk
        // 
        btnOk.Location = new Point(232, 246);
        btnOk.Name = "btnOk";
        btnOk.Size = new Size(88, 31);
        btnOk.TabIndex = 8;
        btnOk.Text = "确定";
        btnOk.UseVisualStyleBackColor = true;
        btnOk.Click += btnOk_Click;
        // 
        // btnCancel
        // 
        btnCancel.DialogResult = DialogResult.Cancel;
        btnCancel.Location = new Point(332, 246);
        btnCancel.Name = "btnCancel";
        btnCancel.Size = new Size(88, 31);
        btnCancel.TabIndex = 9;
        btnCancel.Text = "取消";
        btnCancel.UseVisualStyleBackColor = true;
        // 
        // SettingsForm
        // 
        AcceptButton = btnOk;
        AutoScaleDimensions = new SizeF(7F, 17F);
        AutoScaleMode = AutoScaleMode.Font;
        CancelButton = btnCancel;
        ClientSize = new Size(444, 298);
        Controls.Add(btnCancel);
        Controls.Add(btnOk);
        Controls.Add(chkSubfolders);
        Controls.Add(chkHistory);
        Controls.Add(chkReopen);
        Controls.Add(cboOpenMode);
        Controls.Add(lblOpenMode);
        Controls.Add(lblThumbValue);
        Controls.Add(trackBarThumbSize);
        Controls.Add(lblThumb);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "SettingsForm";
        StartPosition = FormStartPosition.CenterParent;
        Text = "设置";
        ResumeLayout(false);
        PerformLayout();
        ((System.ComponentModel.ISupportInitialize)trackBarThumbSize).EndInit();
    }

    private Label lblThumb;
    private TrackBar trackBarThumbSize;
    private Label lblThumbValue;
    private Label lblOpenMode;
    private ComboBox cboOpenMode;
    private CheckBox chkReopen;
    private CheckBox chkHistory;
    private CheckBox chkSubfolders;
    private Button btnOk;
    private Button btnCancel;
}
