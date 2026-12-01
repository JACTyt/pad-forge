using System.Diagnostics;
using Microsoft.VisualBasic.FileIO;

namespace PadForge.App.Services;

public static class Shell
{
    /// <summary>Opens a file, folder or URL with its default handler.</summary>
    public static void Open(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();

    public static void MoveToRecycleBin(string path) =>
        FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
}
