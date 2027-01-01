using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Text;
using LocalImageViewer.Data;
using LocalImageViewer.Forms;
using LocalImageViewer.Models;
using LocalImageViewer.Services;
using Microsoft.Data.SqlClient;

namespace LocalImageViewer.UiTests;

internal static class Program
{
    private static readonly string UiRoot = Path.Combine(Path.GetTempPath(), "LocalImageViewerUiTests");
    private static readonly string CsvPath = Path.Combine(Path.GetTempPath(), "LocalImageViewerUiTests_export.csv");
    private static int _pass, _fail;

    private static void Check(string name, bool ok, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}  {detail}");
    }

    private static T Get<T>(object obj, string field)
    {
        var f = obj.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) throw new InvalidOperationException("field not found: " + field);
        return (T)f.GetValue(obj);
    }

    private static Task InvokeTask(object obj, string method, params object[] args)
    {
        var m = obj.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance);
        if (m == null) throw new InvalidOperationException("method not found: " + method);
        return (Task)m.Invoke(obj, args);
    }

    private static async Task<T> InvokeTaskOf<T>(object obj, string method, params object[] args)
    {
        var m = obj.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance);
        if (m == null) throw new InvalidOperationException("method not found: " + method);
        return await (Task<T>)m.Invoke(obj, args);
    }

    private static void InvokeVoid(object obj, string method, params object[] args)
    {
        var m = obj.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance);
        if (m == null) throw new InvalidOperationException("method not found: " + method);
        m.Invoke(obj, args);
    }

    private static int TotalOf(MainForm form) => Get<int>(form, "_totalCount");

    private static async Task WaitAsync(Task task, int timeoutMs = 60000)
    {
        if (await Task.WhenAny(task, Task.Delay(timeoutMs)) != task) throw new TimeoutException("task timeout");
        await task;
    }

    private static async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs = 8000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            if (condition()) return true;
            await Task.Delay(30);
        }
        return condition();
    }

    private static void MakePng(string path, int width, int height)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using var bmp = new Bitmap(width, height);
        using (var g = Graphics.FromImage(bmp)) g.Clear(Color.FromArgb(60, 120, 180));
        bmp.Save(path, ImageFormat.Png);
    }

    private static void DeleteRowsUnder(ImageRepository repo, string folder)
    {
        var ids = repo.GetByFolderPrefix(folder).Select(x => x.ImageId).ToList();
        if (ids.Count == 0) return;
        using var conn = SqlConnectionFactory.Open();
        foreach (var chunk in Chunk(ids, 400))
        {
            using var cmd = conn.CreateCommand();
            var names = new List<string>();
            for (int i = 0; i < chunk.Count; i++)
            {
                names.Add("@p" + i);
                cmd.Parameters.AddWithValue("@p" + i, chunk[i]);
            }
            string list = string.Join(",", names);
            cmd.CommandText = $"DELETE FROM dbo.ImageTags WHERE ImageId IN ({list}); DELETE FROM dbo.Favorites WHERE ImageId IN ({list}); DELETE FROM dbo.ImageIndex WHERE ImageId IN ({list});";
            cmd.ExecuteNonQuery();
        }
    }

    private static IEnumerable<List<int>> Chunk(List<int> list, int size)
    {
        for (int i = 0; i < list.Count; i += size) yield return list.GetRange(i, Math.Min(size, list.Count - i));
    }

    private static bool IsSorted(List<ImageItem> items, Func<ImageItem, IComparable> key, bool descending)
    {
        for (int i = 1; i < items.Count; i++)
        {
            int cmp = key(items[i - 1]).CompareTo(key(items[i]));
            if (!descending && cmp > 0) return false;
            if (descending && cmp < 0) return false;
            if (cmp == 0)
            {
                if (!descending && items[i - 1].ImageId > items[i].ImageId) return false;
                if (descending && items[i - 1].ImageId < items[i].ImageId) return false;
            }
        }
        return true;
    }

    [STAThread]
    private static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Application.EnableVisualStyles();

        string connection = Environment.GetEnvironmentVariable("LOCALIMAGEVIEWER_CONNECTION");
        if (!string.IsNullOrWhiteSpace(connection))
            SqlConnectionFactory.ConnectionString = connection;

        var repo = new ImageRepository();
        var settings = new SettingsRepository();
        DeleteRowsUnder(repo, UiRoot);
        DeleteTestTags();
        DeleteTest("IncludeSubfolders");
        DeleteRecentTestFolders();
        try { if (File.Exists(CsvPath)) File.Delete(CsvPath); } catch { }
        try { if (Directory.Exists(UiRoot)) Directory.Delete(UiRoot, true); } catch { }

        string origReopen = settings.Get("ReopenLastFolder", "0");
        bool hadIncludeSubfolders = Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.AppSettings WHERE SettingKey = N'IncludeSubfolders';")) > 0;
        string origInclude = settings.Get("IncludeSubfolders", "0");
        settings.Set("ReopenLastFolder", "0");
        settings.Set("IncludeSubfolders", "0");

        string[] topNames = { "a_small.png", "b_square.png", "c_tall.png", "d_wide.png", "e_flat.png", "f_tall.png" };
        int[,] dims = { { 20, 10 }, { 16, 16 }, { 10, 30 }, { 40, 20 }, { 40, 10 }, { 12, 48 } };
        for (int i = 0; i < topNames.Length; i++) MakePng(Path.Combine(UiRoot, topNames[i]), dims[i, 0], dims[i, 1]);
        MakePng(Path.Combine(UiRoot, "sub", "n1.png"), 30, 30);

        var runner = new Form
        {
            ShowInTaskbar = false,
            FormBorderStyle = FormBorderStyle.FixedSingle,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-20000, -20000),
            Size = new Size(1, 1),
            Opacity = 0
        };

        runner.Shown += async (_, _) =>
        {
            try
            {
                using var form = new MainForm();
                form.Show();
                try
                {
                    await Task.Delay(300);
                    await TestFilterSortUi(form, repo);
                    await TestModeUi(form, repo);
                    TestFavoriteNavTreeUi(form, repo);
                    await TestMultiSelectAndBatch(form, repo);
                    await TestExportSelected(form, repo);
                    await TestBatchTagViewSwitchUi(form, repo);
                    await TestThumbnailDeleteUi(form, repo);
                    await TestRecursiveSetting(form, repo);
                }
                finally
                {
                    form.Close();
                    await Task.Delay(200);
                }
            }
            catch (Exception ex)
            {
                _fail++;
                Console.WriteLine("FATAL  " + ex);
            }
            finally
            {
                DeleteRowsUnder(repo, UiRoot);
                DeleteTestTags();
                DeleteRecentTestFolders();
                settings.Set("ReopenLastFolder", origReopen);
                if (hadIncludeSubfolders) settings.Set("IncludeSubfolders", origInclude);
                else DeleteTest("IncludeSubfolders");
                try { if (File.Exists(CsvPath)) File.Delete(CsvPath); } catch { }
                try { if (Directory.Exists(UiRoot)) Directory.Delete(UiRoot, true); } catch { }
                runner.Close();
            }
        };

        Application.Run(runner);
        Console.WriteLine($"\n== 汇总：PASS {_pass} / FAIL {_fail} ==");
        return _fail == 0 ? 0 : 1;
    }

    private static object Scalar(string sql)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    private static void DeleteTest(string key)
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM dbo.AppSettings WHERE SettingKey = @k;";
        cmd.Parameters.AddWithValue("@k", key);
        cmd.ExecuteNonQuery();
    }

    private static void DeleteRecentTestFolders()
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"DELETE FROM dbo.RecentFolders WHERE FolderPath LIKE N'%LocalImageViewerUiTests%';";
        cmd.ExecuteNonQuery();
    }

    private static void DeleteTestTags()
    {
        using var conn = SqlConnectionFactory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"DELETE FROM dbo.ImageTags WHERE TagId IN (SELECT TagId FROM dbo.Tags WHERE TagName LIKE N'ui_next15%');
DELETE FROM dbo.Tags WHERE TagName LIKE N'ui_next15%';";
        cmd.ExecuteNonQuery();
    }

    private static void SetField(object obj, string field, object value)
    {
        var f = obj.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null) throw new InvalidOperationException("field not found: " + field);
        f.SetValue(obj, value);
    }

    private static async Task<bool> WaitTaskSafe(Task task, int timeoutMs)
    {
        if (await Task.WhenAny(task, Task.Delay(timeoutMs)) != task) return false;
        try
        {
            await task;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task TestFilterSortUi(MainForm form, ImageRepository repo)
    {
        await WaitAsync(InvokeTask(form, "OpenFolderAsync", UiRoot));
        await Task.Delay(300);

        var items = Get<List<ImageItem>>(form, "_items");
        int total = TotalOf(form);
        var txtSearch = Get<TextBox>(form, "txtSearch");
        var lblStatus = Get<ToolStripStatusLabel>(form, "tsLblStatus");
        Check("ui：默认打开文件夹加载 6 张（不含子目录）",
            total == 6 && items.Count == 6 && items.Select(x => x.FileName).SequenceEqual(new[]
            {
                "a_small.png", "b_square.png", "c_tall.png", "d_wide.png", "e_flat.png", "f_tall.png"
            }),
            $"total={total} names={string.Join(",", items.Select(x => x.FileName))}");
        Check("ui：文件夹视图筛选控件与排序控件可用", txtSearch.Enabled && Get<ComboBox>(form, "cboSortField").Enabled);

        // 宽度>=24 且 横向
        Get<NumericUpDown>(form, "numMinWidth").Value = 24;
        Get<ComboBox>(form, "cboOrientation").SelectedIndex = 1;
        await WaitAsync(InvokeTask(form, "ApplyFilterAsync"));
        await Task.Delay(100);
        items = Get<List<ImageItem>>(form, "_items");
        Check("ui：宽度/方向组合筛选生效且状态显示筛选结果",
            TotalOf(form) == 2
            && items.Select(x => x.FileName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).SequenceEqual(new[] { "d_wide.png", "e_flat.png" })
            && lblStatus.Text.Contains("筛选结果 2 张"),
            $"total={TotalOf(form)} status={lblStatus.Text}");

        // 排序：文件大小升序 → 降序（自动重载并重置分页）
        var cboSort = Get<ComboBox>(form, "cboSortField");
        var cboDir = Get<ComboBox>(form, "cboSortDirection");
        cboSort.SelectedIndex = 1; // 文件大小
        bool ascLoaded = await WaitUntil(() =>
        {
            var q = Get<ImageQuery>(form, "_query");
            var cur = Get<List<ImageItem>>(form, "_items");
            return q.SortField == ImageSortField.FileSize && q.SortDirection == SortDirection.Ascending
                   && cur.Count == 2 && IsSorted(cur, x => x.FileSize, false);
        });
        items = Get<List<ImageItem>>(form, "_items");
        Check("ui：切换排序字段立即按新排序重载", ascLoaded && items.Count == 2,
            $"order={string.Join(",", items.Select(x => x.FileSize))}");

        cboDir.SelectedIndex = 1; // 降序
        bool descLoaded = await WaitUntil(() =>
        {
            var q = Get<ImageQuery>(form, "_query");
            var cur = Get<List<ImageItem>>(form, "_items");
            return q.SortDirection == SortDirection.Descending && cur.Count == 2 && IsSorted(cur, x => x.FileSize, true);
        });
        items = Get<List<ImageItem>>(form, "_items");
        Check("ui：切换升降序立即按新方向重载", descLoaded,
            $"order={string.Join(",", items.Select(x => x.FileSize))}");

        // 文件夹视图选“收藏时间”应回退为文件名升序
        cboSort.SelectedIndex = 6;
        bool fallbackOk = await WaitUntil(() =>
        {
            var q = Get<ImageQuery>(form, "_query");
            return cboSort.SelectedIndex == 0 && cboDir.SelectedIndex == 0
                   && q.SortField == ImageSortField.FileName && q.SortDirection == SortDirection.Ascending;
        });
        Check("ui：非收藏夹视图选择收藏时间回退为文件名升序", fallbackOk,
            $"idx={cboSort.SelectedIndex} dir={cboDir.SelectedIndex}");

        // 清除条件恢复 6 张
        InvokeVoid(form, "btnClearFilter_Click", form, EventArgs.Empty);
        bool cleared = await WaitUntil(() =>
            TotalOf(form) == 6 && Get<List<ImageItem>>(form, "_items").Count == 6);
        Check("ui：清除筛选条件恢复全部 6 张",
            cleared && Get<NumericUpDown>(form, "numMinWidth").Value == 0 && Get<ComboBox>(form, "cboOrientation").SelectedIndex == 0,
            $"total={TotalOf(form)}");
    }

    private static async Task TestModeUi(MainForm form, ImageRepository repo)
    {
        await WaitAsync(InvokeTask(form, "LoadFavoritesAsync"));
        await Task.Delay(150);
        var cboSort = Get<ComboBox>(form, "cboSortField");
        var cboDir = Get<ComboBox>(form, "cboSortDirection");
        var txtSearch = Get<TextBox>(form, "txtSearch");
        var numMinWidth = Get<NumericUpDown>(form, "numMinWidth");
        var btnApply = Get<Button>(form, "btnApplyFilter");
        var q = Get<ImageQuery>(form, "_query");
        Check("ui：收藏夹视图禁用筛选控件并默认收藏时间倒序",
            !txtSearch.Enabled && !numMinWidth.Enabled && !btnApply.Enabled
            && cboSort.Enabled && cboSort.SelectedIndex == 6 && cboDir.SelectedIndex == 1
            && q.Scope == ImageScope.Favorites && q.SortField == ImageSortField.FavoriteAddedAt
            && TotalOf(form) == repo.CountFavorites(),
            $"scope={q.Scope} sort={q.SortField}/{q.SortDirection} total={TotalOf(form)}");

        var tagRepo = new TagRepository();
        var tag = tagRepo.GetAll().FirstOrDefault();
        if (tag != null)
        {
            // 从收藏夹默认排序（收藏时间）进入标签：不适用的收藏时间回退为文件名升序
            await WaitAsync(InvokeTask(form, "LoadFavoritesAsync"));
            await Task.Delay(120);
            await WaitAsync(InvokeTask(form, "LoadTagAsync", tag));
            await Task.Delay(120);
            var tq = Get<ImageQuery>(form, "_query");
            Check("ui：标签视图禁用筛选并将收藏时间回退为文件名排序",
                !txtSearch.Enabled && !btnApply.Enabled
                && cboSort.SelectedIndex == 0 && cboDir.SelectedIndex == 0
                && tq.Scope == ImageScope.Tag && tq.SortField == ImageSortField.FileName
                && TotalOf(form) == repo.CountByTag(tag.TagId),
                $"scope={tq.Scope} sort={tq.SortField}/{tq.SortDirection} total={TotalOf(form)}");
        }
        else
        {
            Check("ui：标签视图（缺少测试标签跳过）", true, "skip");
        }

        // 收藏夹内切换排序仍可用；进入标签时保留对图片字段有效的排序
        await WaitAsync(InvokeTask(form, "LoadFavoritesAsync"));
        await Task.Delay(120);
        cboSort.SelectedIndex = 2; // 修改时间
        bool favSortReload = await WaitUntil(() =>
        {
            var cur = Get<ImageQuery>(form, "_query");
            return cur.Scope == ImageScope.Favorites && cur.SortField == ImageSortField.LastModified;
        });
        var favQ = Get<ImageQuery>(form, "_query");
        Check("ui：收藏夹视图可切换其他排序字段", favSortReload,
            $"sort={favQ.SortField}");        if (tag != null)
        {
            await WaitAsync(InvokeTask(form, "LoadTagAsync", tag));
            await Task.Delay(120);
            var tq2 = Get<ImageQuery>(form, "_query");
            Check("ui：标签视图保留适用的图片字段排序",
                tq2.Scope == ImageScope.Tag && tq2.SortField == ImageSortField.LastModified
                && tq2.SortDirection == SortDirection.Descending && !txtSearch.Enabled,
                $"sort={tq2.SortField}/{tq2.SortDirection}");
        }
    }

    private static async Task TestMultiSelectAndBatch(MainForm form, ImageRepository repo)
    {
        await WaitAsync(InvokeTask(form, "OpenFolderAsync", UiRoot));
        await Task.Delay(250);

        var lv = Get<ListView>(form, "listView1");
        var lblSel = Get<ToolStripStatusLabel>(form, "tsLblSelection");
        var lblStatus = Get<ToolStripStatusLabel>(form, "tsLblStatus");
        var btnFav = Get<ToolStripButton>(form, "btnFavorite");
        var items = Get<List<ImageItem>>(form, "_items");
        var favRepo = new FavoriteRepository();

        bool multi = lv.MultiSelect;
        for (int i = 0; i < 3; i++) lv.Items[i].Selected = true;
        bool selUi = multi && lv.SelectedItems.Count == 3 && lblSel.Text == "已选 3 张" && btnFav.Text == "☆ 收藏 (3)";
        Check("ui：多选显示选中数量与批量收藏按钮", selUi,
            $"multi={multi} sel={lv.SelectedItems.Count} label={lblSel.Text} btn={btnFav.Text}");

        await WaitAsync(InvokeTask(form, "SetFavoriteForSelectionAsync"));
        await Task.Delay(100);
        bool batchFav = items.Take(3).All(x => x.IsFavorite)
                        && items.Take(3).All(x => favRepo.IsFavorite(x.ImageId))
                        && btnFav.Text == "★ 取消收藏 (3)"
                        && lblStatus.Text.Contains("已收藏 3 张");
        Check("ui：批量收藏所选 3 张写入数据库并刷新状态", batchFav,
            "btn=" + btnFav.Text + " status=" + lblStatus.Text);

        // 混合状态：3 张已收藏 + 1 张未收藏 → 全部收藏
        lv.Items[3].Selected = true;
        bool mixedUi = lv.SelectedItems.Count == 4 && btnFav.Text == "☆ 收藏 (4)";
        Check("ui：混合收藏状态选择显示为收藏操作", mixedUi, $"btn={btnFav.Text}");
        await WaitAsync(InvokeTask(form, "SetFavoriteForSelectionAsync"));
        await Task.Delay(100);
        bool mixedSet = items.Take(4).All(x => x.IsFavorite) && items.Take(4).All(x => favRepo.IsFavorite(x.ImageId))
                        && btnFav.Text == "★ 取消收藏 (4)";
        Check("ui：混合状态批量收藏后全部为已收藏", mixedSet, $"btn={btnFav.Text}");

        await WaitAsync(InvokeTask(form, "SetFavoriteForSelectionAsync"));
        await Task.Delay(100);
        bool unset = items.Take(4).All(x => !x.IsFavorite && !favRepo.IsFavorite(x.ImageId))
                     && btnFav.Text == "☆ 收藏 (4)";
        Check("ui：全已收藏时批量取消收藏", unset, $"btn={btnFav.Text}");

        InvokeVoid(form, "ClearSelection");
        await Task.Delay(80);
        Check("ui：取消选择清除选中状态与计数",
            lv.SelectedItems.Count == 0 && lblSel.Text == "已选 0 张" && btnFav.Text == "☆ 收藏",
            $"sel={lv.SelectedItems.Count} label={lblSel.Text} btn={btnFav.Text}");

        bool menuOk = Get<ToolStripMenuItem>(form, "tsmiBatchAddTag") != null
                      && Get<ToolStripMenuItem>(form, "tsmiBatchRemoveTag") != null
                      && Get<ToolStripMenuItem>(form, "tsmiExportSelected") != null
                      && Get<ToolStripMenuItem>(form, "tsmiClearSelection") != null;
        Check("ui：菜单提供批量添加/移除标签、导出所选、取消选择", menuOk);
    }

    private static async Task TestExportSelected(MainForm form, ImageRepository repo)
    {
        var cboSort = Get<ComboBox>(form, "cboSortField");
        var cboDir = Get<ComboBox>(form, "cboSortDirection");
        cboSort.SelectedIndex = 0;
        cboDir.SelectedIndex = 0;
        await WaitUntil(() =>
        {
            var q = Get<ImageQuery>(form, "_query");
            return q.SortField == ImageSortField.FileName && q.SortDirection == SortDirection.Ascending;
        });
        await Task.Delay(100);

        var lv = Get<ListView>(form, "listView1");
        lv.SelectedItems.Clear();
        await Task.Delay(50);
        lv.Items[0].Selected = true;
        lv.Items[1].Selected = true;
        await Task.Delay(80);

        int count = await InvokeTaskOf<int>(form, "ExportSelectedAsync", CsvPath);
        string csv = File.Exists(CsvPath) ? File.ReadAllText(CsvPath, Encoding.UTF8) : "";
        string[] lines = csv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        bool ok = count == 2 && lines.Length == 3
                  && csv.Contains("a_small.png") && csv.Contains("b_square.png")
                  && !csv.Contains("c_tall.png") && !File.Exists(CsvPath + ".tmp");
        Check("ui：导出所选仅包含选中图片", ok, $"count={count} lines={lines.Length} first={(lines.Length > 1 ? lines[1] : "-")}");
    }

    private static async Task TestRecursiveSetting(MainForm form, ImageRepository repo)
    {
        var settings = new SettingsRepository();
        settings.Set("IncludeSubfolders", "1");
        InvokeVoid(form, "LoadSettings");
        bool flag = Get<bool>(form, "_scanRecursive");
        Check("ui：设置项 IncludeSubfolders 被读取为递归扫描开关", flag);

        await WaitAsync(InvokeTask(form, "OpenFolderAsync", UiRoot));
        await Task.Delay(250);
        var lblStatus = Get<ToolStripStatusLabel>(form, "tsLblStatus");
        var q = Get<ImageQuery>(form, "_query");
        Check("ui：开启递归后索引子目录图片并标注含子文件夹",
            TotalOf(form) == 7 && q.IncludeSubfolders
            && lblStatus.Text.Contains("含子文件夹"),
            $"total={TotalOf(form)} status={lblStatus.Text}");
        var names = Get<List<ImageItem>>(form, "_items").Select(x => x.FileName).ToList();
        Check("ui：子目录图片出现在递归视图", names.Contains("n1.png"), string.Join(",", names));

        settings.Set("IncludeSubfolders", "0");
        InvokeVoid(form, "LoadSettings");
        await WaitAsync(InvokeTask(form, "OpenFolderAsync", UiRoot));
        await Task.Delay(250);
        var q2 = Get<ImageQuery>(form, "_query");
        Check("ui：关闭递归后仅当前文件夹视图只显示 6 张",
            TotalOf(form) == 6 && !q2.IncludeSubfolders,
            $"total={TotalOf(form)} recursive={q2.IncludeSubfolders}");
    }

    private static void TestFavoriteNavTreeUi(MainForm form, ImageRepository repo)
    {
        InvokeVoid(form, "RefreshNavTree");
        var tree = Get<TreeView>(form, "treeViewNav");
        TreeNode favNode = null;
        foreach (TreeNode n in tree.Nodes)
        {
            if (n.Tag is string key && key == "favorites-root") favNode = n;
        }
        int favCount = repo.CountFavorites();
        Check("ui：#16 收藏夹导航树仅保留根节点并显示准确数量",
            favNode != null && favNode.Nodes.Count == 0
            && favNode.Text == $"收藏夹 ({favCount})"
            && tree.Nodes.Count >= 4,
            $"node={(favNode == null ? "null" : favNode.Text)} children={(favNode == null ? -1 : favNode.Nodes.Count)} count={favCount} roots={tree.Nodes.Count}");
    }

    private static async Task TestBatchTagViewSwitchUi(MainForm form, ImageRepository repo)
    {
        await WaitAsync(InvokeTask(form, "OpenFolderAsync", UiRoot));
        await Task.Delay(250);
        var lv = Get<ListView>(form, "listView1");
        var lblStatus = Get<ToolStripStatusLabel>(form, "tsLblStatus");
        var tagRepo = new TagRepository();

        int tagsBefore = Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Tags;"));
        lv.SelectedItems.Clear();
        await Task.Delay(50);
        lv.Items[0].Selected = true;
        await Task.Delay(60);

        // 添加：读取标签期间锁住 Tags 表，确认操作阻塞后再切换视图
        using (var lockConn = SqlConnectionFactory.Open())
        using (var tx = lockConn.BeginTransaction())
        {
            using (var cmd = lockConn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT COUNT(*) FROM dbo.Tags WITH (TABLOCKX, HOLDLOCK);";
                cmd.ExecuteScalar();
            }

            Task addTask = InvokeTask(form, "BatchEditTagsAsync", true);
            await Task.Delay(250);
            bool blocked = !addTask.IsCompleted;
            await WaitAsync(InvokeTask(form, "LoadFavoritesAsync"));
            await Task.Delay(120);
            bool switched = Get<ImageQuery>(form, "_query").Scope == ImageScope.Favorites;
            tx.Rollback();

            bool finished = await WaitTaskSafe(addTask, 8000);
            int tagsAfter = Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Tags;"));
            Check("ui：#15 批量添加标签异步读取期间切换视图取消旧操作",
                blocked && switched && finished && tagsAfter == tagsBefore
                && lblStatus.Text.Contains("已取消批量标签操作"),
                $"blocked={blocked} switched={switched} finished={finished} tags={tagsBefore}->{tagsAfter} status={lblStatus.Text}");
        }

        // 移除：先给测试图片关联一个测试标签
        await WaitAsync(InvokeTask(form, "OpenFolderAsync", UiRoot));
        await Task.Delay(250);
        var items = Get<List<ImageItem>>(form, "_items");
        var target = items.First(x => x.FileName == "a_small.png");
        int tagId = tagRepo.GetOrCreate("ui_next15_tag");
        tagRepo.SetImageTags(target.ImageId, new List<int> { tagId });

        lv.SelectedItems.Clear();
        await Task.Delay(50);
        foreach (ListViewItem lvItem in lv.Items)
        {
            if (lvItem.Tag is ImageItem it && it.ImageId == target.ImageId) lvItem.Selected = true;
        }
        await Task.Delay(60);

        using (var lockConn = SqlConnectionFactory.Open())
        using (var tx = lockConn.BeginTransaction())
        {
            using (var cmd = lockConn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT COUNT(*) FROM dbo.Tags WITH (TABLOCKX, HOLDLOCK);";
                cmd.ExecuteScalar();
            }

            Task removeTask = InvokeTask(form, "BatchEditTagsAsync", false);
            await Task.Delay(250);
            bool blocked = !removeTask.IsCompleted;
            await WaitAsync(InvokeTask(form, "LoadTagAsync", new Tag { TagId = tagId, TagName = "ui_next15_tag" }));
            await Task.Delay(120);
            bool switched = Get<ImageQuery>(form, "_query").Scope == ImageScope.Tag;
            tx.Rollback();

            bool finished = await WaitTaskSafe(removeTask, 8000);
            bool stillTagged = tagRepo.GetForImage(target.ImageId).Any(t => t.TagId == tagId);
            Check("ui：#15 批量移除标签异步读取期间切换视图取消旧操作",
                blocked && switched && finished && stillTagged
                && lblStatus.Text.Contains("已取消批量标签操作"),
                $"blocked={blocked} switched={switched} finished={finished} stillTagged={stillTagged} status={lblStatus.Text}");
        }
    }

    private static readonly Dictionary<string, Color> ThumbColors = new()
    {
        ["a_small.png"] = Color.FromArgb(255, 0, 0),
        ["b_square.png"] = Color.FromArgb(0, 255, 0),
        ["c_tall.png"] = Color.FromArgb(0, 0, 255),
        ["d_wide.png"] = Color.FromArgb(255, 255, 0),
        ["e_flat.png"] = Color.FromArgb(255, 0, 255),
        ["f_tall.png"] = Color.FromArgb(0, 255, 255)
    };

    private sealed class FakeThumbnailService : ThumbnailService
    {
        public Func<ImageItem, CancellationToken, Task<Bitmap>> Handler { get; set; }

        public override Task<Bitmap> GetThumbnailAsync(ImageItem item, int thumbSize, CancellationToken ct)
        {
            return Handler(item, ct);
        }
    }

    private static Bitmap MakeSolid(Color color)
    {
        var bmp = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bmp)) g.Clear(color);
        return bmp;
    }

    private static bool ThumbMatches(ImageList images, ListViewItem lv, Color expected)
    {
        if (lv.ImageIndex < 0 || lv.ImageIndex >= images.Images.Count) return false;
        if (!(images.Images[lv.ImageIndex] is Bitmap bmp)) return false;
        Color c = bmp.GetPixel(bmp.Width / 2, bmp.Height / 2);
        return Math.Abs(c.R - expected.R) <= 3
               && Math.Abs(c.G - expected.G) <= 3
               && Math.Abs(c.B - expected.B) <= 3;
    }

    private static async Task TestThumbnailDeleteUi(MainForm form, ImageRepository repo)
    {
        await WaitAsync(InvokeTask(form, "OpenFolderAsync", UiRoot));
        bool idle = await WaitUntil(() =>
        {
            var cur = Get<List<ImageItem>>(form, "_items");
            return Get<int>(form, "_pumpRunningVersion") == 0 && Get<int>(form, "_thumbNextIndex") >= cur.Count;
        }, 10000);

        var lv = Get<ListView>(form, "listView1");
        var imageList = Get<ImageList>(form, "imageList1");
        var tracker = Get<RequestTracker>(form, "_viewTracker");
        var items = Get<List<ImageItem>>(form, "_items");

        // 场景 1：缩略图正在加载 c_tall 时删除它前面的 a_small
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fake = new FakeThumbnailService
        {
            Handler = async (item, ct) =>
            {
                if (item.FileName == "c_tall.png")
                {
                    started.TrySetResult(true);
                    await release.Task;
                }
                return MakeSolid(ThumbColors[item.FileName]);
            }
        };
        SetField(form, "_thumbService", fake);
        SetField(form, "_thumbNextIndex", 0);
        Task pump = InvokeTask(form, "RunThumbnailPumpAsync", tracker.Version, tracker.Token);
        bool blockedAtC = await Task.WhenAny(started.Task, Task.Delay(5000)) == started.Task;

        var itemA = items.First(x => x.FileName == "a_small.png");
        InvokeVoid(form, "ApplyDeletedItems", new HashSet<int> { itemA.ImageId });
        release.TrySetResult(true);
        bool pumpDone = await WaitTaskSafe(pump, 10000);
        await Task.Delay(120);

        var remaining = Get<List<ImageItem>>(form, "_items");
        bool ok1 = remaining.Count == 5 && lv.Items.Count == 5 && remaining.All(x => x.FileName != "a_small.png");
        var detail1 = new List<string>();
        foreach (ListViewItem lvItem in lv.Items)
        {
            var it = (ImageItem)lvItem.Tag;
            bool match = ThumbMatches(imageList, lvItem, ThumbColors[it.FileName]);
            if (!match) ok1 = false;
            detail1.Add($"{it.FileName}:{lvItem.ImageIndex}={(match ? "ok" : "bad")}");
        }
        Check("ui：#13 缩略图加载期间删除前序图片不发生缩略图错位",
            idle && blockedAtC && pumpDone && ok1,
            $"idle={idle} blocked={blockedAtC} done={pumpDone} {string.Join(" ", detail1)}");

        // 场景 2：缩略图正在加载 b_square 时删除它自身
        var started2 = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release2 = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        fake.Handler = async (item, ct) =>
        {
            if (item.FileName == "b_square.png")
            {
                started2.TrySetResult(true);
                await release2.Task;
            }
            return MakeSolid(ThumbColors[item.FileName]);
        };
        SetField(form, "_thumbNextIndex", 0);
        Task pump2 = InvokeTask(form, "RunThumbnailPumpAsync", tracker.Version, tracker.Token);
        bool blockedAtB = await Task.WhenAny(started2.Task, Task.Delay(5000)) == started2.Task;

        var itemB = remaining.First(x => x.FileName == "b_square.png");
        InvokeVoid(form, "ApplyDeletedItems", new HashSet<int> { itemB.ImageId });
        release2.TrySetResult(true);
        bool pumpDone2 = await WaitTaskSafe(pump2, 10000);
        await Task.Delay(120);

        var remaining2 = Get<List<ImageItem>>(form, "_items");
        bool ok2 = remaining2.Count == 4 && lv.Items.Count == 4 && remaining2.All(x => x.FileName != "b_square.png");
        var detail2 = new List<string>();
        foreach (ListViewItem lvItem in lv.Items)
        {
            var it = (ImageItem)lvItem.Tag;
            bool match = ThumbMatches(imageList, lvItem, ThumbColors[it.FileName]);
            if (!match) ok2 = false;
            detail2.Add($"{it.FileName}:{lvItem.ImageIndex}={(match ? "ok" : "bad")}");
        }
        Check("ui：#13 缩略图加载期间删除正在加载的图片不发生串位",
            blockedAtB && pumpDone2 && ok2,
            $"blocked={blockedAtB} done={pumpDone2} {string.Join(" ", detail2)}");

        SetField(form, "_thumbService", new ThumbnailService());
    }
}
