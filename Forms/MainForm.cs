using System.Drawing.Drawing2D;
using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Services;
using LocalImageViewer.Utils;

namespace LocalImageViewer.Forms;

public partial class MainForm : Form
{
    private enum ViewMode { Folder, Favorites, Tag }

    private readonly ImageRepository _imageRepo = new();
    private readonly TagRepository _tagRepo = new();
    private readonly FavoriteRepository _favoriteRepo = new();
    private readonly HistoryRepository _historyRepo = new();
    private readonly SettingsRepository _settingsRepo = new();
    private readonly RecentFolderRepository _recentRepo = new();
    private readonly ImageScanService _scanService;
    private readonly ThumbnailService _thumbService = new();
    private readonly ImageTransformService _transformService = new();

    private readonly Dictionary<int, int> _rotations = new();
    private ViewMode _mode = ViewMode.Folder;
    private string _currentFolder;
    private int _currentTagId;
    private List<ImageItem> _items = new();
    private CancellationTokenSource _thumbCts;
    private CancellationTokenSource _scanCts;
    private int _scanVersion;
    private readonly SemaphoreSlim _loadMoreLock = new(1, 1);
    private int _thumbSize = 120;
    private bool _suppressTreeEvents;
    private bool _navBusy;
    private bool _exporting;

    private int _totalCount;
    private int _viewVersion;
    private int _thumbNextIndex;
    private int _pumpRunningVersion;
    private bool _loadingMore;
    private string _queryKeyword;
    private string _queryExtension;
    private long _queryMinBytes;
    private long _queryMaxBytes;
    private DateTime? _queryFrom;

    private const int PageSize = 300;
    private const string FavoritesNodeKey = "favorites-root";

    public MainForm()
    {
        InitializeComponent();
        _scanService = new ImageScanService(_imageRepo);

        cboExtension.Items.Clear();
        cboExtension.Items.Add("全部格式");
        foreach (string ext in ImageLoader.SupportedExtensions) cboExtension.Items.Add(ext);
        cboExtension.SelectedIndex = 0;
        dtpFrom.Checked = false;

        listView1.SelectedIndexChanged += (_, _) => UpdateFavoriteUi();
    }

    private async void MainForm_Load(object sender, EventArgs e)
    {
        LoadSettings();
        RefreshNavTree();

        if (_settingsRepo.Get("ReopenLastFolder", "0") == "1")
        {
            var recent = _recentRepo.GetRecent(1);
            if (recent.Count > 0 && Directory.Exists(recent[0].FolderPath))
                await OpenFolderAsync(recent[0].FolderPath);
        }
    }

    private void LoadSettings()
    {
        int size;
        if (!int.TryParse(_settingsRepo.Get("ThumbnailSize", "120"), out size)) size = 120;
        _thumbSize = Math.Clamp(size, 64, 256);
        imageList1.ImageSize = new Size(_thumbSize, _thumbSize);
    }

    private void RefreshNavTree()
    {
        _suppressTreeEvents = true;
        treeViewNav.BeginUpdate();
        try
        {
            treeViewNav.Nodes.Clear();

            var recentNode = new TreeNode("最近文件夹");
            foreach (var rf in _recentRepo.GetRecent(10))
            {
                var dir = Path.GetFileName(rf.FolderPath.TrimEnd(Path.DirectorySeparatorChar));
                if (string.IsNullOrEmpty(dir)) dir = rf.FolderPath;
                recentNode.Nodes.Add(new TreeNode(dir) { Tag = rf, ToolTipText = rf.FolderPath });
            }

            List<ImageItem> favorites = _imageRepo.GetFavorites();
            var favNode = new TreeNode($"收藏夹 ({favorites.Count})") { Tag = FavoritesNodeKey };
            foreach (var fav in favorites)
                favNode.Nodes.Add(new TreeNode(fav.FileName) { Tag = fav, ToolTipText = fav.FilePath });

            var tagRoot = new TreeNode("标签");
            foreach (var tag in _tagRepo.GetAll())
                tagRoot.Nodes.Add(new TreeNode(tag.TagName) { Tag = tag });

            var histRoot = new TreeNode("浏览历史");
            foreach (var h in _historyRepo.GetRecent(20))
                histRoot.Nodes.Add(new TreeNode($"{h.FileName}  {h.ViewedAt:MM-dd HH:mm}") { Tag = h, ToolTipText = h.FilePath });

            treeViewNav.Nodes.AddRange(new[] { recentNode, favNode, tagRoot, histRoot });
            recentNode.Expand();
            favNode.Expand();
            tagRoot.Expand();
        }
        finally
        {
            treeViewNav.EndUpdate();
            _suppressTreeEvents = false;
        }
    }

