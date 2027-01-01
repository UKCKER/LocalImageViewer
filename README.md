# LocalImageViewer 本地图片浏览器

《Windows开发基础》期末大作业项目：基于 C# / WinForms / .NET 8 / SQL Server 的本地图片浏览与管理工具。

## 功能

- **文件夹扫描与增量索引**：扫描指定文件夹，仅对新增、变化或此前不可用的图片写入/更新索引；已消失的图片标记为不可用而不删除历史记录。
- **递归扫描子文件夹**：设置中勾选“打开文件夹时包含子文件夹（递归扫描）”后，扫描会遍历子目录并跳过符号链接/目录联接（reparse point）以避免循环；无权限或读取失败的目录会报告为部分失败，且不会误标该目录下已有图片失效。
- **缩略图异步加载与磁盘缓存**：列表按需加载缩略图，缓存位于 `%LOCALAPPDATA%\LocalImageViewer\Thumbnails`。
- **大图预览**：双击或 Enter 打开；支持鼠标锚点缩放、适应窗口、实际尺寸、非破坏性旋转（含缩略图预览旋转）、全屏、上一张/下一张。
- **筛选**：按文件名关键字、格式、大小范围、修改时间、宽度/高度范围、方向（横向/纵向/正方形）组合筛选，在 SQL 层执行。
- **排序**：按文件名、文件大小、修改时间、分辨率、宽度、高度、收藏时间升序/降序；分页（300 张/页）基于稳定次级键，无重复遗漏。收藏夹默认按收藏时间倒序，标签视图默认按文件名升序。
- **收藏、标签、浏览历史、最近文件夹**：左侧导航树快速切换视图；收藏夹与标签视图同样支持分页与排序。
- **多选与批量整理**：显示选中数量；批量收藏/取消收藏（混合状态正确）；批量添加/移除标签（事务执行，失败整体回滚）；批量移到回收站（二次确认，展示数量与前 10 条路径，结果报告成功/失败数量）；导出所选。
- **CSV 导出**：可导出当前筛选/视图下的全部结果，或仅导出所选图片；UTF-8 BOM 编码，原子写入。
- **设置**：缩略图大小、默认浏览模式、启动时自动打开上次文件夹、记录浏览历史、递归扫描子文件夹。

## 环境要求

- Windows 10 / 11（WinForms）
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（项目目标框架 `net8.0-windows`）
- SQL Server 2022（默认实例 `.`），Windows 身份验证；也可使用其它 SQL Server 实例/账号，修改 `Data/SqlConnectionFactory.cs` 中的 `ConnectionString`
- Visual Studio 2022（可选，需“.NET 桌面开发”工作负载）或仅使用 `dotnet` CLI

## 数据库初始化

在仓库根目录执行（任选其一，脚本可重复执行）：

```powershell
sqlcmd -S . -E -i Scripts\CreateDatabase.sql
```

或在 SSMS 中打开并执行 `Scripts/CreateDatabase.sql`。

脚本会创建数据库 `LocalImageViewer` 及 7 张表：`ImageIndex`、`Tags`、`ImageTags`、`Favorites`、`BrowseHistory`、`AppSettings`、`RecentFolders`。

默认连接字符串位于 `Data/SqlConnectionFactory.cs`：

```csharp
"Server=.;Database=LocalImageViewer;Integrated Security=True;TrustServerCertificate=True;"
```

应用启动时由 `DatabaseInitializer` 检查上述表是否存在，缺失或无法连接时会弹窗提示。

## 构建与运行

```powershell
# Release 构建（含测试项目）
dotnet build LocalImageViewer.sln -c Release

# 运行主程序
dotnet run --project LocalImageViewer.csproj -c Release
```

也可以直接运行 `bin\Release\net8.0-windows\LocalImageViewer.exe`（需先完成构建）。首次运行前请确保 SQL Server 服务已启动并已执行数据库初始化脚本。

## 使用说明

