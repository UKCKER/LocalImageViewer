using System.Drawing.Drawing2D;
using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Services;
using LocalImageViewer.Utils;

namespace LocalImageViewer.Forms;

public partial class MainForm : Form
{
    private enum ViewMode { Folder, Favorites, Tag }

    private static readonly ImageSortField[] SortFields =
    {
        ImageSortField.FileName,
        ImageSortField.FileSize,
        ImageSortField.LastModified,
        ImageSortField.Resolution,
        ImageSortField.Width,
        ImageSortField.Height,
        ImageSortField.FavoriteAddedAt
    };

    private readonly ImageRepository _imageRepo = new();
    private readonly TagRepository _tagRepo = new();
    private readonly FavoriteRepository _favoriteRepo = new();
    private readonly HistoryRepository _historyRepo = new();
    private readonly SettingsRepository _settingsRepo = new();
    private readonly RecentFolderRepository _recentRepo = new();
    private readonly ImageScanService _scanService;
    private readonly ScanCoordinator _scanCoordinator;
    private readonly ImageQueryService _queryService;
    private readonly BatchOperationService _batchService;
    private readonly CsvExportService _csvExportService;
    private ThumbnailService _thumbService = new();
    private readonly ImageTransformService _transformService = new();
    private readonly RequestTracker _viewTracker = new();

    private readonly Dictionary<int, int> _rotations = new();
    private readonly Dictionary<ImageItem, ListViewItem> _listItemMap = new();
    private ViewMode _mode = ViewMode.Folder;
    private string _currentFolder;
    private int _currentTagId;
    private string _currentTagName;
    private bool _scanRecursive;
    private bool _folderRecursive;
    private ImageQuery _query = new();
    private List<ImageItem> _items = new();
    private readonly SemaphoreSlim _loadMoreLock = new(1, 1);
    private int _thumbSize = 120;
    private bool _suppressTreeEvents;
    private bool _suppressSortEvents;
    private bool _navBusy;
    private bool _exporting;
    private bool _batchBusy;

    private int _totalCount;
    private int _thumbNextIndex;
    private int _pumpRunningVersion;
    private bool _loadingMore;

    private const int PageSize = 300;
    private const string FavoritesNodeKey = "favorites-root";

    public MainForm()
    {
        InitializeComponent();
        _scanService = new ImageScanService(_imageRepo);
        _scanCoordinator = new ScanCoordinator(_scanService);
        _queryService = new ImageQueryService(_imageRepo);
        _batchService = new BatchOperationService(_favoriteRepo, _tagRepo, _imageRepo, new FileOperationService());
        _csvExportService = new CsvExportService(_queryService);

        _suppressSortEvents = true;
        try
        {
            cboExtension.Items.Clear();
            cboExtension.Items.Add("全部格式");
            foreach (string ext in ImageLoader.SupportedExtensions) cboExtension.Items.Add(ext);
            cboExtension.SelectedIndex = 0;

            cboOrientation.Items.Clear();
            cboOrientation.Items.AddRange(new object[] { "全部方向", "横向（宽 > 高）", "纵向（高 > 宽）", "正方形（宽 = 高）" });
            cboOrientation.SelectedIndex = 0;

            cboSortField.Items.Clear();
            cboSortField.Items.AddRange(new object[] { "文件名", "文件大小", "修改时间", "分辨率", "宽度", "高度", "收藏时间" });
            cboSortField.SelectedIndex = 0;

            cboSortDirection.Items.Clear();
            cboSortDirection.Items.AddRange(new object[] { "升序", "降序" });
            cboSortDirection.SelectedIndex = 0;
        }
        finally
        {
            _suppressSortEvents = false;
        }

        dtpFrom.Checked = false;

        listView1.SelectedIndexChanged += (_, _) => UpdateFavoriteUi();
        UpdateFilterUiForMode();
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
        _scanRecursive = _settingsRepo.Get("IncludeSubfolders", "0") == "1";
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

            int favoriteCount = _imageRepo.CountFavorites();
            var favNode = new TreeNode($"收藏夹 ({favoriteCount})") { Tag = FavoritesNodeKey };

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
    }

    private void CancelPendingScan()
    {
        _scanCoordinator.CancelPending();
    }

