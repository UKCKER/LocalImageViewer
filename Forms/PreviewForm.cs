using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Services;
using LocalImageViewer.Utils;

namespace LocalImageViewer.Forms;

public partial class PreviewForm : Form, IMessageFilter
{
    private const double MinZoom = 0.05;
    private const double MaxZoom = 16.0;
    private const double FitMinZoom = 0.02;
    private const double FitMaxZoom = 4.0;

    private readonly List<ImageItem> _items;
    private int _index;
    private readonly int _totalCount;
    private readonly Func<Task<bool>> _loadMore;

    private readonly FavoriteRepository _favoriteRepo = new();
    private readonly HistoryRepository _historyRepo = new();
    private readonly SettingsRepository _settingsRepo = new();
    private readonly ImageTransformService _transformService = new();
    private readonly bool _recordHistory;

    private Bitmap _baseBitmap;
    private Bitmap _displayBitmap;
    private int _rotation;
    private double _zoom = 1.0;
    private double _offsetX;
    private double _offsetY;
    private int _viewWidth;
    private int _viewHeight;
    private bool _fitMode = true;
    private bool _fullScreen;
    private bool _navigating;
    private FormBorderStyle _prevBorderStyle;
    private FormWindowState _prevWindowState;
    private bool _panning;
    private Point _panStartScreen;
    private double _panStartOffsetX;
    private double _panStartOffsetY;

    public PreviewForm(List<ImageItem> items, int startIndex, int totalCount = 0, Func<Task<bool>> loadMore = null)
    {
        InitializeComponent();

        _items = items ?? new List<ImageItem>();
        _totalCount = Math.Max(totalCount, _items.Count);
        _loadMore = loadMore;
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

        EndPan();
        DisposeBitmaps();
        _rotation = 0;
        _zoom = 1.0;
        _offsetX = 0;
        _offsetY = 0;
        _fitMode = true;

        ImageItem item = _items[_index];
        Text = $"{item.FileName} - 图片预览";

        try
        {
            _baseBitmap = ImageLoader.Load(item.FilePath);
            _displayBitmap = _baseBitmap;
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
            pictureBox1.Invalidate();
        }
    }

