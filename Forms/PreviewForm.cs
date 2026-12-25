using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Services;
using LocalImageViewer.Utils;

namespace LocalImageViewer.Forms;

public partial class PreviewForm : Form, IMessageFilter
{
    private readonly List<ImageItem> _items;
    private int _index;

    private readonly FavoriteRepository _favoriteRepo = new();
    private readonly HistoryRepository _historyRepo = new();
    private readonly SettingsRepository _settingsRepo = new();
    private readonly ImageTransformService _transformService = new();
    private readonly bool _recordHistory;

    private Bitmap _baseBitmap;
    private Bitmap _displayBitmap;
    private int _rotation;
    private double _zoom = 1.0;
    private bool _fitMode = true;
    private bool _fullScreen;
    private bool _syncingScroll;
    private FormBorderStyle _prevBorderStyle;
    private FormWindowState _prevWindowState;
    private bool _panning;
    private Point _panStartScreen;
    private Point _panStartScroll;

    public PreviewForm(List<ImageItem> items, int startIndex)
    {
        InitializeComponent();

        _items = items ?? new List<ImageItem>();
        _index = Math.Clamp(startIndex, 0, Math.Max(0, _items.Count - 1));
        _recordHistory = _settingsRepo.Get("RecordHistory", "1") == "1";

        DoubleBuffered = true;
        Application.AddMessageFilter(this);
        Load += (_, _) => LoadCurrent(_index);
    }

    private void LoadCurrent(int index)
    {
        if (_items.Count == 0) return;

        if (index < 0) index = _items.Count - 1;
        if (index >= _items.Count) index = 0;
        _index = index;

        DisposeBitmaps();
        pictureBox1.Image = null;
        pictureBox1.Visible = false;
        _rotation = 0;
        _zoom = 1.0;
        _fitMode = true;

        ImageItem item = _items[_index];
        Text = $"{item.FileName} - 图片预览";

        try
        {
            _baseBitmap = ImageLoader.Load(item.FilePath);
            _displayBitmap = _baseBitmap;
            pictureBox1.Image = _displayBitmap;
            lblInfo.Text = $"{item.FileName}   {item.Width}×{item.Height}   {item.SizeDisplay}   {item.Extension}   {item.LastModified:yyyy-MM-dd HH:mm}   {item.FilePath}";

            try { item.IsFavorite = _favoriteRepo.IsFavorite(item.ImageId); } catch { }
            UpdateFavoriteUi();

            ApplyFit();

            if (_recordHistory && item.ImageId > 0)
            {
                int id = item.ImageId;
                Task.Run(() =>
                {
                    try { _historyRepo.Add(id); } catch { }
                });
            }
        }
        catch (Exception ex)
        {
            lblInfo.Text = $"无法打开：{item.FilePath}（{ex.Message}）";
            lblZoomStatus.Text = "--";
            UpdateFavoriteUi();
        }
    }

    private void DisposeBitmaps()
    {
        pictureBox1.Image = null;
        if (_displayBitmap != null && !ReferenceEquals(_displayBitmap, _baseBitmap))
            _displayBitmap.Dispose();
        _baseBitmap?.Dispose();
        _displayBitmap = null;
        _baseBitmap = null;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Application.RemoveMessageFilter(this);
        EndPan();
        DisposeBitmaps();
        base.OnFormClosed(e);
    }

    private void ApplyFit()
    {
        if (_displayBitmap == null) return;
        _fitMode = true;

        int vw = panelView.ClientSize.Width;
        int vh = panelView.ClientSize.Height;
        if (vw <= 0 || vh <= 0) return;

        double z = Math.Min((double)vw / _displayBitmap.Width, (double)vh / _displayBitmap.Height);
        _zoom = Math.Clamp(z, 0.02, 4.0);
        LayoutPicture();
    }

