using System.Text;
using LocalImageViewer.Models;

namespace LocalImageViewer.Services;

public class CsvExportService
{
    public const int DefaultBatchSize = 500;

    private readonly ImageQueryService _queryService;

    public CsvExportService(ImageQueryService queryService = null)
    {
        _queryService = queryService;
    }

    public int ExportQuery(ImageQuery query, string csvPath, int batchSize = DefaultBatchSize)
    {
        if (query == null) throw new ArgumentNullException(nameof(query));
        if (_queryService == null) throw new InvalidOperationException("未提供查询服务，无法按条件导出");
        if (batchSize <= 0) batchSize = DefaultBatchSize;
        ImageQuery snapshot = query.Clone();

        return Export(csvPath, writer =>
        {
            int offset = 0;
            int total = 0;
            while (true)
            {
                List<ImageItem> page = _queryService.QueryPage(snapshot, offset, batchSize);
                if (page.Count == 0) break;
                foreach (ImageItem item in page)
                {
                    WriteRow(writer, item);
                    total++;
                }
                offset += page.Count;
                if (page.Count < batchSize) break;
            }
            return total;
        });
    }

    public int ExportItems(IEnumerable<ImageItem> items, string csvPath)
    {
        if (items == null) throw new ArgumentNullException(nameof(items));
        return Export(csvPath, writer =>
        {
            int total = 0;
            foreach (ImageItem item in items)
            {
                WriteRow(writer, item);
                total++;
            }
            return total;
        });
    }

    private static int Export(string csvPath, Func<StreamWriter, int> writeBody)
    {
        string tempPath = csvPath + ".tmp";
        try
        {
            int count;
            using (var writer = new StreamWriter(tempPath, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
            {
                writer.WriteLine("FileName,FilePath,Extension,FileSize,Width,Height,LastModified");
                count = writeBody(writer);
            }
            File.Move(tempPath, csvPath, overwrite: true);
            return count;
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); }
            catch { }
            throw;
        }
    }

    private static void WriteRow(StreamWriter writer, ImageItem it)
    {
        writer.WriteLine($"{Csv(it.FileName)},{Csv(it.FilePath)},{Csv(it.Extension)},{it.FileSize},{it.Width},{it.Height},{it.LastModified:yyyy-MM-dd HH:mm:ss}");
    }

    private static string Csv(string s)
    {
        s ??= string.Empty;
        if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }
}