    private void treeViewNav_AfterSelect(object sender, TreeViewEventArgs e)
    {
        if (_suppressTreeEvents || e.Node == null) return;

        if (e.Node.Tag is RecentFolderItem rf)
        {
            if (Directory.Exists(rf.FolderPath)) _ = OpenFolderAsync(rf.FolderPath);
            else
            {
                MessageBox.Show("该文件夹已不存在：" + rf.FolderPath, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshNavTree();
            }
        }
        else if (e.Node.Tag is Tag tag)
        {
            _ = LoadTagAsync(tag);
        }
        else if (e.Node.Tag is BrowseHistoryItem h)
        {
            OpenSinglePreview(h);
        }
        else if (e.Node.Tag is string key && key == FavoritesNodeKey)
        {
            _ = LoadFavoritesAsync();
        }
        else if (e.Node.Tag is ImageItem favItem)
        {
            _ = OpenFavoriteItemAsync(favItem);
        }
    }

    private void CancelPendingScan()
    {
        _scanVersion++;
        CancellationTokenSource cts = _scanCts;
        _scanCts = null;
        if (cts == null) return;
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private bool IsScanCurrent(int scanVersion, CancellationToken ct)
    {
        return scanVersion == _scanVersion && !ct.IsCancellationRequested;
    }

    private async Task OpenFolderAsync(string folder)
    {
        folder = ImageScanService.NormalizeFolder(folder);
        if (!Directory.Exists(folder))
        {
            MessageBox.Show("文件夹不存在：" + folder, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        CancelPendingScan();
        int scanVersion = _scanVersion;
        var scanCts = new CancellationTokenSource();
        _scanCts = scanCts;
        CancellationToken ct = scanCts.Token;

        tsLblStatus.Text = "正在扫描文件夹...";
        try
        {
            List<ImageItem> scanned = await Task.Run(() => _scanService.Scan(folder, (done, total) =>
            {
                if (done % 10 != 0 && done != total) return;
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!IsScanCurrent(scanVersion, ct)) return;
                        tsLblStatus.Text = $"正在扫描 {done}/{total}...";
                    }));
                }
                catch (InvalidOperationException) { }
            }, ct), ct);

            if (!IsScanCurrent(scanVersion, ct)) return;

            _mode = ViewMode.Folder;
            _currentFolder = folder;
            _currentTagId = 0;
            _rotations.Clear();

            _recentRepo.Touch(folder);
            RefreshNavTree();

            tsLblFolder.Text = folder;
            tsLblStatus.Text = $"扫描完成，共 {scanned.Count} 张可用图片";
            await ApplyFilterAsync();

            if (!IsScanCurrent(scanVersion, ct) || _mode != ViewMode.Folder) return;

            if (_items.Count > 0 && _settingsRepo.Get("OpenFolderMode", "0") == "1")
                OpenPreview(0);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!IsScanCurrent(scanVersion, ct)) return;
            if (IsDisposed) return;
            MessageBox.Show("扫描文件夹失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            tsLblStatus.Text = "扫描失败";
        }
    }

    private async Task ApplyFilterAsync()
    {
        if (_mode != ViewMode.Folder || string.IsNullOrEmpty(_currentFolder)) return;

        string keyword = txtSearch.Text.Trim();
        string ext = cboExtension.SelectedIndex > 0 ? Convert.ToString(cboExtension.SelectedItem) : null;
        long minBytes = (long)numMinSize.Value * 1024L;
        long maxBytes = (long)numMaxSize.Value * 1024L;
        DateTime? from = dtpFrom.Checked ? dtpFrom.Value.Date : (DateTime?)null;

        _queryKeyword = keyword;
        _queryExtension = ext;
        _queryMinBytes = minBytes;
        _queryMaxBytes = maxBytes;
        _queryFrom = from;

        string folder = _currentFolder;
        int version = BeginNewView();

        try
        {
            List<ImageItem> items = null;
            int total = 0;
            await Task.Run(() =>
            {
                items = _imageRepo.QueryPage(folder, keyword, ext, minBytes, maxBytes, from, null, 0, PageSize);
                total = _imageRepo.CountQuery(folder, keyword, ext, minBytes, maxBytes, from, null);
            });
            if (version != _viewVersion) return;

            await ShowFirstPageAsync(items, total, version);
            if (version != _viewVersion) return;

            if (string.IsNullOrEmpty(keyword) && ext == null && minBytes == 0 && maxBytes == 0 && !from.HasValue)
                tsLblStatus.Text = $"共 {_totalCount} 张可用图片";
            else
                tsLblStatus.Text = $"筛选结果 {_totalCount} 张";
        }
        catch (Exception ex)
        {
            if (version == _viewVersion)
                MessageBox.Show("筛选查询失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task LoadFavoritesAsync()
    {
        CancelPendingScan();
        _mode = ViewMode.Favorites;
        _currentFolder = null;
        _currentTagId = 0;
        tsLblFolder.Text = "收藏夹";
        int version = BeginNewView();

        try
        {
            List<ImageItem> items = null;
            int total = 0;
            await Task.Run(() =>
            {
                items = _imageRepo.GetFavoritesPage(0, PageSize);
                total = _imageRepo.CountFavorites();
            });
            if (version != _viewVersion) return;

            await ShowFirstPageAsync(items, total, version);
            if (version != _viewVersion) return;

            tsLblStatus.Text = $"收藏夹共 {_totalCount} 张";
        }
        catch (Exception ex)
        {
            if (version == _viewVersion)
                MessageBox.Show("加载收藏夹失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task OpenFavoriteItemAsync(ImageItem target)
    {
        List<ImageItem> favorites;
        try
        {
            favorites = await Task.Run(() => _imageRepo.GetFavorites());
        }
        catch (Exception ex)
        {
            MessageBox.Show("加载收藏夹失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        int index = favorites.FindIndex(x => x.ImageId == target.ImageId);
        if (index < 0)
        {
            RefreshNavTree();
            return;
        }

        using var frm = new PreviewForm(favorites, index);
        frm.ShowDialog(this);
        RefreshNavTree();
        if (_mode == ViewMode.Favorites) _ = LoadFavoritesAsync();
    }

    private async Task LoadTagAsync(Tag tag)
    {
        CancelPendingScan();
        _mode = ViewMode.Tag;
        _currentFolder = null;
        _currentTagId = tag.TagId;
        _rotations.Clear();
        tsLblFolder.Text = "标签：" + tag.TagName;
        int version = BeginNewView();
        int tagId = tag.TagId;

        try
        {
            List<ImageItem> items = null;
            int total = 0;
            await Task.Run(() =>
            {
                items = _imageRepo.GetByTagPage(tagId, 0, PageSize);
                total = _imageRepo.CountByTag(tagId);
            });
            if (version != _viewVersion) return;

            await ShowFirstPageAsync(items, total, version);
            if (version != _viewVersion) return;

            tsLblStatus.Text = $"标签「{tag.TagName}」共 {_totalCount} 张";
        }
        catch (Exception ex)
        {
            if (version == _viewVersion)
                MessageBox.Show("加载标签图片失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ReloadCurrentViewAsync()
    {
        switch (_mode)
        {
            case ViewMode.Folder:
                if (!string.IsNullOrEmpty(_currentFolder)) await OpenFolderAsync(_currentFolder);
                break;
            case ViewMode.Favorites:
                await LoadFavoritesAsync();
                break;
            case ViewMode.Tag:
                var tag = _tagRepo.GetAll().FirstOrDefault(t => t.TagId == _currentTagId);
                if (tag != null) await LoadTagAsync(tag);
                break;
        }
    }

    private int BeginNewView()
    {
        _thumbCts?.Cancel();
        _thumbCts?.Dispose();
        _thumbCts = new CancellationTokenSource();
        _thumbNextIndex = 0;
        _loadingMore = false;
        return ++_viewVersion;
    }

    private async Task ShowFirstPageAsync(List<ImageItem> items, int totalCount, int version)
    {
        items ??= new List<ImageItem>();

        if (_mode == ViewMode.Favorites)
        {
            foreach (var it in items) it.IsFavorite = true;
        }
        else
        {
            HashSet<int> favIds;
            try
            {
                favIds = await Task.Run(() => _favoriteRepo.GetFavoriteIds(), _thumbCts.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (version != _viewVersion) return;
            foreach (var it in items) it.IsFavorite = favIds.Contains(it.ImageId);
        }

        _items = items;
        _totalCount = Math.Max(totalCount, items.Count);

        listView1.BeginUpdate();
        try
        {
            listView1.Items.Clear();
            DisposeImageListImages();
            imageList1.ImageSize = new Size(_thumbSize, _thumbSize);
            imageList1.Images.Add(CreatePlaceholder(_thumbSize));

            foreach (var it in items)
                listView1.Items.Add(new ListViewItem(it.FileName) { ImageIndex = 0, Tag = it });
        }
        finally
        {
            listView1.EndUpdate();
        }

        UpdateFavoriteUi();
        UpdatePagingUi();

        if (items.Count == 0)
        {
            tsLblStatus.Text = "没有符合条件的图片";
            return;
        }

        await RunThumbnailPumpAsync(version, _thumbCts.Token);
    }

    private void AppendListItems(List<ImageItem> more)
    {
        listView1.BeginUpdate();
        try
        {
            foreach (var it in more)
                listView1.Items.Add(new ListViewItem(it.FileName) { ImageIndex = 0, Tag = it });
        }
        finally
        {
            listView1.EndUpdate();
        }
    }

    private void UpdatePagingUi()
    {
        bool hasMore = _totalCount > _items.Count;
        btnLoadMore.Enabled = hasMore && !_loadingMore;
        tsLblCount.Text = hasMore ? $"已加载 {_items.Count}/{_totalCount} 张" : $"共 {_totalCount} 张";
    }

    private async Task RunThumbnailPumpAsync(int version, CancellationToken ct)
    {
        if (_pumpRunningVersion == version) return;
        _pumpRunningVersion = version;
        try
        {
            int finished = 0;
            while (version == _viewVersion && !ct.IsCancellationRequested)
            {
                int i = _thumbNextIndex;
                if (i >= _items.Count) break;
                _thumbNextIndex = i + 1;
                ImageItem item = _items[i];

                Bitmap thumb = null;
                try
                {
                    thumb = await _thumbService.GetThumbnailAsync(item, _thumbSize, ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                }

                if (version != _viewVersion || ct.IsCancellationRequested)
                {
                    thumb?.Dispose();
                    break;
                }

                if (thumb != null)
                {
                    Bitmap cell = ImageLoader.FitToCanvas(thumb, _thumbSize);
                    thumb.Dispose();
                    int idx = imageList1.Images.Count;
                    imageList1.Images.Add(cell);
                    if (i < listView1.Items.Count) listView1.Items[i].ImageIndex = idx;
                }

                finished++;
                if (finished % 5 == 0 || _thumbNextIndex >= _items.Count)
                    tsLblStatus.Text = $"正在加载缩略图 {_thumbNextIndex}/{_items.Count}...";
            }

            if (version == _viewVersion && ct.IsCancellationRequested == false)
                tsLblStatus.Text = $"已加载缩略图 {_thumbNextIndex}/{_items.Count}";
        }
        finally
        {
            if (_pumpRunningVersion == version) _pumpRunningVersion = 0;
        }
    }

    private async Task<bool> LoadMoreAsync(bool waitIfBusy = false)
    {
        bool entered;
        if (waitIfBusy)
        {
            await _loadMoreLock.WaitAsync();
            entered = true;
        }
        else
        {
            entered = await _loadMoreLock.WaitAsync(0);
        }
        if (!entered) return false;

        try
        {
            return await LoadMoreCoreAsync();
        }
        finally
        {
            _loadMoreLock.Release();
        }
    }

    private async Task<bool> LoadMoreCoreAsync()
    {
        if (_items.Count >= _totalCount) return false;

        int version = _viewVersion;
        int offset = _items.Count;
        ViewMode mode = _mode;
        string folder = _currentFolder;
        int tagId = _currentTagId;

        _loadingMore = true;
        UpdatePagingUi();

        try
        {
            List<ImageItem> more = null;
            await Task.Run(() =>
            {
                switch (mode)
                {
                    case ViewMode.Folder:
                        more = _imageRepo.QueryPage(folder, _queryKeyword, _queryExtension,
                            _queryMinBytes, _queryMaxBytes, _queryFrom, null, offset, PageSize);
                        break;
                    case ViewMode.Favorites:
                        more = _imageRepo.GetFavoritesPage(offset, PageSize);
                        break;
                    case ViewMode.Tag:
                        more = _imageRepo.GetByTagPage(tagId, offset, PageSize);
                        break;
                }
            });
            if (version != _viewVersion) return false;
            more ??= new List<ImageItem>();

            if (more.Count == 0)
            {
                _totalCount = _items.Count;
                return false;
            }

            if (mode == ViewMode.Favorites)
            {
                foreach (var it in more) it.IsFavorite = true;
            }
            else
            {
                HashSet<int> favIds = await Task.Run(() => _favoriteRepo.GetFavoriteIds());
                if (version != _viewVersion) return false;
                foreach (var it in more) it.IsFavorite = favIds.Contains(it.ImageId);
            }

            _items.AddRange(more);
            AppendListItems(more);
            UpdateFavoriteUi();
            UpdatePagingUi();

            _ = RunThumbnailPumpAsync(version, _thumbCts.Token);
            return true;
        }
        catch (Exception ex)
        {
            if (version == _viewVersion)
                tsLblStatus.Text = "加载更多失败：" + ex.Message;
            return false;
        }
        finally
        {
            if (version == _viewVersion)
            {
                _loadingMore = false;
                UpdatePagingUi();
            }
        }
    }

    private void DisposeImageListImages()
    {
        foreach (Image img in imageList1.Images) img.Dispose();
        imageList1.Images.Clear();
    }

    private static Bitmap CreatePlaceholder(int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(72, 72, 72));
        using var pen = new Pen(Color.FromArgb(110, 110, 110));
        g.DrawRectangle(pen, 0, 0, size - 1, size - 1);
        using var font = new Font("Segoe UI", Math.Max(10f, size / 6f));
        using var brush = new SolidBrush(Color.FromArgb(170, 170, 170));
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("…", font, brush, new RectangleF(0, 0, size, size), sf);
        return bmp;
    }

    private ImageItem GetSelectedItem()
    {
        if (listView1.SelectedItems.Count == 0) return null;
        return listView1.SelectedItems[0].Tag as ImageItem;
    }

    private int GetSelectedIndex()
    {
        return listView1.SelectedItems.Count == 0 ? -1 : listView1.SelectedItems[0].Index;
    }

    private void UpdateFavoriteUi()
    {
        ImageItem item = GetSelectedItem();
        btnFavorite.Text = item != null && item.IsFavorite ? "★ 已收藏" : "☆ 收藏";
    }

    private void OpenPreview(int index)
    {
        if (index < 0 || index >= _items.Count) return;

        using var frm = new PreviewForm(_items, index, _totalCount, () => LoadMoreAsync());
        frm.ShowDialog(this);

        RefreshNavTree();
        if (_mode == ViewMode.Favorites) _ = LoadFavoritesAsync();
        else UpdateFavoriteUi();
    }

    private void OpenSinglePreview(BrowseHistoryItem h)
    {
        if (!File.Exists(h.FilePath))
        {
            MessageBox.Show("该图片文件已不存在：" + h.FilePath, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var item = new ImageItem
        {
            ImageId = h.ImageId,
            FilePath = h.FilePath,
            FileName = h.FileName,
            Extension = Path.GetExtension(h.FilePath).ToLowerInvariant(),
            IsAvailable = true
        };
        if (ImageLoader.TryGetSize(h.FilePath, out int w, out int hh)) { item.Width = w; item.Height = hh; }
        try { var fi = new FileInfo(h.FilePath); item.FileSize = fi.Length; item.LastModified = fi.LastWriteTime; } catch { }

        using var frm = new PreviewForm(new List<ImageItem> { item }, 0);
        frm.ShowDialog(this);
        RefreshNavTree();
    }

    private async Task MoveSelectionAsync(int delta)
    {
        if (_items.Count == 0 || _navBusy) return;
        _navBusy = true;
        try
        {
            int current = GetSelectedIndex();
            int next = current < 0 ? 0 : current + delta;

            if (next < 0)
            {
                if (_items.Count < _totalCount)
                {
                    tsLblStatus.Text = "前面的记录尚未加载，请先加载更多批次";
                    return;
                }
                next = _items.Count - 1;
            }
            else if (next >= _items.Count)
            {
                if (_items.Count < _totalCount)
                {
                    int before = _items.Count;
                    await LoadMoreAsync(waitIfBusy: true);
                    if (_items.Count <= before)
                    {
                        tsLblStatus.Text = "没有更多可加载的图片";
                        return;
                    }
                    next = before;
                }
                else
                {
                    next = 0;
                }
            }

            if (next < 0 || next >= _items.Count || next >= listView1.Items.Count) return;

            if (listView1.SelectedItems.Count > 0) listView1.SelectedItems[0].Selected = false;
            listView1.Items[next].Selected = true;
            listView1.Items[next].EnsureVisible();
            listView1.Focus();
            UpdateFavoriteUi();
            tsLblStatus.Text = $"第 {next + 1} / {_totalCount} 张：{_items[next].FileName}";
        }
        finally
        {
            _navBusy = false;
        }
    }

    private void ToggleFavoriteForSelected()
    {
        ImageItem item = GetSelectedItem();
        if (item == null)
        {
            tsLblStatus.Text = "请先在列表中选择一张图片";
            return;
        }

        try
        {
            bool favorite = !_favoriteRepo.IsFavorite(item.ImageId);
            _favoriteRepo.SetFavorite(item.ImageId, favorite);
            item.IsFavorite = favorite;
            UpdateFavoriteUi();
            tsLblStatus.Text = (favorite ? "已收藏：" : "已取消收藏：") + item.FileName;
            RefreshNavTree();

            if (_mode == ViewMode.Favorites) _ = LoadFavoritesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("收藏操作失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void EditTagsForSelected()
    {
        ImageItem item = GetSelectedItem();
        if (item == null)
        {
            tsLblStatus.Text = "请先在列表中选择一张图片";
            return;
        }

        try
        {
            List<Tag> allTags = _tagRepo.GetAll();
            List<int> currentIds = _tagRepo.GetForImage(item.ImageId).Select(t => t.TagId).ToList();

            using var dlg = new TagEditDialog(allTags, currentIds);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            var ids = new List<int>(dlg.CheckedTagIds);
            foreach (string name in dlg.NewTagNames)
                ids.Add(_tagRepo.GetOrCreate(name));
            _tagRepo.SetImageTags(item.ImageId, ids);

            RefreshNavTree();
            tsLblStatus.Text = $"已更新标签：{item.FileName}（共 {ids.Count} 个）";
        }
        catch (Exception ex)
        {
            MessageBox.Show("标签操作失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RotateSelectedThumbnail()
    {
        ImageItem item = GetSelectedItem();
        if (item == null)
        {
            tsLblStatus.Text = "请先在列表中选择一张图片";
            return;
        }

        int angle = (_rotations.TryGetValue(item.ImageId, out int cur) ? cur : 0) + 90;
        angle %= 360;
        _rotations[item.ImageId] = angle;
        _ = RotateThumbnailAsync(item, angle);
    }

    private async Task RotateThumbnailAsync(ImageItem item, int angle)
    {
        try
        {
            Bitmap thumb = await _thumbService.GetThumbnailAsync(item, _thumbSize, CancellationToken.None);
            if (thumb == null) return;

            Bitmap rotated = angle == 0 ? thumb : _transformService.Rotate(thumb, angle);
            if (!ReferenceEquals(rotated, thumb)) thumb.Dispose();

            Bitmap cell = ImageLoader.FitToCanvas(rotated, _thumbSize);
            rotated.Dispose();

            int index = _items.IndexOf(item);
            if (index < 0) { cell.Dispose(); return; }

            int newImageIndex = imageList1.Images.Count;
            imageList1.Images.Add(cell);
            listView1.Items[index].ImageIndex = newImageIndex;

            tsLblStatus.Text = $"缩略图预览旋转 {angle}°（不修改原文件）：{item.FileName}";
        }
        catch (Exception ex)
        {
            tsLblStatus.Text = "旋转预览失败：" + ex.Message;
        }
    }

    private void DeleteSelected()
    {
        ImageItem item = GetSelectedItem();
        if (item == null)
        {
            tsLblStatus.Text = "请先在列表中选择一张图片";
            return;
        }

        DialogResult r = MessageBox.Show(
            $"确定把该文件移到回收站吗？\n\n{item.FilePath}",
            "删除确认",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (r != DialogResult.Yes) return;

        try
        {
            new FileOperationService().DeleteToRecycleBin(item.FilePath);
            _imageRepo.SetAvailable(item.ImageId, false);

            int index = _items.IndexOf(item);
            _items.Remove(item);
            if (index >= 0 && index < listView1.Items.Count) listView1.Items.RemoveAt(index);
            _totalCount = Math.Max(_items.Count, _totalCount - 1);
            UpdatePagingUi();
            tsLblStatus.Text = "已移到回收站：" + item.FileName;
        }
        catch (Exception ex)
        {
            MessageBox.Show("删除失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void tsmiOpenFolder_Click(object sender, EventArgs e) => await ShowOpenFolderDialogAsync();

    private async Task ShowOpenFolderDialogAsync()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "选择图片文件夹",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            await OpenFolderAsync(dlg.SelectedPath);
    }

    private async void tsmiExportList_Click(object sender, EventArgs e)
    {
        if (_exporting)
        {
            tsLblStatus.Text = "正在导出，请稍候...";
            return;
        }
        if (_totalCount == 0 || _items.Count == 0)
        {
            MessageBox.Show("当前列表为空，没有可导出的内容。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Title = "导出全部结果",
            Filter = "CSV 文件 (*.csv)|*.csv",
            FileName = "图片清单.csv"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            int count = await ExportAllAsync(dlg.FileName);
            string scope = _mode switch
            {
                ViewMode.Folder => "当前筛选条件下的全部结果",
                ViewMode.Favorites => "收藏夹中的全部图片",
                _ => "当前标签下的全部图片"
            };
            MessageBox.Show($"导出完成：{dlg.FileName}\n\n范围：{scope}\n条数：{count}", "导出清单", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            tsLblStatus.Text = "导出失败";
            MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task<int> ExportAllAsync(string csvPath)
    {
        ViewMode mode = _mode;
        string folder = _currentFolder;
        string keyword = _queryKeyword;
        string ext = _queryExtension;
        long minBytes = _queryMinBytes;
        long maxBytes = _queryMaxBytes;
        DateTime? from = _queryFrom;
        int tagId = _currentTagId;

        _exporting = true;
        tsLblStatus.Text = $"正在导出全部结果（约 {_totalCount} 条）...";
        try
        {
            int count = await Task.Run(() =>
            {
                const int batch = 500;
                var list = new List<ImageItem>();
                int offset = 0;
                while (true)
                {
                    List<ImageItem> page = mode switch
                    {
                        ViewMode.Folder => _imageRepo.QueryPage(folder, keyword, ext, minBytes, maxBytes, from, null, offset, batch),
                        ViewMode.Favorites => _imageRepo.GetFavoritesPage(offset, batch),
                        ViewMode.Tag => _imageRepo.GetByTagPage(tagId, offset, batch),
                        _ => new List<ImageItem>()
                    };
                    if (page.Count == 0) break;
                    list.AddRange(page);
                    offset += page.Count;
                    if (page.Count < batch) break;
                }

                new FileOperationService().ExportList(list, csvPath);
                return list.Count;
            });

            tsLblStatus.Text = $"已导出 {count} 条到 {csvPath}";
            return count;
        }
        finally
        {
            _exporting = false;
        }
    }

    private void tsmiExit_Click(object sender, EventArgs e) => Close();

    private void tsmiFavorite_Click(object sender, EventArgs e) => ToggleFavoriteForSelected();
    private void tsmiEditTags_Click(object sender, EventArgs e) => EditTagsForSelected();
    private void tsmiRotate_Click(object sender, EventArgs e) => RotateSelectedThumbnail();
    private void tsmiDelete_Click(object sender, EventArgs e) => DeleteSelected();

    private async void tsmiRefresh_Click(object sender, EventArgs e) => await ReloadCurrentViewAsync();

    private void tsmiAbout_Click(object sender, EventArgs e)
    {
        MessageBox.Show(
            "本地图片浏览器（LocalImageViewer）\n\n" +
            "《Windows开发基础》期末大作业\n" +
            "技术栈：C# / WinForms / .NET 8 / SQL Server（ADO.NET）\n\n" +
            "主要功能：\n" +
            "  · 文件夹扫描与图片索引（增量同步、IsAvailable 标记）\n" +
            "  · 异步缩略图加载与磁盘缓存\n" +
            "  · 大图预览：鼠标锚点缩放、适应窗口、实际尺寸、非破坏性旋转、全屏\n" +
            "  · 收藏、标签、浏览历史、最近文件夹\n" +
            "  · 文件名/格式/大小/修改时间筛选、CSV 导出",
            "关于",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void btnOpenFolder_Click(object sender, EventArgs e) => _ = ShowOpenFolderDialogAsync();
    private void btnPrev_Click(object sender, EventArgs e) => _ = MoveSelectionAsync(-1);
    private void btnNext_Click(object sender, EventArgs e) => _ = MoveSelectionAsync(1);
    private void btnFavorite_Click(object sender, EventArgs e) => ToggleFavoriteForSelected();
    private void btnEditTags_Click(object sender, EventArgs e) => EditTagsForSelected();
    private void btnRotate_Click(object sender, EventArgs e) => RotateSelectedThumbnail();
    private void btnDelete_Click(object sender, EventArgs e) => DeleteSelected();
    private async void btnLoadMore_Click(object sender, EventArgs e) => await LoadMoreAsync();

    private async void btnSettings_Click(object sender, EventArgs e)
    {
        using var dlg = new SettingsForm();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        int oldSize = _thumbSize;
        LoadSettings();
        tsLblStatus.Text = "设置已保存";
        if (oldSize != _thumbSize)
        {
            _rotations.Clear();
            await ReloadCurrentViewAsync();
        }
    }

    private async void btnApplyFilter_Click(object sender, EventArgs e)
    {
        if (_mode != ViewMode.Folder)
        {
            tsLblStatus.Text = "筛选仅对“文件夹浏览”列表生效";
            return;
        }
        await ApplyFilterAsync();
    }

    private async void btnClearFilter_Click(object sender, EventArgs e)
    {
        txtSearch.Clear();
        cboExtension.SelectedIndex = 0;
        numMinSize.Value = 0;
        numMaxSize.Value = 0;
        dtpFrom.Checked = false;
        if (_mode == ViewMode.Folder) await ApplyFilterAsync();
    }

    private async void txtSearch_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            if (_mode == ViewMode.Folder) await ApplyFilterAsync();
        }
    }

    private void listView1_ItemActivate(object sender, EventArgs e)
    {
        int idx = GetSelectedIndex();
        if (idx >= 0) OpenPreview(idx);
    }

    private void listView1_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            int idx = GetSelectedIndex();
            if (idx >= 0) OpenPreview(idx);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Delete)
        {
            DeleteSelected();
            e.Handled = true;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        CancelPendingScan();
        _thumbCts?.Cancel();
        _thumbCts?.Dispose();
        base.OnFormClosed(e);
    }
}