    private void LayoutPicture()
    {
        if (_displayBitmap == null) return;

        int pw = Math.Max(1, (int)Math.Round(_displayBitmap.Width * _zoom));
        int ph = Math.Max(1, (int)Math.Round(_displayBitmap.Height * _zoom));
        int vw = panelView.ClientSize.Width;
        int vh = panelView.ClientSize.Height;

        pictureBox1.Visible = true;
        _syncingScroll = true;
        try
        {
            pictureBox1.Size = new Size(pw, ph);
            if (pw <= vw && ph <= vh)
            {
                panelView.AutoScrollMinSize = Size.Empty;
                panelView.AutoScrollPosition = new Point(0, 0);
                pictureBox1.Location = new Point(Math.Max(0, (vw - pw) / 2), Math.Max(0, (vh - ph) / 2));
            }
            else
            {
                panelView.AutoScrollMinSize = new Size(pw, ph);
                panelView.AutoScrollPosition = new Point(0, 0);
                pictureBox1.Location = new Point(0, 0);
            }
            lblZoomStatus.Text = $"{_zoom * 100:0}%";
            pictureBox1.Cursor = pw > vw || ph > vh ? Cursors.Hand : Cursors.Default;
            if (pw <= vw && ph <= vh) EndPan();
        }
        finally
        {
            _syncingScroll = false;
        }
    }

    private void ZoomAt(double newZoom, Point clientPoint)
    {
        if (_displayBitmap == null) return;
        newZoom = Math.Clamp(newZoom, 0.05, 16.0);
        if (Math.Abs(newZoom - _zoom) < 0.0001) return;

        double oldZoom = _zoom;
        double imgX = (clientPoint.X - pictureBox1.Left) / oldZoom;
        double imgY = (clientPoint.Y - pictureBox1.Top) / oldZoom;

        _zoom = newZoom;
        _fitMode = false;

        int pw = Math.Max(1, (int)Math.Round(_displayBitmap.Width * newZoom));
        int ph = Math.Max(1, (int)Math.Round(_displayBitmap.Height * newZoom));
        int vw = panelView.ClientSize.Width;
        int vh = panelView.ClientSize.Height;

        _syncingScroll = true;
        try
        {
            pictureBox1.Size = new Size(pw, ph);
            if (pw <= vw && ph <= vh)
            {
                panelView.AutoScrollMinSize = Size.Empty;
                panelView.AutoScrollPosition = new Point(0, 0);
                pictureBox1.Location = new Point(Math.Max(0, (vw - pw) / 2), Math.Max(0, (vh - ph) / 2));
            }
            else
            {
                panelView.AutoScrollMinSize = new Size(pw, ph);

                double left = clientPoint.X - imgX * newZoom;
                double top = clientPoint.Y - imgY * newZoom;
                left = Math.Min(0, Math.Max(vw - pw, left));
                top = Math.Min(0, Math.Max(vh - ph, top));

                panelView.AutoScrollPosition = new Point((int)Math.Round(-left), (int)Math.Round(-top));
            }
            lblZoomStatus.Text = $"{_zoom * 100:0}%";
            pictureBox1.Cursor = pw > vw || ph > vh ? Cursors.Hand : Cursors.Default;
            if (pw <= vw && ph <= vh) EndPan();
        }
        finally
        {
            _syncingScroll = false;
        }
    }

    private void ShowActualSize()
    {
        if (_displayBitmap == null) return;
        _fitMode = false;
        _zoom = 1.0;

        int pw = _displayBitmap.Width;
        int ph = _displayBitmap.Height;
        int vw = panelView.ClientSize.Width;
        int vh = panelView.ClientSize.Height;

        _syncingScroll = true;
        try
        {
            pictureBox1.Visible = true;
            pictureBox1.Size = new Size(pw, ph);
            if (pw <= vw && ph <= vh)
            {
                panelView.AutoScrollMinSize = Size.Empty;
                pictureBox1.Location = new Point(Math.Max(0, (vw - pw) / 2), Math.Max(0, (vh - ph) / 2));
            }
            else
            {
                panelView.AutoScrollMinSize = new Size(pw, ph);
                panelView.AutoScrollPosition = new Point(Math.Max(0, (pw - vw) / 2), Math.Max(0, (ph - vh) / 2));
            }
            lblZoomStatus.Text = "100%";
            pictureBox1.Cursor = pw > vw || ph > vh ? Cursors.Hand : Cursors.Default;
            if (pw <= vw && ph <= vh) EndPan();
        }
        finally
        {
            _syncingScroll = false;
        }
    }

    private void ZoomBy(double factor)
    {
        if (_displayBitmap == null) return;
        var center = new Point(panelView.ClientSize.Width / 2, panelView.ClientSize.Height / 2);
        ZoomAt(_zoom * factor, center);
    }

