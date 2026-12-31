namespace LocalImageViewer.Forms;

partial class MainForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null)) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        menuStrip1 = new MenuStrip();
        mnuFile = new ToolStripMenuItem();
        tsmiOpenFolder = new ToolStripMenuItem();
        tsmiExportList = new ToolStripMenuItem();
        tsmiExportSelected = new ToolStripMenuItem();
        tsmiSepFile = new ToolStripSeparator();
        tsmiExit = new ToolStripMenuItem();
        mnuImage = new ToolStripMenuItem();
        tsmiFavorite = new ToolStripMenuItem();
        tsmiEditTags = new ToolStripMenuItem();
        tsmiBatchAddTag = new ToolStripMenuItem();
        tsmiBatchRemoveTag = new ToolStripMenuItem();
        tsmiSepImage = new ToolStripSeparator();
        tsmiRotate = new ToolStripMenuItem();
        tsmiDelete = new ToolStripMenuItem();
        tsmiClearSelection = new ToolStripMenuItem();
        mnuView = new ToolStripMenuItem();
        tsmiRefresh = new ToolStripMenuItem();
        mnuHelp = new ToolStripMenuItem();
        tsmiAbout = new ToolStripMenuItem();
        toolStrip1 = new ToolStrip();
        btnOpenFolder = new ToolStripButton();
        btnPrev = new ToolStripButton();
        btnNext = new ToolStripButton();
        toolSep1 = new ToolStripSeparator();
        btnFavorite = new ToolStripButton();
        btnEditTags = new ToolStripButton();
        btnRotate = new ToolStripButton();
        btnDelete = new ToolStripButton();
        btnLoadMore = new ToolStripButton();
        toolSep2 = new ToolStripSeparator();
        btnSettings = new ToolStripButton();
        splitContainer1 = new SplitContainer();
        treeViewNav = new TreeView();
        panelFilter = new Panel();
        txtSearch = new TextBox();
        lblSearch = new Label();
        lblExt = new Label();
        cboExtension = new ComboBox();
        lblDate = new Label();
        dtpFrom = new DateTimePicker();
        lblSize = new Label();
        numMinSize = new NumericUpDown();
        lblTo = new Label();
        numMaxSize = new NumericUpDown();
        lblWidth = new Label();
        numMinWidth = new NumericUpDown();
        lblWidthTo = new Label();
        numMaxWidth = new NumericUpDown();
        lblHeight = new Label();
        numMinHeight = new NumericUpDown();
        lblHeightTo = new Label();
        numMaxHeight = new NumericUpDown();
        lblOrientation = new Label();
        cboOrientation = new ComboBox();
        lblSort = new Label();
        cboSortField = new ComboBox();
        cboSortDirection = new ComboBox();
        btnApplyFilter = new Button();
        btnClearFilter = new Button();
        listView1 = new ListView();
        imageList1 = new ImageList(components);
        statusStrip1 = new StatusStrip();
        tsLblCount = new ToolStripStatusLabel();
        tsLblSelection = new ToolStripStatusLabel();
        tsLblStatus = new ToolStripStatusLabel();
        tsLblFolder = new ToolStripStatusLabel();
        menuStrip1.SuspendLayout();
        toolStrip1.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
        splitContainer1.Panel1.SuspendLayout();
        splitContainer1.Panel2.SuspendLayout();
        splitContainer1.SuspendLayout();
        panelFilter.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)numMinSize).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numMaxSize).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numMinWidth).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numMaxWidth).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numMinHeight).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numMaxHeight).BeginInit();
        statusStrip1.SuspendLayout();
        SuspendLayout();
        // 
        // menuStrip1
        // 
        menuStrip1.Items.AddRange(new ToolStripItem[] { mnuFile, mnuImage, mnuView, mnuHelp });
        menuStrip1.Location = new Point(0, 0);
        menuStrip1.Name = "menuStrip1";
        menuStrip1.Size = new Size(1180, 25);
        menuStrip1.TabIndex = 0;
        menuStrip1.Text = "menuStrip1";
        // 
        // mnuFile
        // 
        mnuFile.DropDownItems.AddRange(new ToolStripItem[] { tsmiOpenFolder, tsmiExportList, tsmiExportSelected, tsmiSepFile, tsmiExit });
        mnuFile.Name = "mnuFile";
        mnuFile.Size = new Size(44, 21);
        mnuFile.Text = "文件";
        // 
        // tsmiOpenFolder
        // 
        tsmiOpenFolder.Name = "tsmiOpenFolder";
        tsmiOpenFolder.ShortcutKeys = Keys.Control | Keys.O;
        tsmiOpenFolder.Text = "打开文件夹...";
        tsmiOpenFolder.Click += tsmiOpenFolder_Click;
        // 
        // tsmiExportList
        // 
        tsmiExportList.Name = "tsmiExportList";
        tsmiExportList.Text = "导出全部结果为 CSV...";
        tsmiExportList.Click += tsmiExportList_Click;
        // 
        // tsmiExportSelected
        // 
        tsmiExportSelected.Name = "tsmiExportSelected";
        tsmiExportSelected.Text = "导出所选为 CSV...";
        tsmiExportSelected.Click += tsmiExportSelected_Click;
        // 
        // tsmiSepFile
        // 
        tsmiSepFile.Name = "tsmiSepFile";
        // 
        // tsmiExit
        // 
        tsmiExit.Name = "tsmiExit";
        tsmiExit.Text = "退出";
        tsmiExit.Click += tsmiExit_Click;
        // 
        // mnuImage
        // 
        mnuImage.DropDownItems.AddRange(new ToolStripItem[] { tsmiFavorite, tsmiEditTags, tsmiBatchAddTag, tsmiBatchRemoveTag, tsmiSepImage, tsmiRotate, tsmiDelete, tsmiClearSelection });
        mnuImage.Name = "mnuImage";
        mnuImage.Size = new Size(44, 21);
        mnuImage.Text = "图片";
        // 
        // tsmiFavorite
        // 
        tsmiFavorite.Name = "tsmiFavorite";
        tsmiFavorite.ShortcutKeys = Keys.Control | Keys.D;
        tsmiFavorite.Text = "收藏 / 取消收藏";
        tsmiFavorite.Click += tsmiFavorite_Click;
        // 
        // tsmiEditTags
        // 
        tsmiEditTags.Name = "tsmiEditTags";
        tsmiEditTags.Text = "编辑标签...";
        tsmiEditTags.Click += tsmiEditTags_Click;
        // 
        // tsmiBatchAddTag
        // 
        tsmiBatchAddTag.Name = "tsmiBatchAddTag";
        tsmiBatchAddTag.Text = "为所选批量添加标签...";
        tsmiBatchAddTag.Click += tsmiBatchAddTag_Click;
        // 
        // tsmiBatchRemoveTag
        // 
        tsmiBatchRemoveTag.Name = "tsmiBatchRemoveTag";
        tsmiBatchRemoveTag.Text = "从所选批量移除标签...";
        tsmiBatchRemoveTag.Click += tsmiBatchRemoveTag_Click;
        // 
        // tsmiSepImage
        // 
        tsmiSepImage.Name = "tsmiSepImage";
        // 
        // tsmiRotate
        // 
        tsmiRotate.Name = "tsmiRotate";
        tsmiRotate.Text = "顺时针旋转预览（90°）";
        tsmiRotate.Click += tsmiRotate_Click;
        // 
        // tsmiDelete
        // 
        tsmiDelete.Name = "tsmiDelete";
        tsmiDelete.ShortcutKeys = Keys.Delete;
        tsmiDelete.Text = "删除到回收站";
        tsmiDelete.Click += tsmiDelete_Click;
        // 
        // tsmiClearSelection
        // 
        tsmiClearSelection.Name = "tsmiClearSelection";
        tsmiClearSelection.ShortcutKeys = Keys.Control | Keys.Shift | Keys.A;
        tsmiClearSelection.Text = "取消选择";
        tsmiClearSelection.Click += tsmiClearSelection_Click;
        // 
        // mnuView
        // 
        mnuView.DropDownItems.AddRange(new ToolStripItem[] { tsmiRefresh });
        mnuView.Name = "mnuView";
        mnuView.Size = new Size(44, 21);
        mnuView.Text = "视图";
        // 
        // tsmiRefresh
        // 
        tsmiRefresh.Name = "tsmiRefresh";
        tsmiRefresh.ShortcutKeys = Keys.F5;
        tsmiRefresh.Text = "刷新";
        tsmiRefresh.Click += tsmiRefresh_Click;
        // 
        // mnuHelp
        // 
        mnuHelp.DropDownItems.AddRange(new ToolStripItem[] { tsmiAbout });
        mnuHelp.Name = "mnuHelp";
        mnuHelp.Size = new Size(44, 21);
        mnuHelp.Text = "帮助";
        // 
        // tsmiAbout
        // 
        tsmiAbout.Name = "tsmiAbout";
        tsmiAbout.Text = "关于";
        tsmiAbout.Click += tsmiAbout_Click;
        // 
        // toolStrip1
        // 
        toolStrip1.GripStyle = ToolStripGripStyle.Hidden;
        toolStrip1.Items.AddRange(new ToolStripItem[]
        {
            btnOpenFolder, btnPrev, btnNext, toolSep1, btnFavorite, btnEditTags, btnRotate, btnDelete, btnLoadMore, toolSep2, btnSettings
        });
        toolStrip1.Location = new Point(0, 25);
        toolStrip1.Name = "toolStrip1";
        toolStrip1.Size = new Size(1180, 27);
        toolStrip1.TabIndex = 1;
        // 
        // btnOpenFolder
        // 
        btnOpenFolder.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnOpenFolder.Name = "btnOpenFolder";
        btnOpenFolder.Text = "打开文件夹";
        btnOpenFolder.Click += btnOpenFolder_Click;
        // 
        // btnPrev
        // 
        btnPrev.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnPrev.Name = "btnPrev";
        btnPrev.Text = "◀ 上一张";
        btnPrev.Click += btnPrev_Click;
        // 
        // btnNext
        // 
        btnNext.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnNext.Name = "btnNext";
        btnNext.Text = "下一张 ▶";
        btnNext.Click += btnNext_Click;
        // 
        // toolSep1
        // 
        toolSep1.Name = "toolSep1";
        // 
        // btnFavorite
        // 
        btnFavorite.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnFavorite.Name = "btnFavorite";
        btnFavorite.Text = "☆ 收藏";
        btnFavorite.Click += btnFavorite_Click;
        // 
        // btnEditTags
        // 
        btnEditTags.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnEditTags.Name = "btnEditTags";
        btnEditTags.Text = "标签";
        btnEditTags.Click += btnEditTags_Click;
        // 
        // btnRotate
        // 
        btnRotate.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnRotate.Name = "btnRotate";
        btnRotate.Text = "↻ 旋转";
        btnRotate.Click += btnRotate_Click;
        // 
        // btnDelete
        // 
        btnDelete.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnDelete.Name = "btnDelete";
        btnDelete.Text = "删除";
        btnDelete.Click += btnDelete_Click;
        // 
        // btnLoadMore
        // 
        btnLoadMore.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnLoadMore.Enabled = false;
        btnLoadMore.Name = "btnLoadMore";
        btnLoadMore.Text = "加载更多";
        btnLoadMore.Click += btnLoadMore_Click;
        // 
        // toolSep2
        // 
        toolSep2.Name = "toolSep2";
        // 
        // btnSettings
        // 
        btnSettings.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnSettings.Name = "btnSettings";
        btnSettings.Text = "设置";
        btnSettings.Click += btnSettings_Click;
        // 
        // splitContainer1
        // 
        splitContainer1.Dock = DockStyle.Fill;
        splitContainer1.FixedPanel = FixedPanel.Panel1;
        splitContainer1.Location = new Point(0, 52);
        splitContainer1.Name = "splitContainer1";
        splitContainer1.Panel1.Controls.Add(treeViewNav);
        splitContainer1.Panel1.Controls.Add(panelFilter);
        splitContainer1.Panel1MinSize = 230;
        splitContainer1.Panel2.Controls.Add(listView1);
        splitContainer1.Panel2MinSize = 500;
        splitContainer1.Size = new Size(1180, 666);
        splitContainer1.SplitterDistance = 244;
        splitContainer1.TabIndex = 2;
        // 
        // treeViewNav
        // 
        treeViewNav.Dock = DockStyle.Fill;
        treeViewNav.FullRowSelect = true;
        treeViewNav.HideSelection = false;
        treeViewNav.Location = new Point(0, 0);
        treeViewNav.Name = "treeViewNav";
        treeViewNav.Size = new Size(244, 242);
        treeViewNav.TabIndex = 0;
        treeViewNav.AfterSelect += treeViewNav_AfterSelect;
        // 
        // panelFilter
        // 
        panelFilter.Controls.Add(txtSearch);
        panelFilter.Controls.Add(lblSearch);
        panelFilter.Controls.Add(lblExt);
        panelFilter.Controls.Add(cboExtension);
        panelFilter.Controls.Add(lblDate);
        panelFilter.Controls.Add(dtpFrom);
        panelFilter.Controls.Add(lblSize);
        panelFilter.Controls.Add(numMinSize);
        panelFilter.Controls.Add(lblTo);
        panelFilter.Controls.Add(numMaxSize);
        panelFilter.Controls.Add(lblWidth);
        panelFilter.Controls.Add(numMinWidth);
        panelFilter.Controls.Add(lblWidthTo);
        panelFilter.Controls.Add(numMaxWidth);
        panelFilter.Controls.Add(lblHeight);
        panelFilter.Controls.Add(numMinHeight);
        panelFilter.Controls.Add(lblHeightTo);
        panelFilter.Controls.Add(numMaxHeight);
        panelFilter.Controls.Add(lblOrientation);
        panelFilter.Controls.Add(cboOrientation);
        panelFilter.Controls.Add(lblSort);
        panelFilter.Controls.Add(cboSortField);
        panelFilter.Controls.Add(cboSortDirection);
        panelFilter.Controls.Add(btnApplyFilter);
        panelFilter.Controls.Add(btnClearFilter);
        panelFilter.Dock = DockStyle.Bottom;
        panelFilter.Location = new Point(0, 242);
        panelFilter.Name = "panelFilter";
        panelFilter.Size = new Size(244, 424);
        panelFilter.TabIndex = 1;
        // 
        // lblSearch
        // 
        lblSearch.AutoSize = true;
        lblSearch.Location = new Point(10, 8);
        lblSearch.Name = "lblSearch";
        lblSearch.Size = new Size(54, 17);
        lblSearch.TabIndex = 0;
        lblSearch.Text = "文件名";
        // 
        // txtSearch
        // 
        txtSearch.Location = new Point(10, 28);
        txtSearch.Name = "txtSearch";
        txtSearch.PlaceholderText = "按文件名搜索，回车筛选";
        txtSearch.Size = new Size(224, 27);
        txtSearch.TabIndex = 1;
        txtSearch.KeyDown += txtSearch_KeyDown;
        // 
        // lblExt
        // 
        lblExt.AutoSize = true;
        lblExt.Location = new Point(10, 60);
        lblExt.Name = "lblExt";
        lblExt.Size = new Size(34, 17);
        lblExt.TabIndex = 2;
        lblExt.Text = "格式";
        // 
        // cboExtension
        // 
        cboExtension.DropDownStyle = ComboBoxStyle.DropDownList;
        cboExtension.FormattingEnabled = true;
        cboExtension.Location = new Point(10, 80);
        cboExtension.Name = "cboExtension";
        cboExtension.Size = new Size(102, 27);
        cboExtension.TabIndex = 3;
        // 
        // lblDate
        // 
        lblDate.AutoSize = true;
        lblDate.Location = new Point(122, 60);
        lblDate.Name = "lblDate";
        lblDate.Size = new Size(110, 17);
        lblDate.TabIndex = 4;
        lblDate.Text = "修改时间自";
        // 
        // dtpFrom
        // 
        dtpFrom.CustomFormat = "yyyy-MM-dd";
        dtpFrom.Format = DateTimePickerFormat.Custom;
        dtpFrom.Location = new Point(122, 80);
        dtpFrom.Name = "dtpFrom";
        dtpFrom.ShowCheckBox = true;
        dtpFrom.Size = new Size(112, 27);
        dtpFrom.TabIndex = 5;
        // 
        // lblSize
        // 
        lblSize.AutoSize = true;
        lblSize.Location = new Point(10, 112);
        lblSize.Name = "lblSize";
        lblSize.Size = new Size(104, 17);
        lblSize.TabIndex = 6;
        lblSize.Text = "大小范围 (KB)";
        // 
        // numMinSize
        // 
        numMinSize.Increment = new decimal(new int[] { 100, 0, 0, 0 });
        numMinSize.Location = new Point(10, 132);
        numMinSize.Maximum = new decimal(new int[] { 1048576, 0, 0, 0 });
        numMinSize.Name = "numMinSize";
        numMinSize.Size = new Size(100, 27);
        numMinSize.TabIndex = 7;
        // 
        // lblTo
        // 
        lblTo.AutoSize = true;
        lblTo.Location = new Point(114, 136);
        lblTo.Name = "lblTo";
        lblTo.Size = new Size(17, 17);
        lblTo.TabIndex = 8;
        lblTo.Text = "至";
        // 
        // numMaxSize
        // 
        numMaxSize.Increment = new decimal(new int[] { 100, 0, 0, 0 });
        numMaxSize.Location = new Point(134, 132);
        numMaxSize.Maximum = new decimal(new int[] { 1048576, 0, 0, 0 });
        numMaxSize.Name = "numMaxSize";
        numMaxSize.Size = new Size(100, 27);
        numMaxSize.TabIndex = 9;
        // 
        // lblWidth
        // 
        lblWidth.AutoSize = true;
        lblWidth.Location = new Point(10, 164);
        lblWidth.Name = "lblWidth";
        lblWidth.Size = new Size(104, 17);
        lblWidth.TabIndex = 10;
        lblWidth.Text = "宽度范围 (px)";
        // 
        // numMinWidth
        // 
        numMinWidth.Increment = new decimal(new int[] { 100, 0, 0, 0 });
        numMinWidth.Location = new Point(10, 184);
        numMinWidth.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
        numMinWidth.Name = "numMinWidth";
        numMinWidth.Size = new Size(100, 27);
        numMinWidth.TabIndex = 11;
        // 
        // lblWidthTo
        // 
        lblWidthTo.AutoSize = true;
        lblWidthTo.Location = new Point(114, 188);
        lblWidthTo.Name = "lblWidthTo";
        lblWidthTo.Size = new Size(17, 17);
        lblWidthTo.TabIndex = 12;
        lblWidthTo.Text = "至";
        // 
        // numMaxWidth
        // 
        numMaxWidth.Increment = new decimal(new int[] { 100, 0, 0, 0 });
        numMaxWidth.Location = new Point(134, 184);
        numMaxWidth.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
        numMaxWidth.Name = "numMaxWidth";
        numMaxWidth.Size = new Size(100, 27);
        numMaxWidth.TabIndex = 13;
        // 
        // lblHeight
        // 
        lblHeight.AutoSize = true;
        lblHeight.Location = new Point(10, 216);
        lblHeight.Name = "lblHeight";
        lblHeight.Size = new Size(104, 17);
        lblHeight.TabIndex = 14;
        lblHeight.Text = "高度范围 (px)";
        // 
        // numMinHeight
        // 
        numMinHeight.Increment = new decimal(new int[] { 100, 0, 0, 0 });
        numMinHeight.Location = new Point(10, 236);
        numMinHeight.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
        numMinHeight.Name = "numMinHeight";
        numMinHeight.Size = new Size(100, 27);
        numMinHeight.TabIndex = 15;
        // 
        // lblHeightTo
        // 
        lblHeightTo.AutoSize = true;
        lblHeightTo.Location = new Point(114, 240);
        lblHeightTo.Name = "lblHeightTo";
        lblHeightTo.Size = new Size(17, 17);
        lblHeightTo.TabIndex = 16;
        lblHeightTo.Text = "至";
        // 
        // numMaxHeight
        // 
        numMaxHeight.Increment = new decimal(new int[] { 100, 0, 0, 0 });
        numMaxHeight.Location = new Point(134, 236);
        numMaxHeight.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
        numMaxHeight.Name = "numMaxHeight";
        numMaxHeight.Size = new Size(100, 27);
        numMaxHeight.TabIndex = 17;
        // 
        // lblOrientation
        // 
        lblOrientation.AutoSize = true;
        lblOrientation.Location = new Point(10, 268);
        lblOrientation.Name = "lblOrientation";
        lblOrientation.Size = new Size(90, 17);
        lblOrientation.TabIndex = 18;
        lblOrientation.Text = "方向 / 比例";
        // 
        // cboOrientation
        // 
        cboOrientation.DropDownStyle = ComboBoxStyle.DropDownList;
        cboOrientation.FormattingEnabled = true;
        cboOrientation.Location = new Point(10, 288);
        cboOrientation.Name = "cboOrientation";
        cboOrientation.Size = new Size(224, 27);
        cboOrientation.TabIndex = 19;
        // 
        // lblSort
        // 
        lblSort.AutoSize = true;
        lblSort.Location = new Point(10, 320);
        lblSort.Name = "lblSort";
        lblSort.Size = new Size(60, 17);
        lblSort.TabIndex = 20;
        lblSort.Text = "排序方式";
        // 
        // cboSortField
        // 
        cboSortField.DropDownStyle = ComboBoxStyle.DropDownList;
        cboSortField.FormattingEnabled = true;
        cboSortField.Location = new Point(10, 340);
        cboSortField.Name = "cboSortField";
        cboSortField.Size = new Size(132, 27);
        cboSortField.TabIndex = 21;
        cboSortField.SelectedIndexChanged += cboSort_SelectedIndexChanged;
        // 
        // cboSortDirection
        // 
        cboSortDirection.DropDownStyle = ComboBoxStyle.DropDownList;
        cboSortDirection.FormattingEnabled = true;
        cboSortDirection.Location = new Point(150, 340);
        cboSortDirection.Name = "cboSortDirection";
        cboSortDirection.Size = new Size(84, 27);
        cboSortDirection.TabIndex = 22;
        cboSortDirection.SelectedIndexChanged += cboSort_SelectedIndexChanged;
        // 
        // btnApplyFilter
        // 
        btnApplyFilter.Location = new Point(10, 382);
        btnApplyFilter.Name = "btnApplyFilter";
        btnApplyFilter.Size = new Size(104, 30);
        btnApplyFilter.TabIndex = 23;
        btnApplyFilter.Text = "筛选";
        btnApplyFilter.UseVisualStyleBackColor = true;
        btnApplyFilter.Click += btnApplyFilter_Click;
        // 
        // btnClearFilter
        // 
        btnClearFilter.Location = new Point(122, 382);
        btnClearFilter.Name = "btnClearFilter";
        btnClearFilter.Size = new Size(112, 30);
        btnClearFilter.TabIndex = 24;
        btnClearFilter.Text = "清除条件";
        btnClearFilter.UseVisualStyleBackColor = true;
        btnClearFilter.Click += btnClearFilter_Click;
        // 
        // listView1
        // 
        listView1.Dock = DockStyle.Fill;
        listView1.HideSelection = false;
        listView1.LargeImageList = imageList1;
        listView1.Location = new Point(0, 0);
        listView1.MultiSelect = true;
        listView1.Name = "listView1";
        listView1.Size = new Size(932, 666);
        listView1.TabIndex = 0;
        listView1.UseCompatibleStateImageBehavior = false;
        listView1.View = View.LargeIcon;
        listView1.ItemActivate += listView1_ItemActivate;
        listView1.KeyDown += listView1_KeyDown;
        // 
        // imageList1
        // 
        imageList1.ColorDepth = ColorDepth.Depth32Bit;
        imageList1.ImageSize = new Size(120, 120);
        imageList1.TransparentColor = Color.Transparent;
        // 
        // statusStrip1
        // 
        statusStrip1.Items.AddRange(new ToolStripItem[] { tsLblCount, tsLblSelection, tsLblStatus, tsLblFolder });
        statusStrip1.Location = new Point(0, 718);
        statusStrip1.Name = "statusStrip1";
        statusStrip1.Size = new Size(1180, 22);
        statusStrip1.TabIndex = 3;
        // 
        // tsLblCount
        // 
        tsLblCount.Name = "tsLblCount";
        tsLblCount.Text = "共 0 张";
        // 
        // tsLblSelection
        // 
        tsLblSelection.Name = "tsLblSelection";
        tsLblSelection.Text = "已选 0 张";
        // 
        // tsLblStatus
        // 
        tsLblStatus.Name = "tsLblStatus";
        tsLblStatus.Size = new Size(700, 17);
        tsLblStatus.Spring = true;
        tsLblStatus.Text = "就绪";
        tsLblStatus.TextAlign = ContentAlignment.MiddleLeft;
        // 
        // tsLblFolder
        // 
        tsLblFolder.Name = "tsLblFolder";
        tsLblFolder.Text = "未打开文件夹";
        // 
        // MainForm
        // 
        AutoScaleDimensions = new SizeF(7F, 17F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1180, 740);
        Controls.Add(splitContainer1);
        Controls.Add(toolStrip1);
        Controls.Add(menuStrip1);
        Controls.Add(statusStrip1);
        KeyPreview = true;
        MainMenuStrip = menuStrip1;
        MinimumSize = new Size(900, 600);
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "本地图片浏览器";
        Load += MainForm_Load;
        menuStrip1.ResumeLayout(false);
        menuStrip1.PerformLayout();
        toolStrip1.ResumeLayout(false);
        toolStrip1.PerformLayout();
        splitContainer1.Panel1.ResumeLayout(false);
        splitContainer1.Panel2.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
        splitContainer1.ResumeLayout(false);
        panelFilter.ResumeLayout(false);
        panelFilter.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)numMinSize).EndInit();
        ((System.ComponentModel.ISupportInitialize)numMaxSize).EndInit();
        ((System.ComponentModel.ISupportInitialize)numMinWidth).EndInit();
        ((System.ComponentModel.ISupportInitialize)numMaxWidth).EndInit();
        ((System.ComponentModel.ISupportInitialize)numMinHeight).EndInit();
        ((System.ComponentModel.ISupportInitialize)numMaxHeight).EndInit();
        statusStrip1.ResumeLayout(false);
        statusStrip1.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }

    private MenuStrip menuStrip1;
    private ToolStripMenuItem mnuFile;
    private ToolStripMenuItem tsmiOpenFolder;
    private ToolStripMenuItem tsmiExportList;
    private ToolStripMenuItem tsmiExportSelected;
    private ToolStripSeparator tsmiSepFile;
    private ToolStripMenuItem tsmiExit;
    private ToolStripMenuItem mnuImage;
    private ToolStripMenuItem tsmiFavorite;
    private ToolStripMenuItem tsmiEditTags;
    private ToolStripMenuItem tsmiBatchAddTag;
    private ToolStripMenuItem tsmiBatchRemoveTag;
    private ToolStripSeparator tsmiSepImage;
    private ToolStripMenuItem tsmiRotate;
    private ToolStripMenuItem tsmiDelete;
    private ToolStripMenuItem tsmiClearSelection;
    private ToolStripMenuItem mnuView;
    private ToolStripMenuItem tsmiRefresh;
    private ToolStripMenuItem mnuHelp;
    private ToolStripMenuItem tsmiAbout;
    private ToolStrip toolStrip1;
    private ToolStripButton btnOpenFolder;
    private ToolStripButton btnPrev;
    private ToolStripButton btnNext;
    private ToolStripSeparator toolSep1;
    private ToolStripButton btnFavorite;
    private ToolStripButton btnEditTags;
    private ToolStripButton btnRotate;
    private ToolStripButton btnDelete;
    private ToolStripButton btnLoadMore;
    private ToolStripSeparator toolSep2;
    private ToolStripButton btnSettings;
    private SplitContainer splitContainer1;
    private TreeView treeViewNav;
    private Panel panelFilter;
    private Label lblSearch;
    private TextBox txtSearch;
    private Label lblExt;
    private ComboBox cboExtension;
    private Label lblDate;
    private DateTimePicker dtpFrom;
    private Label lblSize;
    private NumericUpDown numMinSize;
    private Label lblTo;
    private NumericUpDown numMaxSize;
    private Label lblWidth;
    private NumericUpDown numMinWidth;
    private Label lblWidthTo;
    private NumericUpDown numMaxWidth;
    private Label lblHeight;
    private NumericUpDown numMinHeight;
    private Label lblHeightTo;
    private NumericUpDown numMaxHeight;
    private Label lblOrientation;
    private ComboBox cboOrientation;
    private Label lblSort;
    private ComboBox cboSortField;
    private ComboBox cboSortDirection;
    private Button btnApplyFilter;
    private Button btnClearFilter;
    private ListView listView1;
    private ImageList imageList1;
    private StatusStrip statusStrip1;
    private ToolStripStatusLabel tsLblCount;
    private ToolStripStatusLabel tsLblSelection;
    private ToolStripStatusLabel tsLblStatus;
    private ToolStripStatusLabel tsLblFolder;
}
