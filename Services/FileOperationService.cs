using System.Diagnostics;
using LocalImageViewer.Models;
using Microsoft.VisualBasic.FileIO;

namespace LocalImageViewer.Services;

public class FileOperationService
{
    public virtual void DeleteToRecycleBin(string filePath)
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
        new CsvExportService().ExportItems(items, csvPath);
    }
}
