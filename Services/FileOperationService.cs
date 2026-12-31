using System.Diagnostics;
using System.Text;
using LocalImageViewer.Models;
using Microsoft.VisualBasic.FileIO;

namespace LocalImageViewer.Services;

public class FileOperationService
{

    public void DeleteToRecycleBin(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException("文件不存在", filePath);

        FileSystem.DeleteFile(filePath, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
    }

    public void CopyPathToClipboard(string filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return;
        Clipboard.SetText(filePath);
    }

    public void OpenInExplorer(string filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return;

        if (File.Exists(filePath))
        {
            var psi = new ProcessStartInfo("explorer.exe") { Arguments = $"/select,\"{filePath}\"" };
            Process.Start(psi);
        }
        else
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                Process.Start(new ProcessStartInfo("explorer.exe") { Arguments = $"\"{dir}\"" });
        }
    }

    public void ExportList(IEnumerable<ImageItem> items, string csvPath)
    {
        string tempPath = csvPath + ".tmp";
        try
        {
            using (var writer = new StreamWriter(tempPath, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
            {
                writer.WriteLine("FileName,FilePath,Extension,FileSize,Width,Height,LastModified");
                foreach (var it in items)
                {
                    writer.WriteLine($"{Csv(it.FileName)},{Csv(it.FilePath)},{Csv(it.Extension)},{it.FileSize},{it.Width},{it.Height},{it.LastModified:yyyy-MM-dd HH:mm:ss}");
                }
            }
            File.Move(tempPath, csvPath, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); }
            catch { }
            throw;
        }
    }

    private static string Csv(string s)
    {
        s ??= string.Empty;
        if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }
}
