using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Services;

namespace LocalImageViewer.Tests;

internal static class QueryTests
{
    private static readonly string[] QueryNames =
    {
        "a_small.png", "b_square.png", "c_tall.png", "d_wide.png",
        "e_flat.png", "f_tall.png", "g_square.png", "h_med.png"
    };

    private static readonly int[,] QueryDims =
    {
        { 20, 10 }, { 16, 16 }, { 10, 30 }, { 40, 20 },
        { 40, 10 }, { 12, 48 }, { 8, 8 }, { 30, 20 }
    };

    public static void Run(ImageRepository repo, ImageScanService scan, ImageQueryService queryService)
    {
        TestEnv.DeleteDir(TestEnv.QueryDir);
        for (int i = 0; i < QueryNames.Length; i++)
        {
            TestEnv.MakePng(Path.Combine(TestEnv.QueryDir, QueryNames[i]), QueryDims[i, 0], QueryDims[i, 1],
                new DateTime(2026, 1, 1).AddDays(i));
        }

        var scanResult = scan.Scan(TestEnv.QueryDir, new ScanOptions());
        TestEnv.Check("query：准备 8 张图片并入库", scanResult.AvailableCount == 8 && scanResult.InsertedCount == 8,
            $"available={scanResult.AvailableCount} inserted={scanResult.InsertedCount}");

        FilterTests(queryService, repo);
        SortTests(queryService);
        ScopeSortTests(repo, queryService);
        PagingTests(repo, scan, queryService);
    }

    private static ImageQuery BaseQuery() => new()
    {
        Scope = ImageScope.Folder,
        Folder = TestEnv.QueryDir,
        IncludeSubfolders = false
    };