    private async Task OpenFolderAsync(string folder)
    {
        folder = ImageScanService.NormalizeFolder(folder);
        if (!Directory.Exists(folder))
        {
            MessageBox.Show("文件夹不存在：" + folder, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        bool recursive = _scanRecursive;
        ScanCoordinator.ScanRequest request = _scanCoordinator.Begin();
        tsLblStatus.Text = "正在扫描文件夹...";
        try
        {
            ScanResult scanResult = await _scanCoordinator.RunAsync(
                request,
                folder,
                new ScanOptions { IncludeSubfolders = recursive },
                (done, total) =>
                {
                    if (done % 10 != 0 && done != total) return;
                    if (IsDisposed || !IsHandleCreated) return;
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            if (!_scanCoordinator.IsCurrent(request)) return;
                            tsLblStatus.Text = $"正在扫描 {done}/{total}...";
                        }));
                    }
                    catch (InvalidOperationException)
                    {
                    }
                });

            if (!_scanCoordinator.IsCurrent(request)) return;

            _folderRecursive = recursive;
            _mode = ViewMode.Folder;
            _currentFolder = folder;
            _currentTagId = 0;
            _currentTagName = null;
            _rotations.Clear();
            EnsureSortAppliesToScope(ImageScope.Folder);
            UpdateFilterUiForMode();

            _recentRepo.Touch(folder);
            RefreshNavTree();

            tsLblFolder.Text = folder;
            tsLblStatus.Text = $"扫描完成，共 {scanResult.AvailableCount} 张可用图片";

            await ApplyFilterAsync();

            if (!_scanCoordinator.IsCurrent(request) || _mode != ViewMode.Folder) return;

            var notes = new List<string>();
            if (scanResult.FailedDirectories.Count > 0)
                notes.Add($"{scanResult.FailedDirectories.Count} 个目录无法访问（部分失败）");
            if (scanResult.SkippedLinkCount > 0)
                notes.Add($"忽略 {scanResult.SkippedLinkCount} 个目录链接");
            if (scanResult.FailedMetadataCount > 0)
                notes.Add($"{scanResult.FailedMetadataCount} 个文件暂时无法读取");
            if (scanResult.DisappearedFileCount > 0)
                notes.Add($"{scanResult.DisappearedFileCount} 个文件已消失");
            if (notes.Count > 0)
                tsLblStatus.Text += "；" + string.Join("；", notes);

