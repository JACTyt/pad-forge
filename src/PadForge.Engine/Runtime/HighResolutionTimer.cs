using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PadForge.Engine.Runtime;

/// <summary>
/// Waitable timer with sub-millisecond resolution (CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, Windows 10 1803+),
/// without raising the global timer resolution.
/// </summary>
internal sealed partial class HighResolutionTimer : IDisposable
{
    private const uint CreateWaitableTimerManualReset = 0x1;
    private const uint CreateWaitableTimerHighResolution = 0x2;
    private const uint TimerAllAccess = 0x1F0003;
    private const uint Infinite = 0xFFFFFFFF;

    private readonly SafeWaitHandle _handle;

    public HighResolutionTimer()
    {
        _handle = CreateWaitableTimerExW(IntPtr.Zero, null,
            CreateWaitableTimerManualReset | CreateWaitableTimerHighResolution, TimerAllAccess);
        if (_handle.IsInvalid) throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
    }

    /// <summary>Blocks the calling thread for approximately <paramref name="ticks100ns"/>.</summary>
    public void Wait(long ticks100ns)
    {
        if (ticks100ns <= 0) return;
        var due = -ticks100ns; // negative = relative
        if (!SetWaitableTimerEx(_handle, ref due, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        WaitForSingleObject(_handle, Infinite);
    }

    public void Dispose() => _handle.Dispose();

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWaitableTimerEx(SafeWaitHandle timer, ref long dueTime, int period,
        IntPtr completionRoutine, IntPtr arg, IntPtr wakeContext, uint tolerableDelay);

    [LibraryImport("kernel32.dll")]
    private static partial uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);
}