    private void RotateClockwise()
    {
        if (_baseBitmap == null) return;

        bool fit = _fitMode;
        double centerU = 0.5, centerV = 0.5;
        if (!fit && _displayBitmap != null)
        {
            int vw = panelView.ClientSize.Width;
            int vh = panelView.ClientSize.Height;
            double dispW = _displayBitmap.Width * _zoom;
            double dispH = _displayBitmap.Height * _zoom;
            centerU = Math.Clamp((-panelView.AutoScrollPosition.X + vw / 2.0) / dispW, 0.0, 1.0);
            centerV = Math.Clamp((-panelView.AutoScrollPosition.Y + vh / 2.0) / dispH, 0.0, 1.0);
        }

        _rotation = (_rotation + 90) % 360;
        Bitmap rotated = _rotation == 0 ? _baseBitmap : _transformService.Rotate(_baseBitmap, _rotation);

        if (_displayBitmap != null && !ReferenceEquals(_displayBitmap, _baseBitmap))
            _displayBitmap.Dispose();

        _displayBitmap = rotated;
        pictureBox1.Image = _displayBitmap;

        if (fit)
        {
            ApplyFit();
        }
        else
        {
            LayoutPicture();

            int pw = pictureBox1.Width;
            int ph = pictureBox1.Height;
            int vw = panelView.ClientSize.Width;
            int vh = panelView.ClientSize.Height;
            if (pw > vw || ph > vh)
            {
                double u = 1.0 - centerV;
                double v = centerU;
                int scrollX = (int)Math.Round(u * pw - vw / 2.0);
                int scrollY = (int)Math.Round(v * ph - vh / 2.0);
                scrollX = Math.Max(0, Math.Min(Math.Max(0, pw - vw), scrollX));
                scrollY = Math.Max(0, Math.Min(Math.Max(0, ph - vh), scrollY));
                _syncingScroll = true;
                try
                {
                    panelView.AutoScrollPosition = new Point(scrollX, scrollY);
                }
                finally
                {
                    _syncingScroll = false;
                }
            }
        }

        lblZoomStatus.Text = $"{_zoom * 100:0}%  ↻{_rotation}°";
    }

    private void UpdateFavoriteUi()
    {
        if (_items.Count == 0) return;
        btnFavoriteP.Text = _items[_index].IsFavorite ? "★ 已收藏" : "☆ 收藏";
    }

    private void ToggleFavorite()
    {
        if (_items.Count == 0) return;
        ImageItem item = _items[_index];
        if (item.ImageId <= 0) return;

        try
        {
            bool favorite = !_favoriteRepo.IsFavorite(item.ImageId);
            _favoriteRepo.SetFavorite(item.ImageId, favorite);
            item.IsFavorite = favorite;
            UpdateFavoriteUi();
            lblZoomStatus.Text = favorite ? "已收藏" : "已取消收藏";
        }
        catch (Exception ex)
        {
            MessageBox.Show("收藏操作失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowImageInfo()
    {
        if (_items.Count == 0) return;
        ImageItem item = _items[_index];

        string info =
            $"文件名：{item.FileName}\r\n" +
            $"完整路径：{item.FilePath}\r\n" +
            $"格式：{item.Extension}\r\n" +
            $"尺寸：{item.Width} × {item.Height} 像素\r\n" +
            $"大小：{item.SizeDisplay}（{item.FileSize} 字节）\r\n" +
            $"修改时间：{item.LastModified:yyyy-MM-dd HH:mm:ss}\r\n" +
            $"预览序号：{_index + 1} / {_items.Count}\r\n" +
            $"预览旋转：{_rotation}°（仅预览，不修改原文件）\r\n" +
            $"收藏状态：{(item.IsFavorite ? "已收藏" : "未收藏")}";

        MessageBox.Show(info, "图片信息", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ToggleFullScreen()
    {
        if (!_fullScreen)
        {
            _prevBorderStyle = FormBorderStyle;
            _prevWindowState = WindowState;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            _fullScreen = true;
            btnFullScreenP.Text = "退出全屏";
        }
        else
        {
            FormBorderStyle = _prevBorderStyle;
            WindowState = _prevWindowState;
            _fullScreen = false;
            btnFullScreenP.Text = "全屏";
        }

        if (_fitMode) ApplyFit();
        else LayoutPicture();
    }

    private const int WM_MOUSEWHEEL = 0x020A;

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WM_MOUSEWHEEL || _displayBitmap == null || IsDisposed || !Visible) return false;
        if (Form.ActiveForm != this) return false;

        Point pt = panelView.PointToClient(Cursor.Position);
        if (!panelView.ClientRectangle.Contains(pt)) return false;

        int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
        if (delta != 0)
        {
            double factor = Math.Pow(1.15, delta / 120.0);
            ZoomAt(_zoom * factor, pt);
        }
        return true;
    }

    private bool CanPan =>
        _displayBitmap != null &&
        (pictureBox1.Width > panelView.ClientSize.Width || pictureBox1.Height > panelView.ClientSize.Height);

    private void EndPan()
    {
        if (_panning)
        {
            _panning = false;
            pictureBox1.Capture = false;
        }
        pictureBox1.Cursor = CanPan ? Cursors.Hand : Cursors.Default;
    }

    private void pictureBox1_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !CanPan) return;

        _panning = true;
        _panStartScreen = Cursor.Position;
        _panStartScroll = new Point(-panelView.AutoScrollPosition.X, -panelView.AutoScrollPosition.Y);
        pictureBox1.Capture = true;
        pictureBox1.Cursor = Cursors.SizeAll;
    }

    private void pictureBox1_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_panning) return;