            if (_items.Count > 0 && _settingsRepo.Get("OpenFolderMode", "0") == "1")
                OpenPreview(0);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!_scanCoordinator.IsCurrent(request)) return;
            if (IsDisposed) return;
            MessageBox.Show("扫描文件夹失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            tsLblStatus.Text = "扫描失败";
        }
    }

    private int BeginNewView(out CancellationToken viewToken)
    {
        _thumbNextIndex = 0;
        _loadingMore = false;
        return _viewTracker.Begin(out viewToken);
    }

    private bool IsViewCurrent(int version, CancellationToken viewToken)
    {
        return _viewTracker.IsCurrent(version, viewToken);
    }

    private async Task<bool> LoadFirstPageForCurrentQueryAsync(ImageQuery query, string errorTitle)
    {
        _query = query;
        int version = BeginNewView(out CancellationToken viewToken);
        try
        {
            List<ImageItem> items = null;
            int total = 0;
            await Task.Run(() =>
            {
                items = _queryService.QueryPage(query, 0, PageSize);
                total = _queryService.Count(query);
            });
            if (!IsViewCurrent(version, viewToken)) return false;

            await ShowFirstPageAsync(items, total, version, viewToken);
            if (!IsViewCurrent(version, viewToken)) return false;
            return true;
        }
        catch (Exception ex)
        {
            if (IsViewCurrent(version, viewToken))
                MessageBox.Show(errorTitle + "：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private ImageSortField GetSortField()
    {
        int idx = cboSortField.SelectedIndex;
        return idx >= 0 && idx < SortFields.Length ? SortFields[idx] : ImageSortField.FileName;
    }

    private SortDirection GetSortDirection()
    {
        return cboSortDirection.SelectedIndex == 1 ? SortDirection.Descending : SortDirection.Ascending;
    }

    private ImageOrientation? GetOrientation()
    {
        switch (cboOrientation.SelectedIndex)
        {
            case 1: return ImageOrientation.Landscape;
            case 2: return ImageOrientation.Portrait;
            case 3: return ImageOrientation.Square;
            default: return null;
        }
    }

    private void SetSortControls(ImageSortField field, SortDirection direction)
    {
        _suppressSortEvents = true;
        try
        {
            int idx = Array.IndexOf(SortFields, field);
            if (idx < 0) idx = 0;
            cboSortField.SelectedIndex = idx;
            cboSortDirection.SelectedIndex = direction == SortDirection.Descending ? 1 : 0;
        }
        finally
        {
            _suppressSortEvents = false;
        }
    }

    private void EnsureSortAppliesToScope(ImageScope scope)
    {
        if (scope == ImageScope.Favorites)
        {
            if (GetSortField() != ImageSortField.FavoriteAddedAt || GetSortDirection() != SortDirection.Descending)
                SetSortControls(ImageSortField.FavoriteAddedAt, SortDirection.Descending);
        }
        else if (GetSortField() == ImageSortField.FavoriteAddedAt)
        {
            SetSortControls(ImageSortField.FileName, SortDirection.Ascending);
        }
    }

    private (ImageSortField field, SortDirection direction) GetEffectiveSort(ImageScope scope)
    {
        ImageSortField field = GetSortField();
        SortDirection direction = GetSortDirection();
        if (field == ImageSortField.FavoriteAddedAt && scope != ImageScope.Favorites)
            return (ImageSortField.FileName, SortDirection.Ascending);
        return (field, direction);
    }

    private ImageQuery BuildFolderQuery(string folder, bool recursive)
    {
        var (sortField, sortDirection) = GetEffectiveSort(ImageScope.Folder);
        return new ImageQuery
        {
            Scope = ImageScope.Folder,
            Folder = folder,
            IncludeSubfolders = recursive,
            Keyword = string.IsNullOrWhiteSpace(txtSearch.Text) ? null : txtSearch.Text.Trim(),
            Extension = cboExtension.SelectedIndex > 0 ? cboExtension.SelectedItem as string : null,
            MinSize = (long)numMinSize.Value * 1024L,
            MaxSize = (long)numMaxSize.Value * 1024L,
            ModifiedFrom = dtpFrom.Checked ? dtpFrom.Value.Date : (DateTime?)null,
            MinWidth = (int)numMinWidth.Value,
            MaxWidth = (int)numMaxWidth.Value,
            MinHeight = (int)numMinHeight.Value,
            MaxHeight = (int)numMaxHeight.Value,
            Orientation = GetOrientation(),
            SortField = sortField,
            SortDirection = sortDirection
        };
    }

    private string BuildFolderStatus()
    {
        string scope = _query.IncludeSubfolders ? "（含子文件夹）" : "";
        return _query.HasActiveFilters
            ? $"筛选结果 {_totalCount} 张{scope}"
            : $"共 {_totalCount} 张可用图片{scope}";
    }

    private void UpdateFilterUiForMode()
    {
        bool folderMode = _mode == ViewMode.Folder;
        txtSearch.Enabled = folderMode;
        cboExtension.Enabled = folderMode;
        dtpFrom.Enabled = folderMode;
        numMinSize.Enabled = folderMode;
        numMaxSize.Enabled = folderMode;
        numMinWidth.Enabled = folderMode;
        numMaxWidth.Enabled = folderMode;
        numMinHeight.Enabled = folderMode;
        numMaxHeight.Enabled = folderMode;
        cboOrientation.Enabled = folderMode;
        btnApplyFilter.Enabled = folderMode;
        btnClearFilter.Enabled = folderMode;
    }

    private async Task ApplyFilterAsync()
    {
        if (_mode != ViewMode.Folder || string.IsNullOrEmpty(_currentFolder)) return;

        ImageQuery query = BuildFolderQuery(_currentFolder, _folderRecursive);
        if (await LoadFirstPageForCurrentQueryAsync(query, "筛选查询失败"))
            tsLblStatus.Text = BuildFolderStatus();
    }

    private async Task LoadFavoritesAsync()
    {
        CancelPendingScan();
        bool entering = _mode != ViewMode.Favorites;
        _mode = ViewMode.Favorites;
        _currentFolder = null;
        _currentTagId = 0;
        _currentTagName = null;
        if (entering) EnsureSortAppliesToScope(ImageScope.Favorites);
        UpdateFilterUiForMode();
        tsLblFolder.Text = "收藏夹";

        var query = new ImageQuery
        {
            Scope = ImageScope.Favorites,
            SortField = ImageSortField.FavoriteAddedAt,
            SortDirection = SortDirection.Descending
        };
        var (favField, favDir) = GetEffectiveSort(ImageScope.Favorites);
        query.SortField = favField;
        query.SortDirection = favDir;
        if (await LoadFirstPageForCurrentQueryAsync(query, "加载收藏夹失败"))
            tsLblStatus.Text = $"收藏夹共 {_totalCount} 张";
    }

    private async Task LoadTagAsync(Tag tag)
    {
        if (tag == null) return;
        CancelPendingScan();
        bool entering = _mode != ViewMode.Tag;
        _mode = ViewMode.Tag;
        _currentFolder = null;
        _currentTagId = tag.TagId;
        _currentTagName = tag.TagName;
        _rotations.Clear();
        if (entering) EnsureSortAppliesToScope(ImageScope.Tag);
        UpdateFilterUiForMode();
        tsLblFolder.Text = "标签：" + tag.TagName;

        var (tagSortField, tagSortDirection) = GetEffectiveSort(ImageScope.Tag);
        var query = new ImageQuery
        {
            Scope = ImageScope.Tag,
            TagId = tag.TagId,
            SortField = tagSortField,
            SortDirection = tagSortDirection
        };
        if (await LoadFirstPageForCurrentQueryAsync(query, "加载标签图片失败"))
            tsLblStatus.Text = $"标签「{tag.TagName}」共 {_totalCount} 张";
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
                if (_currentTagId > 0)
                    await LoadTagAsync(new Tag { TagId = _currentTagId, TagName = _currentTagName ?? string.Empty });
                break;
        }
    }

    private async Task ReloadForSortChangeAsync()
    {
        if (_batchBusy) return;
        switch (_mode)
        {
            case ViewMode.Folder:
                if (GetSortField() == ImageSortField.FavoriteAddedAt) SetSortControls(ImageSortField.FileName, SortDirection.Ascending);
                if (!string.IsNullOrEmpty(_currentFolder)) await ApplyFilterAsync();
                break;
            case ViewMode.Favorites:
                await LoadFavoritesAsync();
                break;
            case ViewMode.Tag:
                if (GetSortField() == ImageSortField.FavoriteAddedAt) SetSortControls(ImageSortField.FileName, SortDirection.Ascending);
                if (_currentTagId > 0)
                    await LoadTagAsync(new Tag { TagId = _currentTagId, TagName = _currentTagName ?? string.Empty });
                break;
        }
    }

    private async void cboSort_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (_suppressSortEvents) return;
        await ReloadForSortChangeAsync();
    }

    private async Task ShowFirstPageAsync(List<ImageItem> items, int totalCount, int version, CancellationToken viewToken)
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
                favIds = await Task.Run(() => _favoriteRepo.GetFavoriteIds(), viewToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (!IsViewCurrent(version, viewToken)) return;
            foreach (var it in items) it.IsFavorite = favIds.Contains(it.ImageId);
        }

        _items = items;
        _totalCount = Math.Max(totalCount, items.Count);

        listView1.BeginUpdate();
        try
        {
            listView1.Items.Clear();
            _listItemMap.Clear();
            DisposeImageListImages();
            imageList1.ImageSize = new Size(_thumbSize, _thumbSize);
            imageList1.Images.Add(CreatePlaceholder(_thumbSize));

            foreach (var it in items)
            {
                var lv = new ListViewItem(it.FileName) { ImageIndex = 0, Tag = it };
                listView1.Items.Add(lv);
                _listItemMap[it] = lv;
            }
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

        await RunThumbnailPumpAsync(version, viewToken);
    }

    private void AppendListItems(List<ImageItem> more)
    {
        listView1.BeginUpdate();
        try
        {
            foreach (var it in more)
            {
                var lv = new ListViewItem(it.FileName) { ImageIndex = 0, Tag = it };
                listView1.Items.Add(lv);
                _listItemMap[it] = lv;
            }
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
            while (IsViewCurrent(version, ct))
            {
                if (_thumbNextIndex >= _items.Count) break;
                int i = _thumbNextIndex;
                ImageItem item = _items[i];
                _thumbNextIndex = i + 1;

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

                if (!IsViewCurrent(version, ct))
                {
                    thumb?.Dispose();
                    break;
                }

                if (thumb != null)
                {
                    if (!_listItemMap.TryGetValue(item, out ListViewItem lv) || !ReferenceEquals(lv.Tag, item))
                    {
                        thumb.Dispose();
                        continue;
                    }
                    Bitmap cell = ImageLoader.FitToCanvas(thumb, _thumbSize);
                    thumb.Dispose();
                    int idx = imageList1.Images.Count;
                    imageList1.Images.Add(cell);
                    lv.ImageIndex = idx;
                }

                finished++;
                if (finished % 5 == 0 || _thumbNextIndex >= _items.Count)
                    tsLblStatus.Text = $"正在加载缩略图 {_thumbNextIndex}/{_items.Count}...";
            }

            if (IsViewCurrent(version, ct))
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

        int version = _viewTracker.Version;
        CancellationToken viewToken = _viewTracker.Token;
        int offset = _items.Count;
        ImageQuery query = _query;
        bool favoritesScope = _mode == ViewMode.Favorites;

        _loadingMore = true;
        UpdatePagingUi();

        try
        {
            List<ImageItem> more = null;
            await Task.Run(() =>
            {
                more = _queryService.QueryPage(query, offset, PageSize);
            });
            if (!IsViewCurrent(version, viewToken)) return false;
            more ??= new List<ImageItem>();

            if (more.Count == 0)
            {
                _totalCount = _items.Count;
                return false;
            }

            if (favoritesScope)
            {
                foreach (var it in more) it.IsFavorite = true;
            }
            else
            {
                HashSet<int> favIds = await Task.Run(() => _favoriteRepo.GetFavoriteIds());
                if (!IsViewCurrent(version, viewToken)) return false;
                foreach (var it in more) it.IsFavorite = favIds.Contains(it.ImageId);
            }

            _items.AddRange(more);
            AppendListItems(more);
            UpdateFavoriteUi();
            UpdatePagingUi();

            _ = RunThumbnailPumpAsync(version, viewToken);
            return true;
        }
        catch (Exception ex)
        {
            if (IsViewCurrent(version, viewToken))
                tsLblStatus.Text = "加载更多失败：" + ex.Message;
            return false;
        }
        finally
        {
            if (IsViewCurrent(version, viewToken))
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

    private List<ImageItem> GetSelectedItems()
    {
        var list = new List<ImageItem>();
        foreach (ListViewItem lv in listView1.SelectedItems)
        {
            if (lv.Tag is ImageItem it) list.Add(it);
        }
        return list;
    }

    private void UpdateFavoriteUi()
    {
        int count = listView1.SelectedItems.Count;
        tsLblSelection.Text = $"已选 {count} 张";

        if (count == 0)
        {
            btnFavorite.Text = "☆ 收藏";
            return;
        }
        if (count == 1)
        {
            ImageItem item = GetSelectedItem();
            btnFavorite.Text = item != null && item.IsFavorite ? "★ 已收藏" : "☆ 收藏";
            return;
        }

        bool allFavorite = true;
        foreach (ImageItem item in GetSelectedItems())
        {
            if (!item.IsFavorite)
            {
                allFavorite = false;
                break;
            }
        }
        btnFavorite.Text = allFavorite ? $"★ 取消收藏 ({count})" : $"☆ 收藏 ({count})";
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
            int version = _viewTracker.Version;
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
                    if (version != _viewTracker.Version) return;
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

            var selected = new List<ListViewItem>();
            foreach (ListViewItem lv in listView1.SelectedItems) selected.Add(lv);
            foreach (ListViewItem lv in selected) lv.Selected = false;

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

    private async Task SetFavoriteForSelectionAsync()
    {
        if (_batchBusy)
        {
            tsLblStatus.Text = "正在执行批量操作，请稍候...";
            return;
        }
        List<ImageItem> selected = GetSelectedItems();
        if (selected.Count == 0)
        {
            tsLblStatus.Text = "请先在列表中选择图片";
            return;
        }

        bool targetFavorite = selected.Any(x => !x.IsFavorite);
        List<int> ids = selected.Select(x => x.ImageId).ToList();
        int version = _viewTracker.Version;

        _batchBusy = true;
        try
        {
            BatchResult result = await Task.Run(() => _batchService.SetFavorite(ids, targetFavorite));
            RefreshNavTree();

            if (result.Failed > 0)
            {
                string err = result.Errors.Count > 0 ? result.Errors[0] : "未知错误";
                MessageBox.Show($"收藏操作失败：成功 {result.Succeeded} 张，失败 {result.Failed} 张。\n{err}",
                    "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                tsLblStatus.Text = $"收藏操作完成：成功 {result.Succeeded} 张，失败 {result.Failed} 张";
                return;
            }

            if (version == _viewTracker.Version)
            {
                foreach (ImageItem item in selected) item.IsFavorite = targetFavorite;
                UpdateFavoriteUi();
                tsLblStatus.Text = targetFavorite
                    ? (selected.Count == 1 ? "已收藏：" + selected[0].FileName : $"已收藏 {result.Succeeded} 张图片")
                    : (selected.Count == 1 ? "已取消收藏：" + selected[0].FileName : $"已取消收藏 {result.Succeeded} 张图片");
                if (_mode == ViewMode.Favorites) _ = LoadFavoritesAsync();
            }
            else
            {
                tsLblStatus.Text = targetFavorite
                    ? $"已收藏 {result.Succeeded} 张图片"
                    : $"已取消收藏 {result.Succeeded} 张图片";
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("收藏操作失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _batchBusy = false;
        }
    }

    private void EditTagsForSelected()
    {
        List<ImageItem> selected = GetSelectedItems();
        if (selected.Count == 0)
        {
            tsLblStatus.Text = "请先在列表中选择一张图片";
            return;
        }
        if (selected.Count > 1)
        {
            tsLblStatus.Text = "编辑标签仅支持单张图片；多选请使用“图片”菜单中的批量添加/移除标签";
            return;
        }
        ImageItem item = selected[0];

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
            if (_mode == ViewMode.Tag) _ = ReloadCurrentViewAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("标签操作失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task BatchEditTagsAsync(bool adding)
    {
        if (_batchBusy)
        {
            tsLblStatus.Text = "正在执行批量操作，请稍候...";
            return;
        }
        List<ImageItem> selected = GetSelectedItems();
        if (selected.Count == 0)
        {
            tsLblStatus.Text = "请先在列表中选择图片";
            return;
        }

        string title = adding ? "批量添加标签" : "批量移除标签";
        string hint = adding
            ? $"为所选的 {selected.Count} 张图片添加标签："
            : $"从所选的 {selected.Count} 张图片移除标签：";
        List<int> ids = selected.Select(x => x.ImageId).ToList();
        int version = _viewTracker.Version;
        CancellationToken viewToken = _viewTracker.Token;

        List<Tag> tags;
        try
        {
            if (adding)
            {
                tags = await Task.Run(() => _tagRepo.GetAll());
            }
            else
            {
                tags = await Task.Run(() =>
                {
                    var map = new Dictionary<int, Tag>();
                    foreach (int id in ids)
                    {
                        foreach (Tag t in _tagRepo.GetForImage(id)) map[t.TagId] = t;
                    }
                    return map.Values.OrderBy(t => t.TagName, StringComparer.OrdinalIgnoreCase).ToList();
                });
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("读取标签失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (!IsViewCurrent(version, viewToken))
        {
            tsLblStatus.Text = "视图已切换，已取消批量标签操作";
            return;
        }

        if (!adding && tags.Count == 0)
        {
            tsLblStatus.Text = "所选图片没有任何标签可移除";
            return;
        }

        using var dlg = new TagEditDialog(tags, new List<int>(), title, hint, allowNewTags: adding);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        if (!IsViewCurrent(version, viewToken))
        {
            tsLblStatus.Text = "视图已切换，已取消批量标签操作";
            return;
        }

        var tagIds = new List<int>(dlg.CheckedTagIds);
        var newNames = new List<string>(dlg.NewTagNames);
        if (tagIds.Count == 0 && newNames.Count == 0)
        {
            tsLblStatus.Text = "未选择任何标签";
            return;
        }

        if (_batchBusy)
        {
            tsLblStatus.Text = "正在执行批量操作，请稍候...";
            return;
        }

        _batchBusy = true;
        try
        {
            BatchResult result = await Task.Run(() =>
            {
                foreach (string name in newNames) tagIds.Add(_tagRepo.GetOrCreate(name));
                return adding ? _batchService.AddTags(ids, tagIds) : _batchService.RemoveTags(ids, tagIds);
            });
            RefreshNavTree();

            if (result.Failed > 0)
            {
                string err = result.Errors.Count > 0 ? result.Errors[0] : "未知错误";
                MessageBox.Show($"{(adding ? "添加" : "移除")}标签失败：成功 {result.Succeeded} 张，失败 {result.Failed} 张。\n{err}",
                    "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                tsLblStatus.Text = $"批量标签操作完成：成功 {result.Succeeded} 张，失败 {result.Failed} 张";
                return;
            }

            int tagCount = tagIds.Distinct().Count();
            tsLblStatus.Text = adding
                ? $"已为 {result.Succeeded} 张图片添加 {tagCount} 个标签"
                : $"已从 {result.Succeeded} 张图片移除 {tagCount} 个标签";

            if (IsViewCurrent(version, viewToken) && _mode == ViewMode.Tag)
                await ReloadCurrentViewAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("批量标签操作失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _batchBusy = false;
        }
    }

    private void RotateSelectedThumbnail()
    {
        List<ImageItem> selected = GetSelectedItems();
        if (selected.Count == 0)
        {
            tsLblStatus.Text = "请先在列表中选择一张图片";
            return;
        }
        if (selected.Count > 1)
        {
            tsLblStatus.Text = "旋转仅支持单张图片";
            return;
        }
        ImageItem item = selected[0];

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
            if (index < 0 || !_listItemMap.TryGetValue(item, out ListViewItem lv) || !ReferenceEquals(lv.Tag, item))
            {
                cell.Dispose();
                return;
            }

            int newImageIndex = imageList1.Images.Count;
            imageList1.Images.Add(cell);
            lv.ImageIndex = newImageIndex;

            tsLblStatus.Text = $"缩略图预览旋转 {angle}°（不修改原文件）：{item.FileName}";
        }
        catch (Exception ex)
        {
            tsLblStatus.Text = "旋转预览失败：" + ex.Message;
        }
    }

    private async Task DeleteSelectedAsync()
    {
        if (_batchBusy)
        {
            tsLblStatus.Text = "正在执行批量操作，请稍候...";
            return;
        }
        List<ImageItem> selected = GetSelectedItems();
        if (selected.Count == 0)
        {
            tsLblStatus.Text = "请先在列表中选择一张图片";
            return;
        }

        const int previewLimit = 10;
        string preview = string.Join("\n", selected.Take(previewLimit).Select(x => x.FilePath));
        if (selected.Count > previewLimit) preview += $"\n... 共 {selected.Count} 个文件";
        string text = selected.Count == 1
            ? $"确定把该文件移到回收站吗？\n\n{preview}"
            : $"确定把以下 {selected.Count} 个文件移到回收站吗？\n\n{preview}";

        DialogResult r = MessageBox.Show(text, "删除确认", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (r != DialogResult.Yes) return;

        int version = _viewTracker.Version;
        _batchBusy = true;
        try
        {
            BatchResult result = await Task.Run(() => _batchService.DeleteToRecycleBin(selected));
            RefreshNavTree();

            if (version == _viewTracker.Version && result.SucceededImageIds.Count > 0)
            {
                ApplyDeletedItems(new HashSet<int>(result.SucceededImageIds));
                if (_mode == ViewMode.Favorites) _ = LoadFavoritesAsync();
            }

            if (result.Failed > 0)
            {
                string firstErr = result.Errors.Count > 0 ? result.Errors[0] : "未知错误";
                MessageBox.Show($"删除完成：成功 {result.Succeeded} 个，失败 {result.Failed} 个。\n{firstErr}",
                    "删除结果", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                tsLblStatus.Text = $"删除完成：成功 {result.Succeeded} 个，失败 {result.Failed} 个";
            }
            else
            {
                tsLblStatus.Text = selected.Count == 1
                    ? "已移到回收站：" + selected[0].FileName
                    : $"已把 {result.Succeeded} 个文件移到回收站";
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("删除失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _batchBusy = false;
        }
    }

    private void ApplyDeletedItems(HashSet<int> okIds)
    {
        if (okIds == null || okIds.Count == 0) return;

        int removedBeforeCursor = 0;
        int prefixEnd = Math.Min(_thumbNextIndex, _items.Count);
        for (int i = 0; i < prefixEnd; i++)
        {
            if (okIds.Contains(_items[i].ImageId)) removedBeforeCursor++;
        }

        for (int i = listView1.Items.Count - 1; i >= 0; i--)
        {
            ListViewItem lv = listView1.Items[i];
            if (lv.Tag is ImageItem it && okIds.Contains(it.ImageId))
            {
                _listItemMap.Remove(it);
                listView1.Items.RemoveAt(i);
            }
        }
        _items.RemoveAll(x => okIds.Contains(x.ImageId));
        _thumbNextIndex = Math.Max(0, _thumbNextIndex - removedBeforeCursor);
        _totalCount = Math.Max(_items.Count, _totalCount - okIds.Count);
        UpdatePagingUi();
        UpdateFavoriteUi();

        if (_mode != ViewMode.Favorites && _items.Count > 0)
            _ = RunThumbnailPumpAsync(_viewTracker.Version, _viewTracker.Token);
    }

    private void ClearSelection()
    {
        int before = listView1.SelectedItems.Count;
        if (before == 0) return;
        listView1.SelectedItems.Clear();
        UpdateFavoriteUi();
        tsLblStatus.Text = "已取消选择";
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
        ImageQuery snapshot = _query.Clone();
        int expected = _totalCount;

        _exporting = true;
        tsLblStatus.Text = $"正在导出全部结果（约 {expected} 条）...";
        try
        {
            int count = await Task.Run(() => _csvExportService.ExportQuery(snapshot, csvPath));
            tsLblStatus.Text = $"已导出 {count} 条到 {csvPath}";
            return count;
        }
        finally
        {
            _exporting = false;
        }
    }

    private async Task<int> ExportSelectedAsync(string csvPath)
    {
        List<ImageItem> selected = GetSelectedItems();
        if (selected.Count == 0) return 0;
        return await Task.Run(() => _csvExportService.ExportItems(selected, csvPath));
    }

    private async void tsmiExportSelected_Click(object sender, EventArgs e)
    {
        if (_exporting)
        {
            tsLblStatus.Text = "正在导出，请稍候...";
            return;
        }
        List<ImageItem> selected = GetSelectedItems();
        if (selected.Count == 0)
        {
            MessageBox.Show("请先在列表中选择要导出的图片。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Title = "导出所选图片",
            Filter = "CSV 文件 (*.csv)|*.csv",
            FileName = "所选图片.csv"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        _exporting = true;
        try
        {
            int count = await ExportSelectedAsync(dlg.FileName);
            tsLblStatus.Text = $"已导出所选 {count} 条到 {dlg.FileName}";
            MessageBox.Show($"导出完成：{dlg.FileName}\n\n范围：当前选中的图片\n条数：{count}", "导出所选", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            tsLblStatus.Text = "导出失败";
            MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _exporting = false;
        }
    }

    private void tsmiExit_Click(object sender, EventArgs e) => Close();

    private async void tsmiFavorite_Click(object sender, EventArgs e) => await SetFavoriteForSelectionAsync();
    private void tsmiEditTags_Click(object sender, EventArgs e) => EditTagsForSelected();
    private async void tsmiBatchAddTag_Click(object sender, EventArgs e) => await BatchEditTagsAsync(true);
    private async void tsmiBatchRemoveTag_Click(object sender, EventArgs e) => await BatchEditTagsAsync(false);
    private void tsmiRotate_Click(object sender, EventArgs e) => RotateSelectedThumbnail();
    private async void tsmiDelete_Click(object sender, EventArgs e) => await DeleteSelectedAsync();
    private void tsmiClearSelection_Click(object sender, EventArgs e) => ClearSelection();

    private async void tsmiRefresh_Click(object sender, EventArgs e) => await ReloadCurrentViewAsync();

    private void tsmiAbout_Click(object sender, EventArgs e)
    {
        MessageBox.Show(
            "本地图片浏览器（LocalImageViewer）\n\n" +
            "《Windows开发基础》期末大作业\n" +
            "技术栈：C# / WinForms / .NET 8 / SQL Server（ADO.NET）\n\n" +
            "主要功能：\n" +
            "  · 文件夹扫描与图片索引（增量同步、递归子文件夹、IsAvailable 标记）\n" +
            "  · 异步缩略图加载与磁盘缓存\n" +
            "  · 大图预览：鼠标锚点缩放、适应窗口、实际尺寸、非破坏性旋转、全屏\n" +
            "  · 收藏、标签、浏览历史、最近文件夹（支持多选批量操作）\n" +
            "  · 文件名/格式/大小/时间/宽高/方向筛选，多字段升降序排序，CSV 导出",
            "关于",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void btnOpenFolder_Click(object sender, EventArgs e) => _ = ShowOpenFolderDialogAsync();
    private void btnPrev_Click(object sender, EventArgs e) => _ = MoveSelectionAsync(-1);
    private void btnNext_Click(object sender, EventArgs e) => _ = MoveSelectionAsync(1);
    private async void btnFavorite_Click(object sender, EventArgs e) => await SetFavoriteForSelectionAsync();
    private void btnEditTags_Click(object sender, EventArgs e) => EditTagsForSelected();
    private void btnRotate_Click(object sender, EventArgs e) => RotateSelectedThumbnail();
    private async void btnDelete_Click(object sender, EventArgs e) => await DeleteSelectedAsync();
    private async void btnLoadMore_Click(object sender, EventArgs e) => await LoadMoreAsync();

    private async void btnSettings_Click(object sender, EventArgs e)
    {
        using var dlg = new SettingsForm();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        int oldSize = _thumbSize;
        bool oldRecursive = _scanRecursive;
        LoadSettings();
        tsLblStatus.Text = "设置已保存";
        if (oldSize != _thumbSize) _rotations.Clear();
        if (oldSize != _thumbSize || oldRecursive != _scanRecursive)
            await ReloadCurrentViewAsync();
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
        numMinWidth.Value = 0;
        numMaxWidth.Value = 0;
        numMinHeight.Value = 0;
        numMaxHeight.Value = 0;
        cboOrientation.SelectedIndex = 0;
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
        int idx = listView1.FocusedItem != null ? listView1.FocusedItem.Index : GetSelectedIndex();
        if (idx >= 0) OpenPreview(idx);
    }

    private void listView1_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            int idx = listView1.FocusedItem != null ? listView1.FocusedItem.Index : GetSelectedIndex();
            if (idx >= 0) OpenPreview(idx);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Delete)
        {
            _ = DeleteSelectedAsync();
            e.Handled = true;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _scanCoordinator.CancelPending();
        _viewTracker.CancelPending();
        base.OnFormClosed(e);
    }
}
