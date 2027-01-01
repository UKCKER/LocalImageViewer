using LocalImageViewer.Data;
using LocalImageViewer.Models;
using LocalImageViewer.Services;

namespace LocalImageViewer.Tests;

internal static class BatchTests
{
    private sealed class FakeFileOps : FileOperationService
    {
        public List<string> Deleted { get; } = new();
        public string FailFileName { get; set; }

        public override void DeleteToRecycleBin(string filePath)
        {
            if (string.Equals(Path.GetFileName(filePath), FailFileName, StringComparison.OrdinalIgnoreCase))
                throw new IOException("模拟文件被占用");
            Deleted.Add(filePath);
        }
    }

    public static void Run(ImageRepository repo, ImageScanService scan)
    {
        string root = TestEnv.BatchDir;
        TestEnv.DeleteDir(root);
        for (int i = 1; i <= 5; i++) TestEnv.MakePng(Path.Combine(root, $"b{i}.png"), 16 + i * 4, 12 + i * 2);
        scan.Scan(root, new ScanOptions());

        var rows = repo.GetByFolderPrefix(root).OrderBy(x => x.FileName, StringComparer.OrdinalIgnoreCase).ToList();
        TestEnv.Check("batch：准备 5 张图片", rows.Count == 5 && rows.All(x => x.IsAvailable));
        var ids = rows.Select(x => x.ImageId).ToList();

        var favRepo = new FavoriteRepository();
        var tagRepo = new TagRepository();
        var fileOps = new FakeFileOps();
        var svc = new BatchOperationService(favRepo, tagRepo, repo, fileOps);

        // 收藏：混合状态 → 全部收藏 / 全部取消
        favRepo.SetFavorite(ids[0], true);
        bool mixedBefore = favRepo.IsFavorite(ids[0]) && !favRepo.IsFavorite(ids[1]);
        var favAll = svc.SetFavorite(ids, true);
        bool allFav = ids.All(favRepo.IsFavorite);
        TestEnv.Check("batch：混合收藏选择执行收藏后全部为已收藏",
            mixedBefore && favAll.Succeeded == 5 && favAll.Failed == 0 && allFav,
            $"succeeded={favAll.Succeeded} failed={favAll.Failed}");
        var unfavAll = svc.SetFavorite(ids, false);
        TestEnv.Check("batch：批量取消收藏后全部未收藏",
            unfavAll.Succeeded == 5 && ids.All(id => !favRepo.IsFavorite(id)));
        var empty = svc.SetFavorite(Array.Empty<int>(), true);
        TestEnv.Check("batch：空选择不执行操作", empty.Succeeded == 0 && empty.Failed == 0);

        // 标签：批量添加 / 去重 / 移除
        int tagA = tagRepo.GetOrCreate("lotest_batchA");
        int tagB = tagRepo.GetOrCreate("lotest_batchB");
        var addRes = svc.AddTags(ids.Take(3), new[] { tagA, tagB });
        bool addOk = addRes.Succeeded == 3 && addRes.Failed == 0;
        for (int i = 0; i < 3; i++)
            addOk &= tagRepo.GetForImage(ids[i]).Select(t => t.TagId).OrderBy(x => x).SequenceEqual(new[] { tagA, tagB }.OrderBy(x => x));
        for (int i = 3; i < 5; i++)
            addOk &= tagRepo.GetForImage(ids[i]).Count == 0;
        TestEnv.Check("batch：一次为多张图片添加多个标签", addOk, $"succeeded={addRes.Succeeded}");

        var addDup = svc.AddTags(new[] { ids[0] }, new[] { tagA });
        int tagARows = TestEnv.ScalarInt("SELECT COUNT(*) FROM dbo.ImageTags WHERE TagId = @t", ("@t", tagA));
        TestEnv.Check("batch：重复添加标签不产生重复关联", addDup.Succeeded == 1 && tagARows == 3, $"rows={tagARows}");

        var removeRes = svc.RemoveTags(ids.Take(2), new[] { tagA });
        bool removeOk = removeRes.Succeeded == 2
                        && tagRepo.GetForImage(ids[0]).Select(t => t.TagId).SequenceEqual(new[] { tagB })
                        && tagRepo.GetForImage(ids[1]).Select(t => t.TagId).SequenceEqual(new[] { tagB })
                        && tagRepo.GetForImage(ids[2]).Select(t => t.TagId).Count() == 2;
        TestEnv.Check("batch：批量移除指定标签仅影响所选图片", removeOk, $"succeeded={removeRes.Succeeded}");

        // 事务回滚：包含非法 ImageId，关联数据不得部分写入
        int tagC = tagRepo.GetOrCreate("lotest_batchC");
        var failTag = svc.AddTags(new[] { ids[4], 999999999 }, new[] { tagC });
        int tagCRows = TestEnv.ScalarInt("SELECT COUNT(*) FROM dbo.ImageTags WHERE TagId = @t", ("@t", tagC));
        bool rollbackOk = failTag.Succeeded == 0 && failTag.Failed == 2 && failTag.Errors.Count > 0 && tagCRows == 0;
        TestEnv.Check("batch：标签关联事务在异常时整体回滚", rollbackOk,
            $"succeeded={failTag.Succeeded} failed={failTag.Failed} rows={tagCRows} err={(failTag.Errors.Count > 0 ? failTag.Errors[0] : "-")}");

        // 删除：部分失败时返回成功/失败数量与错误信息
        fileOps.FailFileName = "b3.png";
        var deleteRes = svc.DeleteToRecycleBin(rows);
        bool deleteOk = deleteRes.Succeeded == 4 && deleteRes.Failed == 1
                        && deleteRes.Errors.Count == 1 && deleteRes.Errors[0].Contains("b3.png")
                        && fileOps.Deleted.Count == 4
                        && !repo.GetById(ids[0]).IsAvailable && !repo.GetById(ids[1]).IsAvailable
                        && repo.GetById(ids[2]).IsAvailable
                        && !repo.GetById(ids[3]).IsAvailable && !repo.GetById(ids[4]).IsAvailable;
        TestEnv.Check("batch：批量删除部分失败时正确计数并标记可用状态", deleteOk,
            $"succeeded={deleteRes.Succeeded} failed={deleteRes.Failed} error={(deleteRes.Errors.Count > 0 ? deleteRes.Errors[0] : "-")}");
    }
}