        Point now = Cursor.Position;
        int offsetX = _panStartScroll.X - (now.X - _panStartScreen.X);
        int offsetY = _panStartScroll.Y - (now.Y - _panStartScreen.Y);
        panelView.AutoScrollPosition = new Point(Math.Max(0, offsetX), Math.Max(0, offsetY));
    }

    private void pictureBox1_MouseUp(object sender, MouseEventArgs e)
    {
        if (_panning && e.Button == MouseButtons.Left) EndPan();
    }

    private void pictureBox1_MouseCaptureChanged(object sender, EventArgs e)
    {
        if (_panning && !pictureBox1.Capture) EndPan();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.KeyCode)
        {
            case Keys.Left:
            case Keys.PageUp:
                LoadCurrent(_index - 1);
                e.Handled = true;
                break;
            case Keys.Right:
            case Keys.PageDown:
                LoadCurrent(_index + 1);
                e.Handled = true;
                break;
            case Keys.Home:
                LoadCurrent(0);
                e.Handled = true;
                break;
            case Keys.End:
                LoadCurrent(_items.Count - 1);
                e.Handled = true;
                break;
            case Keys.Add:
            case Keys.Oemplus:
                ZoomBy(1.25);
                e.Handled = true;
                break;
            case Keys.Subtract:
            case Keys.OemMinus:
                ZoomBy(1.0 / 1.25);
                e.Handled = true;
                break;
            case Keys.D0:
            case Keys.NumPad0:
                ApplyFit();
                e.Handled = true;
                break;
            case Keys.D1:
            case Keys.NumPad1:
                ShowActualSize();
                e.Handled = true;
                break;
            case Keys.R:
                RotateClockwise();
                e.Handled = true;
                break;
            case Keys.F11:
                ToggleFullScreen();
                e.Handled = true;
                break;
            case Keys.Escape:
                if (_fullScreen) { ToggleFullScreen(); e.Handled = true; }
                else Close();
                break;
        }
    }

    private void btnPrevP_Click(object sender, EventArgs e) => LoadCurrent(_index - 1);
    private void btnNextP_Click(object sender, EventArgs e) => LoadCurrent(_index + 1);
    private void btnFit_Click(object sender, EventArgs e) => ApplyFit();
    private void btnActual_Click(object sender, EventArgs e) => ShowActualSize();
    private void btnZoomIn_Click(object sender, EventArgs e) => ZoomBy(1.25);
    private void btnZoomOut_Click(object sender, EventArgs e) => ZoomBy(1.0 / 1.25);
    private void btnRotateP_Click(object sender, EventArgs e) => RotateClockwise();
    private void btnFavoriteP_Click(object sender, EventArgs e) => ToggleFavorite();
    private void btnInfoP_Click(object sender, EventArgs e) => ShowImageInfo();
    private void btnFullScreenP_Click(object sender, EventArgs e) => ToggleFullScreen();

    private void pictureBox1_DoubleClick(object sender, EventArgs e)
    {
        if (_fitMode) ShowActualSize();
        else ApplyFit();
    }

    private void panelView_Resize(object sender, EventArgs e)
    {
        if (_syncingScroll || _displayBitmap == null) return;
        if (_fitMode) ApplyFit();
        else LayoutPicture();
    }
}
