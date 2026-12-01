using System.Runtime.InteropServices;

namespace PadForge.Engine.AutoSwitch;

/// <summary>
/// Raises <see cref="Changed"/> with the exe file name (e.g. "eldenring.exe") of the foreground window's process.
/// Polls every 100 ms. Must run in the interactive user session (a service in session 0 has no foreground window).
/// </summary>
public sealed partial class ForegroundProcessWatcher : IDisposable
{
    private readonly Timer _timer;
    private uint _lastPid;
    private string? _current;

    public ForegroundProcessWatcher(TimeSpan? interval = null)
    {
        var period = interval ?? TimeSpan.FromMilliseconds(100);
        _timer = new Timer(_ => Poll(), null, TimeSpan.Zero, period);
    }

    /// <summary>Exe name of the current foreground process, or null.</summary>
    public string? Current => Volatile.Read(ref _current);

    public event Action<string?>? Changed;

    private void Poll()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == _lastPid || pid == 0) return;
        _lastPid = pid;

        var exe = TryGetExeName(pid);
        if (string.Equals(exe, _current, StringComparison.OrdinalIgnoreCase)) return;
        Volatile.Write(ref _current, exe);
        Changed?.Invoke(exe);
    }

    private static string? TryGetExeName(uint pid)
    {
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var buffer = new char[1024];
            var size = (uint)buffer.Length;
            return QueryFullProcessImageNameW(handle, 0, buffer, ref size)
                ? Path.GetFileName(new string(buffer, 0, (int)size))
                : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    public void Dispose() => _timer.Dispose();

    private const uint ProcessQueryLimitedInformation = 0x1000;

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryFullProcessImageNameW(IntPtr process, uint flags, [Out] char[] name, ref uint size);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);
}
