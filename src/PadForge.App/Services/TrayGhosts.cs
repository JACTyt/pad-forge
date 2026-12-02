using System.Runtime.InteropServices;

namespace PadForge.App.Services;

/// <summary>
/// Removes "ghost" tray icons left by processes that ended without removing theirs (killed from Task Manager, crashed,
/// stopped by an installer). Windows drops such an icon only when the mouse passes over it, so this sweeps a mouse-move
/// over every icon slot of the notification area — the visible strip and the overflow ("^") panel. Classic Windows 10
/// taskbar only; on other shells the windows are not found and nothing happens.
/// </summary>
internal static partial class TrayGhosts
{
    private const uint WmMouseMove = 0x0200;

    public static void PurgeInBackground() => ThreadPool.QueueUserWorkItem(_ => Purge());

    public static void Purge()
    {
        try
        {
            var tray = FindWindowW("Shell_TrayWnd", null);
            var notify = FindWindowExW(tray, IntPtr.Zero, "TrayNotifyWnd", null);
            var pager = FindWindowExW(notify, IntPtr.Zero, "SysPager", null);
            Sweep(FindWindowExW(pager, IntPtr.Zero, "ToolbarWindow32", null));

            var overflow = FindWindowW("NotifyIconOverflowWindow", null);
            Sweep(FindWindowExW(overflow, IntPtr.Zero, "ToolbarWindow32", null));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
            // Cosmetic only.
        }
    }

    private static void Sweep(IntPtr toolbar)
    {
        if (toolbar == IntPtr.Zero || !GetClientRect(toolbar, out var r)) return;
        // Icons are ~16–32 px; a 4 px grid hits every one of them.
        for (var y = 0; y < r.Bottom; y += 4)
            for (var x = 0; x < r.Right; x += 4)
                SendMessageW(toolbar, WmMouseMove, IntPtr.Zero, (IntPtr)((y << 16) | (x & 0xFFFF)));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowW(string className, string? windowName);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowExW(IntPtr parent, IntPtr childAfter, string className, string? windowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(IntPtr hWnd, out Rect rect);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
