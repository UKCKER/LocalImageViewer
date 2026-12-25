namespace LocalImageViewer.Forms;

partial class PreviewForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null)) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        toolStrip1 = new ToolStrip();
        btnPrevP = new ToolStripButton();
        btnNextP = new ToolStripButton();
        sep1 = new ToolStripSeparator();
        btnFit = new ToolStripButton();
        btnActual = new ToolStripButton();
        btnZoomIn = new ToolStripButton();
        btnZoomOut = new ToolStripButton();
        lblZoomLabel = new ToolStripLabel();
        sep2 = new ToolStripSeparator();
        btnRotateP = new ToolStripButton();
        btnFavoriteP = new ToolStripButton();
        btnInfoP = new ToolStripButton();
        btnFullScreenP = new ToolStripButton();
        panelView = new Panel();
        pictureBox1 = new PictureBox();
        statusStrip1 = new StatusStrip();
        lblInfo = new ToolStripStatusLabel();
        lblZoomStatus = new ToolStripStatusLabel();
        toolStrip1.SuspendLayout();
        panelView.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)pictureBox1).BeginInit();
        statusStrip1.SuspendLayout();
        SuspendLayout();
        // 
        // toolStrip1
        // 
        toolStrip1.AutoSize = true;
        toolStrip1.GripStyle = ToolStripGripStyle.Hidden;
        toolStrip1.Items.AddRange(new ToolStripItem[]
        {
            btnPrevP, btnNextP, sep1, btnFit, btnActual, btnZoomIn, btnZoomOut, lblZoomLabel, sep2,
            btnRotateP, btnFavoriteP, btnInfoP, btnFullScreenP
        });
        toolStrip1.Location = new Point(0, 0);
        toolStrip1.Name = "toolStrip1";
        toolStrip1.Size = new Size(1024, 27);
        toolStrip1.TabIndex = 0;
        // 
        // btnPrevP
        // 
        btnPrevP.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnPrevP.Name = "btnPrevP";
        btnPrevP.Text = "◀ 上一张";
        btnPrevP.Click += btnPrevP_Click;
        // 
        // btnNextP
        // 
        btnNextP.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnNextP.Name = "btnNextP";
        btnNextP.Text = "下一张 ▶";
        btnNextP.Click += btnNextP_Click;
        // 
        // sep1
        // 
        sep1.Name = "sep1";
        // 
        // btnFit
        // 
        btnFit.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnFit.Name = "btnFit";
        btnFit.Text = "适应窗口";
        btnFit.Click += btnFit_Click;
        // 
        // btnActual
        // 
        btnActual.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnActual.Name = "btnActual";
        btnActual.Text = "实际尺寸";
        btnActual.Click += btnActual_Click;
        // 
        // btnZoomIn
        // 
        btnZoomIn.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnZoomIn.Name = "btnZoomIn";
        btnZoomIn.Text = "放大 +";
        btnZoomIn.Click += btnZoomIn_Click;
        // 
        // btnZoomOut
        // 
        btnZoomOut.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnZoomOut.Name = "btnZoomOut";
        btnZoomOut.Text = "缩小 -";
        btnZoomOut.Click += btnZoomOut_Click;
        // 
        // lblZoomLabel
        // 
        lblZoomLabel.Name = "lblZoomLabel";
        lblZoomLabel.Text = "缩放";
        // 
        // sep2
        // 
        sep2.Name = "sep2";
        // 
        // btnRotateP
        // 
        btnRotateP.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnRotateP.Name = "btnRotateP";
        btnRotateP.Text = "↻ 顺时针旋转";
        btnRotateP.Click += btnRotateP_Click;
        // 
        // btnFavoriteP
        // 
        btnFavoriteP.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnFavoriteP.Name = "btnFavoriteP";
        btnFavoriteP.Text = "☆ 收藏";
        btnFavoriteP.Click += btnFavoriteP_Click;
        // 
        // btnInfoP
        // 
        btnInfoP.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnInfoP.Name = "btnInfoP";
        btnInfoP.Text = "信息";
        btnInfoP.Click += btnInfoP_Click;
        // 
        // btnFullScreenP
        // 
        btnFullScreenP.DisplayStyle = ToolStripItemDisplayStyle.Text;
        btnFullScreenP.Name = "btnFullScreenP";
        btnFullScreenP.Text = "全屏";
        btnFullScreenP.Click += btnFullScreenP_Click;
        // 
        // panelView
        // 
        panelView.BackColor = Color.Black;
        panelView.Controls.Add(pictureBox1);
        panelView.Dock = DockStyle.Fill;
        panelView.Location = new Point(0, 32);
        panelView.Name = "panelView";
        panelView.Size = new Size(1024, 666);
        panelView.TabIndex = 1;
        panelView.Resize += panelView_Resize;
        // 
        // pictureBox1
        // 
        pictureBox1.BackColor = Color.Black;
        pictureBox1.Dock = DockStyle.Fill;
        pictureBox1.Location = new Point(0, 0);
        pictureBox1.Name = "pictureBox1";
        pictureBox1.Size = new Size(1024, 666);
        pictureBox1.SizeMode = PictureBoxSizeMode.Normal;
        pictureBox1.TabIndex = 0;
        pictureBox1.TabStop = false;
        pictureBox1.DoubleClick += pictureBox1_DoubleClick;
        pictureBox1.MouseCaptureChanged += pictureBox1_MouseCaptureChanged;
        pictureBox1.MouseDown += pictureBox1_MouseDown;
        pictureBox1.MouseMove += pictureBox1_MouseMove;
        pictureBox1.MouseUp += pictureBox1_MouseUp;
        pictureBox1.Paint += pictureBox1_Paint;
        // 
        // statusStrip1
        // 
        statusStrip1.BackColor = SystemColors.Control;
        statusStrip1.Items.AddRange(new ToolStripItem[] { lblInfo, lblZoomStatus });
        statusStrip1.Location = new Point(0, 698);
        statusStrip1.Name = "statusStrip1";
        statusStrip1.Size = new Size(1024, 22);
        statusStrip1.TabIndex = 2;
        // 
        // lblInfo
        // 
        lblInfo.Name = "lblInfo";
        lblInfo.Size = new Size(0, 17);
        lblInfo.Spring = true;
        lblInfo.TextAlign = ContentAlignment.MiddleLeft;
        // 
        // lblZoomStatus
        // 
        lblZoomStatus.Name = "lblZoomStatus";
        lblZoomStatus.Text = "100%";
        // 
        // PreviewForm
        // 
        AutoScaleDimensions = new SizeF(7F, 17F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        ClientSize = new Size(1024, 720);
        Controls.Add(panelView);
        Controls.Add(toolStrip1);
        Controls.Add(statusStrip1);
        KeyPreview = true;
        MinimumSize = new Size(720, 480);
        Name = "PreviewForm";
        StartPosition = FormStartPosition.CenterParent;
        Text = "图片预览";
        toolStrip1.ResumeLayout(false);
        toolStrip1.PerformLayout();
        panelView.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)pictureBox1).EndInit();
        statusStrip1.ResumeLayout(false);
        statusStrip1.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }

    private ToolStrip toolStrip1;
    private ToolStripButton btnPrevP;
    private ToolStripButton btnNextP;
    private ToolStripSeparator sep1;
    private ToolStripButton btnFit;
    private ToolStripButton btnActual;
    private ToolStripButton btnZoomIn;
    private ToolStripButton btnZoomOut;
    private ToolStripLabel lblZoomLabel;
    private ToolStripSeparator sep2;
    private ToolStripButton btnRotateP;
    private ToolStripButton btnFavoriteP;
    private ToolStripButton btnInfoP;
    private ToolStripButton btnFullScreenP;
    private Panel panelView;
    private PictureBox pictureBox1;
    private StatusStrip statusStrip1;
    private ToolStripStatusLabel lblInfo;
    private ToolStripStatusLabel lblZoomStatus;
}