    private static List<string> Names(List<ImageItem> items) =>
        items.Select(x => x.FileName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

    private static void CheckFilter(ImageQueryService svc, string name, ImageQuery query, params string[] expected)
    {
        query.Scope = ImageScope.Folder;
        query.Folder = TestEnv.QueryDir;
        query.IncludeSubfolders = false;
        int count = svc.Count(query);
        var items = svc.QueryPage(query, 0, 1000);
        var expectedNames = expected.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        bool ok = count == expected.Length && items.Count == expected.Length && Names(items).SequenceEqual(expectedNames);
        TestEnv.Check("filter：" + name, ok,
            $"count={count} items={items.Count} got=[{string.Join(",", Names(items))}] expected=[{string.Join(",", expectedNames)}]");
    }

    private static void FilterTests(ImageQueryService svc, ImageRepository repo)
    {
        CheckFilter(svc, "宽度下限 30", new ImageQuery { MinWidth = 30 }, "d_wide.png", "e_flat.png", "h_med.png");
        CheckFilter(svc, "宽度上限 20", new ImageQuery { MaxWidth = 20 }, "a_small.png", "b_square.png", "c_tall.png", "f_tall.png", "g_square.png");
        CheckFilter(svc, "宽度区间 12..20", new ImageQuery { MinWidth = 12, MaxWidth = 20 }, "a_small.png", "b_square.png", "f_tall.png");
        CheckFilter(svc, "高度下限 20", new ImageQuery { MinHeight = 20 }, "c_tall.png", "d_wide.png", "f_tall.png", "h_med.png");
        CheckFilter(svc, "高度区间 10..20", new ImageQuery { MinHeight = 10, MaxHeight = 20 }, "a_small.png", "b_square.png", "d_wide.png", "e_flat.png", "h_med.png");
        CheckFilter(svc, "横向", new ImageQuery { Orientation = ImageOrientation.Landscape }, "a_small.png", "d_wide.png", "e_flat.png", "h_med.png");
        CheckFilter(svc, "纵向", new ImageQuery { Orientation = ImageOrientation.Portrait }, "c_tall.png", "f_tall.png");
        CheckFilter(svc, "正方形", new ImageQuery { Orientation = ImageOrientation.Square }, "b_square.png", "g_square.png");
        CheckFilter(svc, "横向 + 宽度>=30", new ImageQuery { Orientation = ImageOrientation.Landscape, MinWidth = 30 }, "d_wide.png", "e_flat.png", "h_med.png");
        CheckFilter(svc, "横向 + 高度>=20 + 宽度<=35", new ImageQuery { Orientation = ImageOrientation.Landscape, MinHeight = 20, MaxWidth = 35 }, "h_med.png");
        CheckFilter(svc, "关键字 tall + 纵向", new ImageQuery { Keyword = "tall", Orientation = ImageOrientation.Portrait }, "c_tall.png", "f_tall.png");
        CheckFilter(svc, "格式 .png + 宽度>=40", new ImageQuery { Extension = ".png", MinWidth = 40 }, "d_wide.png", "e_flat.png");
        CheckFilter(svc, "修改时间自 2026-01-05", new ImageQuery { ModifiedFrom = new DateTime(2026, 1, 5) }, "e_flat.png", "f_tall.png", "g_square.png", "h_med.png");
        CheckFilter(svc, "空条件恢复全部", new ImageQuery(), QueryNames);

        var none = BaseQuery();
        none.MinWidth = 99999;
        TestEnv.Check("filter：条件无匹配时 Count 与分页一致为 0",
            svc.Count(none) == 0 && svc.QueryPage(none, 0, 100).Count == 0);

        var repoLegacy = repo.QueryPage(TestEnv.QueryDir, null, null, 0, 0, null, null, 0, 1000).Count;
        var repoLegacyFiltered = repo.CountQuery(TestEnv.QueryDir, "tall", null, 0, 0, null, null);
        TestEnv.Check("filter：兼容旧查询接口", repoLegacy == 8 && repoLegacyFiltered == 2,
            $"all={repoLegacy} tall={repoLegacyFiltered}");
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

    private static void CheckSort(ImageQueryService svc, ImageSortField field, string label,
        Func<ImageItem, IComparable> key, bool descending)
    {
        var query = BaseQuery();
        query.SortField = field;
        query.SortDirection = descending ? SortDirection.Descending : SortDirection.Ascending;
        var items = svc.QueryPage(query, 0, 1000);
        bool ok = items.Count == 8
                  && items.Select(x => x.ImageId).Distinct().Count() == 8
                  && IsSorted(items, key, descending);
        var preview = string.Join(",", items.Take(4).Select(x => x.FileName));
        TestEnv.Check("sort：" + label, ok, $"first=[{preview}]");
    }

    private static void SortTests(ImageQueryService svc)
    {
        var fields = new (ImageSortField field, Func<ImageItem, IComparable> key)[]
        {
            (ImageSortField.FileName, x => x.FileName),
            (ImageSortField.FileSize, x => x.FileSize),
            (ImageSortField.LastModified, x => x.LastModified),
            (ImageSortField.Resolution, x => (long)x.Width * x.Height),
            (ImageSortField.Width, x => x.Width),
            (ImageSortField.Height, x => x.Height)
        };
        foreach (var (field, key) in fields)
        {
            foreach (bool descending in new[] { false, true })
            {
                CheckSort(svc, field, $"{field} {(descending ? "降序" : "升序")}", key, descending);
            }
        }

        // 收藏时间字段在非收藏夹范围回退为文件名升序
        var fallback = BaseQuery();
        fallback.SortField = ImageSortField.FavoriteAddedAt;
        fallback.SortDirection = SortDirection.Descending;
        var fallbackItems = svc.QueryPage(fallback, 0, 100);
        TestEnv.Check("sort：非收藏夹范围收藏时间字段回退为文件名排序",
            fallbackItems.Count == 8 && IsSorted(fallbackItems, x => x.FileName, false));
    }

    private static void ScopeSortTests(ImageRepository repo, ImageQueryService svc)
    {
        var favRepo = new FavoriteRepository();
        var tagRepo = new TagRepository();

        // 找出 3 张用于收藏与标签的图片
        var all = svc.QueryPage(BaseQuery(), 0, 1000);
        var byName = all.ToDictionary(x => x.FileName, x => x.ImageId);
        int a = byName["a_small.png"], c = byName["c_tall.png"], d = byName["d_wide.png"];
        int f = byName["f_tall.png"];

        int baseFavCount = favRepo.GetFavoriteIds().Count;
        int favored = favRepo.SetFavoriteBatch(new[] { a, d, f }, true);
        TestEnv.Check("scope：收藏夹批量写入 3 张",
            favored == 3 && favRepo.IsFavorite(a) && favRepo.IsFavorite(d) && favRepo.IsFavorite(f)
            && favRepo.GetFavoriteIds().Count == baseFavCount + 3,
            $"base={baseFavCount} now={favRepo.GetFavoriteIds().Count}");

        var favQuery = new ImageQuery
        {
            Scope = ImageScope.Favorites,
            SortField = ImageSortField.FavoriteAddedAt,
            SortDirection = SortDirection.Descending
        };
        var favItems = svc.QueryPage(favQuery, 0, 100);
        var addedAt = new Dictionary<int, DateTime>();
        using (var conn = SqlConnectionFactory.Open())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT ImageId, AddedAt FROM dbo.Favorites;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) addedAt[reader.GetInt32(0)] = reader.GetDateTime(1);
        }
        bool favOrder = favItems.Count == baseFavCount + 3 && svc.Count(favQuery) == baseFavCount + 3
                        && favItems.All(x => x.IsFavorite);
        for (int i = 1; i < favItems.Count && favOrder; i++)
        {
            DateTime prev = addedAt[favItems[i - 1].ImageId];
            DateTime cur = addedAt[favItems[i].ImageId];
            if (prev < cur) favOrder = false;
            else if (prev == cur && favItems[i - 1].ImageId < favItems[i].ImageId) favOrder = false;
        }
        TestEnv.Check("scope：收藏夹默认按收藏时间倒序（同刻按 ImageId 倒序）", favOrder,
            $"count={favItems.Count} base={baseFavCount} order=[{string.Join(",", favItems.Select(x => x.ImageId))}]");

        var favBySize = new ImageQuery
        {
            Scope = ImageScope.Favorites,
            SortField = ImageSortField.FileSize,
            SortDirection = SortDirection.Ascending
        };
        var favSizeItems = svc.QueryPage(favBySize, 0, 100);
        TestEnv.Check("scope：收藏夹可按大小升序排序",
            favSizeItems.Count == baseFavCount + 3 && IsSorted(favSizeItems, x => x.FileSize, false),
            $"count={favSizeItems.Count} sizes=[{string.Join(",", favSizeItems.Select(x => x.FileSize))}]");

        int tagId = tagRepo.GetOrCreate("lotest_tagA");
        tagRepo.AddTagsToImages(new[] { a, c, d }, new[] { tagId });
        var tagQuery = new ImageQuery { Scope = ImageScope.Tag, TagId = tagId };
        var tagItems = svc.QueryPage(tagQuery, 0, 100);
        TestEnv.Check("scope：标签默认按文件名升序",
            svc.Count(tagQuery) == 3 && tagItems.Count == 3
            && tagItems.Select(x => x.FileName).SequenceEqual(new[] { "a_small.png", "c_tall.png", "d_wide.png" }),
            string.Join(",", tagItems.Select(x => x.FileName)));

        var tagByWidthDesc = new ImageQuery
        {
            Scope = ImageScope.Tag,
            TagId = tagId,
            SortField = ImageSortField.Width,
            SortDirection = SortDirection.Descending
        };
        var tagWidthItems = svc.QueryPage(tagByWidthDesc, 0, 100);
        TestEnv.Check("scope：标签可按宽度降序排序",
            tagWidthItems.Count == 3 && IsSorted(tagWidthItems, x => x.Width, true)
            && tagWidthItems.Select(x => x.Width).SequenceEqual(new[] { 40, 20, 10 }),
            string.Join(",", tagWidthItems.Select(x => x.Width)));

        var tagNameDesc = new ImageQuery
        {
            Scope = ImageScope.Tag,
            TagId = tagId,
            SortField = ImageSortField.FileName,
            SortDirection = SortDirection.Descending
        };
        var tagNameDescItems = svc.QueryPage(tagNameDesc, 0, 100);
        TestEnv.Check("scope：标签可按文件名降序排序",
            tagNameDescItems.Select(x => x.FileName).SequenceEqual(new[] { "d_wide.png", "c_tall.png", "a_small.png" }),
            string.Join(",", tagNameDescItems.Select(x => x.FileName)));

        favRepo.SetFavoriteBatch(new[] { a, d, f }, false);
        TestEnv.Check("scope：收藏夹批量取消收藏", !favRepo.IsFavorite(a) && !favRepo.IsFavorite(d) && !favRepo.IsFavorite(f));
    }

