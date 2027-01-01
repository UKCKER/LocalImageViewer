using System.Diagnostics;
using System.Reflection;
using LocalImageViewer.Forms;
using LocalImageViewer.Models;
using LocalImageViewer.Services;

namespace LocalImageViewer.Tests;

internal static class ArchitectureTests
{
    public static void Run(LocalImageViewer.Data.ImageRepository repo)
    {
        var svcAsm = typeof(ImageScanService).Assembly;
        var controlTypes = new List<string>();
        foreach (Type type in svcAsm.GetTypes())
        {
            if (type.Namespace != "LocalImageViewer.Services") continue;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo f in type.GetFields(flags))
                if (typeof(Control).IsAssignableFrom(f.FieldType)) controlTypes.Add($"{type.Name}.{f.Name}");
            foreach (PropertyInfo p in type.GetProperties(flags))
                if (typeof(Control).IsAssignableFrom(p.PropertyType)) controlTypes.Add($"{type.Name}.{p.Name}");
        }
        TestEnv.Check("arch：核心服务不引用 WinForms 控件类型", controlTypes.Count == 0,
            controlTypes.Count == 0 ? "" : string.Join(",", controlTypes));

        var tracker = new RequestTracker();
        int v1 = tracker.Begin(out CancellationToken t1);
        int v2 = tracker.Begin(out CancellationToken t2);
        TestEnv.Check("arch：新请求使旧请求版本失效并取消旧令牌",
            v2 > v1 && t1.IsCancellationRequested && !t2.IsCancellationRequested
            && !tracker.IsCurrent(v1, t1) && tracker.IsCurrent(v2, t2));
        tracker.CancelPending();
        TestEnv.Check("arch：统一取消入口使当前请求失效",
            t2.IsCancellationRequested && !tracker.IsCurrent(v2, t2));

        string dir = Path.Combine(TestEnv.Root, "arch_scan");
        TestEnv.DeleteDir(dir);
        TestEnv.MakePng(Path.Combine(dir, "s1.png"), 16, 16);

        var scanService = new ImageScanService(repo);
        var coordinator = new ScanCoordinator(scanService);
        var req1 = coordinator.Begin();
        var req2 = coordinator.Begin();
        TestEnv.Check("arch：扫描协调器使旧扫描请求过期",
            !coordinator.IsCurrent(req1) && coordinator.IsCurrent(req2));
        coordinator.CancelPending();
        TestEnv.Check("arch：扫描协调器取消后当前请求失效", !coordinator.IsCurrent(req2));

        bool canceled = false;
        try
        {
            coordinator.RunAsync(req2, dir, new ScanOptions(), null).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            canceled = true;
        }
        TestEnv.Check("arch：已取消的扫描请求不执行", canceled);

        var req3 = coordinator.Begin();
        var result = coordinator.RunAsync(req3, dir, new ScanOptions(), null).GetAwaiter().GetResult();
        TestEnv.Check("arch：当前扫描请求正常完成",
            coordinator.IsCurrent(req3) && result.AvailableCount == 1 && result.InsertedCount == 1);

        const BindingFlags formFlags = BindingFlags.Instance | BindingFlags.NonPublic;
        bool hasServices = typeof(MainForm).GetField("_scanCoordinator", formFlags) != null
                           && typeof(MainForm).GetField("_queryService", formFlags) != null
                           && typeof(MainForm).GetField("_batchService", formFlags) != null
                           && typeof(MainForm).GetField("_csvExportService", formFlags) != null
                           && typeof(MainForm).GetField("_viewTracker", formFlags) != null;
        TestEnv.Check("arch：MainForm 通过服务类处理扫描/查询/批量/导出", hasServices);
    }
}