    private void DisposeBitmaps()
    {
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

    private double GetFitZoom()
    {
        int vw = panelView.ClientSize.Width;
        int vh = panelView.ClientSize.Height;
        if (_displayBitmap == null || vw <= 0 || vh <= 0) return _zoom;
        double z = Math.Min((double)vw / _displayBitmap.Width, (double)vh / _displayBitmap.Height);
        return Math.Clamp(z, FitMinZoom, FitMaxZoom);
    }

    private void CenterImage()
    {
        if (_displayBitmap == null) return;
        _offsetX = (panelView.ClientSize.Width - _displayBitmap.Width * _zoom) / 2.0;
        _offsetY = (panelView.ClientSize.Height - _displayBitmap.Height * _zoom) / 2.0;
    }

    private void ClampOffsets()
    {
        if (_displayBitmap == null) return;
        int vw = panelView.ClientSize.Width;
        int vh = panelView.ClientSize.Height;
        double sw = _displayBitmap.Width * _zoom;
        double sh = _displayBitmap.Height * _zoom;

        if (sw <= vw)
            _offsetX = (vw - sw) / 2.0;
        else
            _offsetX = Math.Min(0.0, Math.Max(vw - sw, _offsetX));

        if (sh <= vh)
            _offsetY = (vh - sh) / 2.0;
        else
            _offsetY = Math.Min(0.0, Math.Max(vh - sh, _offsetY));

        _offsetX = Math.Round(_offsetX);
        _offsetY = Math.Round(_offsetY);
    }

    private void ApplyView()
    {
        if (_displayBitmap == null) return;
        _viewWidth = panelView.ClientSize.Width;
        _viewHeight = panelView.ClientSize.Height;

        ClampOffsets();
        UpdateZoomStatus();

        if (!CanPan)
            EndPan();
        else
            pictureBox1.Cursor = _panning ? Cursors.SizeAll : Cursors.Hand;

        pictureBox1.Invalidate();
    }

    private void UpdateZoomStatus()
    {
        string text = $"{_zoom * 100:0}%";
        if (_rotation != 0) text += $"  ↻{_rotation}°";
        lblZoomStatus.Text = text;
    }

    private void ApplyFit()
    {
        if (_displayBitmap == null) return;
        _fitMode = true;

        int vw = panelView.ClientSize.Width;
        int vh = panelView.ClientSize.Height;
        if (vw <= 0 || vh <= 0) return;

        _zoom = GetFitZoom();
        CenterImage();
        ApplyView();
    }

    private void ZoomAt(double requestedZoom, Point clientPoint)
    {
        if (_displayBitmap == null) return;
        double oldZoom = _zoom;
        double newZoom = Math.Clamp(requestedZoom, MinZoom, MaxZoom);

        if (Math.Abs(newZoom - oldZoom) < 0.0001)
        {
            if (requestedZoom >= MaxZoom)
                lblZoomStatus.Text = $"已达最大缩放 {MaxZoom * 100:0}%";
            else if (requestedZoom <= MinZoom)
                lblZoomStatus.Text = $"已达最小缩放 {MinZoom * 100:0}%";
            return;
        }

        double imgX = (clientPoint.X - _offsetX) / oldZoom;
        double imgY = (clientPoint.Y - _offsetY) / oldZoom;

        _zoom = newZoom;
        _fitMode = false;
        _offsetX = clientPoint.X - imgX * newZoom;
        _offsetY = clientPoint.Y - imgY * newZoom;

        ApplyView();
    }

    private void ShowActualSize()
    {
        if (_displayBitmap == null) return;
        _fitMode = false;
        _zoom = 1.0;
        CenterImage();
        ApplyView();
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
        double u = 0.5, v = 0.5;
        if (!fit && _displayBitmap != null)
        {
            int vw = panelView.ClientSize.Width;
            int vh = panelView.ClientSize.Height;
            double dispW = _displayBitmap.Width * _zoom;
            double dispH = _displayBitmap.Height * _zoom;
            u = Math.Clamp((vw / 2.0 - _offsetX) / dispW, 0.0, 1.0);
            v = Math.Clamp((vh / 2.0 - _offsetY) / dispH, 0.0, 1.0);
        }

        _rotation = (_rotation + 90) % 360;
        Bitmap rotated = _rotation == 0 ? _baseBitmap : _transformService.Rotate(_baseBitmap, _rotation);

        if (_displayBitmap != null && !ReferenceEquals(_displayBitmap, _baseBitmap))
            _displayBitmap.Dispose();

        _displayBitmap = rotated;

        if (fit)
        {
            ApplyFit();
        }
        else
        {
            int vw = panelView.ClientSize.Width;
            int vh = panelView.ClientSize.Height;
            double nu = 1.0 - v;
            double nv = u;
            _offsetX = vw / 2.0 - nu * _displayBitmap.Width * _zoom;
            _offsetY = vh / 2.0 - nv * _displayBitmap.Height * _zoom;
            ApplyView();
        }
    }

    private void pictureBox1_Paint(object sender, PaintEventArgs e)
    {
        Bitmap bmp = _displayBitmap;
        if (bmp == null) return;

        Rectangle clip = pictureBox1.ClientRectangle;
        clip.Intersect(e.ClipRectangle);
        if (clip.Width <= 0 || clip.Height <= 0) return;

        double sw = bmp.Width * _zoom;
        double sh = bmp.Height * _zoom;
        double left = Math.Max(clip.Left, _offsetX);
        double top = Math.Max(clip.Top, _offsetY);
        double right = Math.Min(clip.Right, _offsetX + sw);
        double bottom = Math.Min(clip.Bottom, _offsetY + sh);
        if (right <= left || bottom <= top) return;

        int dx = (int)Math.Round(left);
        int dy = (int)Math.Round(top);
        int dw = (int)Math.Round(right) - dx;
        int dh = (int)Math.Round(bottom) - dy;
        if (dw <= 0 || dh <= 0) return;

        float srcX = (float)((dx - _offsetX) / _zoom);
        float srcY = (float)((dy - _offsetY) / _zoom);
        float srcW = (float)(dw / _zoom);
        float srcH = (float)(dh / _zoom);

        const float eps = 0.01f;
        if (srcX < 0) srcX = 0;
        if (srcY < 0) srcY = 0;
        if (srcX >= bmp.Width - eps || srcY >= bmp.Height - eps) return;
        if (srcX + srcW > bmp.Width) srcW = bmp.Width - srcX;
        if (srcY + srcH > bmp.Height) srcH = bmp.Height - srcY;
        if (srcW <= 0 || srcH <= 0) return;

        Graphics g = e.Graphics;
        g.SetClip(clip);
        if (_zoom < 1.0)
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        else if (_zoom >= 4.0)
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
        else
            g.InterpolationMode = InterpolationMode.Bilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        using var attrs = new ImageAttributes();
        attrs.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(bmp, new Rectangle(dx, dy, dw, dh), srcX, srcY, srcW, srcH, GraphicsUnit.Pixel, attrs);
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
            $"预览序号：{_index + 1} / {_items.Count}" +
            (_items.Count < _totalCount ? $"（共 {_totalCount} 张，已加载 {_items.Count} 张）" : "") + "\r\n" +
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

        HandleViewportResize();
    }

    private void ShowBoundaryHint()
    {
        lblZoomStatus.Text = $"已加载 {_items.Count}/{_totalCount} 张，返回列表加载更多";
    }

    private async Task NavigateAsync(int delta)
    {
        if (_navigating || _items.Count == 0) return;
        int next = _index + delta;

        if (next >= _items.Count && _items.Count < _totalCount && _loadMore != null)
        {
            _navigating = true;
            lblZoomStatus.Text = "正在加载更多...";
            try
            {
                await _loadMore();
            }
            catch
            {
            }
            finally
            {
                _navigating = false;
            }
            if (IsDisposed || Disposing) return;
            if (_items.Count > _index + 1) next = _index + 1;
            else { ShowBoundaryHint(); return; }
        }
        else if (next >= _items.Count)
        {
            if (_items.Count < _totalCount) { ShowBoundaryHint(); return; }
            next = 0;
        }
        else if (next < 0)
        {
            if (_items.Count < _totalCount) { ShowBoundaryHint(); return; }
            next = _items.Count - 1;
        }

        LoadCurrent(next);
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

    private bool CanPan
    {
        get
        {
            if (_displayBitmap == null) return false;
            int vw = panelView.ClientSize.Width;
            int vh = panelView.ClientSize.Height;
            return _displayBitmap.Width * _zoom > vw + 0.5 || _displayBitmap.Height * _zoom > vh + 0.5;
        }
    }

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
        _panStartOffsetX = _offsetX;
        _panStartOffsetY = _offsetY;
        pictureBox1.Capture = true;
        pictureBox1.Cursor = Cursors.SizeAll;
    }

    private void pictureBox1_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_panning || _displayBitmap == null) return;