    private static void PagingTests(ImageRepository repo, ImageScanService scan, ImageQueryService svc)
    {
        TestEnv.DeleteDir(TestEnv.PagingDir);
        Directory.CreateDirectory(TestEnv.PagingDir);
        string template = Path.Combine(TestEnv.PagingDir, "_template.png");
        TestEnv.MakePng(template, 8, 8);
        for (int i = 1; i <= 1268; i++)
            File.Copy(template, Path.Combine(TestEnv.PagingDir, $"img_{i:0000}.png"), true);
        File.Delete(template);

        var scanResult = scan.Scan(TestEnv.PagingDir, new ScanOptions());
        TestEnv.Check("paging：1268 张测试目录批量扫描入库",
            scanResult.AvailableCount == 1268 && repo.CountQuery(TestEnv.PagingDir, null, null, 0, 0, null, null) == 1268,
            $"available={scanResult.AvailableCount} batches={scanResult.WriteBatchCount}");

        var fields = new (ImageSortField field, Func<ImageItem, IComparable> key)[]
        {
            (ImageSortField.FileName, x => x.FileName),
            (ImageSortField.FileSize, x => x.FileSize),
            (ImageSortField.LastModified, x => x.LastModified),
            (ImageSortField.Resolution, x => (long)x.Width * x.Height),
            (ImageSortField.Width, x => x.Width),
            (ImageSortField.Height, x => x.Height)
        };

        foreach (var (field, key) in fields)
        {
            foreach (var descending in new[] { false, true })
            {
                var query = new ImageQuery
                {
                    Scope = ImageScope.Folder,
                    Folder = TestEnv.PagingDir,
                    IncludeSubfolders = false,
                    SortField = field,
                    SortDirection = descending ? SortDirection.Descending : SortDirection.Ascending
                };
                int total = svc.Count(query);
                var paged = new List<ImageItem>();
                const int batch = 300;
                int offset = 0;
                while (paged.Count < 5000)
                {
                    var page = svc.QueryPage(query, offset, batch);
                    if (page.Count == 0) break;
                    paged.AddRange(page);
                    offset += page.Count;
                    if (page.Count < batch) break;
                }
                var full = svc.QueryPage(query, 0, 5000);
                bool ok = total == 1268 && paged.Count == 1268
                          && paged.Select(x => x.ImageId).Distinct().Count() == 1268
                          && paged.Select(x => x.ImageId).SequenceEqual(full.Select(x => x.ImageId))
                          && IsSorted(paged, key, descending);
                TestEnv.Check($"paging：{field} {(descending ? "降序" : "升序")} 300/页无重复无遗漏",
                    ok, $"total={total} pages={paged.Count} full={full.Count}");

                // 额外验证分页查询的 Count 与结果数一致
                if (!(total == 1268 && full.Count == 1268))
                    TestEnv.Check($"paging：{field} Count/结果数一致", false, $"total={total} full={full.Count}");
            }
        }
    }
}