1. **打开文件夹**：工具栏“打开文件夹”或菜单“文件 → 打开文件夹...”。状态栏显示可用图片数量，以及部分失败、忽略的目录链接、暂时无法读取或已消失的文件等提示。勾选递归设置后状态会标注“（含子文件夹）”。
2. **筛选**：在右侧筛选面板填写文件名、格式、大小、修改时间、宽度/高度范围或方向，点击“筛选”或按回车；点击“清除条件”恢复全部。收藏夹/标签视图下筛选控件不可用。
3. **排序**：在“排序方式”中选择字段与升降序，列表立即按新排序重载并重置分页；非收藏夹视图选择“收藏时间”会回退为文件名升序。
4. **预览与导航**：双击列表项或按 Enter 预览；“上一张/下一张”按当前排序逐张移动，跨越分页时自动加载更多。
5. **收藏与标签**：工具栏星标、菜单“图片 → 收藏/取消收藏 / 编辑标签...”。左侧导航树“收藏夹”节点只显示数量，右侧列表分页展示；点击标签节点进入标签视图。
6. **多选批量操作**：使用 Ctrl/Shift 多选（列表已启用多选），状态栏显示“已选 N 张”；可批量收藏/取消收藏、为所选批量添加/移除标签、导出所选、删除到回收站或取消选择（Ctrl+Shift+A）。删除前会弹出确认框，列出数量与至多前 10 个完整路径。
7. **导出**：“文件 → 导出全部结果为 CSV...”导出当前视图/筛选的全部结果；“文件 → 导出所选为 CSV...”仅导出当前选中项。
8. **设置**：点击“设置”修改缩略图大小、默认浏览模式、自动重开上次文件夹、浏览历史、递归扫描；缩略图大小或递归开关变化后会重新加载当前视图。

## 数据与缓存

- 图片索引与元数据保存在 SQL Server 数据库 `LocalImageViewer`；仅记录文件路径与元数据，不修改原图。
- 缩略图缓存位于 `%LOCALAPPDATA%\LocalImageViewer\Thumbnails`，键为“路径 + 文件大小 + 修改时间 + 缩略图尺寸”的 SHA-1；可直接删除整个缓存目录，应用会按需重建。
- 旋转与缩放只影响预览显示，不写回原文件。

## 测试与验收

仓库内提供两个可运行测试项目与一份测试说明（详见 [`Tests/README.md`](Tests/README.md)）：

```powershell
# 后端自动化测试（覆盖筛选排序、递归扫描、批量操作、批处理性能、架构约束、链接保护与扫描容错）
dotnet run --project Tests\LocalImageViewer.Tests\LocalImageViewer.Tests.csproj -c Release

# 界面自动化验收（真实消息循环驱动 MainForm，覆盖筛选排序、收藏夹/标签视图、多选批量、导出、异步竞争与缩略图错位）
dotnet run --project Tests\LocalImageViewer.UiTests\LocalImageViewer.UiTests.csproj -c Release

# 性能基准（1,000 / 10,000 张图片的优化前后扫描对比，结果写入 Tests\benchmark_result.txt）
dotnet run --project Tests\LocalImageViewer.Tests\LocalImageViewer.Tests.csproj -c Release -- --bench Tests\benchmark_result.txt
```

测试与性能测量的环境条件、覆盖范围和手工验收清单见 `Tests/README.md`。测试会连接同一个数据库，请勿与其它写入进程并行运行；测试结束后会清理自身创建的临时文件与数据库记录。

## 已知限制

- 仅支持 Windows 桌面环境（WinForms）；界面自动化测试需要可交互的 Windows 桌面会话，无法在无桌面的 CI 中运行。
- 数据库连接串直接写在 `Data/SqlConnectionFactory.cs`，不提供图形化配置；测试项目支持通过环境变量 `LOCALIMAGEVIEWER_CONNECTION` 覆盖连接串。
- 递归扫描按设计跳过符号链接/目录联接目录，不进入链接目标；链接目录内已有索引会被保留而不会因跳过而失效。
- 扫描期间遇到瞬时读取失败的单个文件会被计入失败数量并保留其既有可用状态，但不对其做内容校验；文件确实消失时其索引会标记为不可用。
- 批量删除依赖系统回收站，受占用或权限限制的文件会失败并在结果中报告成功/失败数量与首个错误。
- 缩略图加载与大批量扫描为单进程顺序处理，首次扫描超大目录的耗时随文件数量线性增长（性能对比见 `Tests/README.md`）。