        Point now = Cursor.Position;
        _offsetX = _panStartOffsetX + (now.X - _panStartScreen.X);
        _offsetY = _panStartOffsetY + (now.Y - _panStartScreen.Y);
        ClampOffsets();
        pictureBox1.Invalidate();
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
                _ = NavigateAsync(-1);
                e.Handled = true;
                break;
            case Keys.Right:
            case Keys.PageDown:
                _ = NavigateAsync(1);
                e.Handled = true;
                break;
            case Keys.Home:
                LoadCurrent(0);
                e.Handled = true;
                break;
            case Keys.End:
                if (_items.Count > 0)
                {
                    LoadCurrent(_items.Count - 1);
                    if (_items.Count < _totalCount) ShowBoundaryHint();
                }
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

    private void btnPrevP_Click(object sender, EventArgs e) => _ = NavigateAsync(-1);
    private void btnNextP_Click(object sender, EventArgs e) => _ = NavigateAsync(1);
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

    private void HandleViewportResize()
    {
        if (_displayBitmap == null) return;
        int vw = panelView.ClientSize.Width;
        int vh = panelView.ClientSize.Height;
        if (vw <= 0 || vh <= 0) return;

        if (_fitMode)
        {
            _zoom = GetFitZoom();
            CenterImage();
        }
        else if (_viewWidth > 0 && _viewHeight > 0 && (vw != _viewWidth || vh != _viewHeight))
        {
            double cx = (_viewWidth / 2.0 - _offsetX) / _zoom;
            double cy = (_viewHeight / 2.0 - _offsetY) / _zoom;
            _offsetX = vw / 2.0 - cx * _zoom;
            _offsetY = vh / 2.0 - cy * _zoom;
        }

        ApplyView();
    }

    private void panelView_Resize(object sender, EventArgs e)
    {
        HandleViewportResize();
    }
}
