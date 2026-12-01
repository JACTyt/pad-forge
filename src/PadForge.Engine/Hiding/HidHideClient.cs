using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace PadForge.Engine.Hiding;

/// <summary>
/// Thin client for the HidHide filter driver control device (<c>\\.\HidHide</c>).
/// Blacklist = device instance ids hidden from everyone except whitelisted applications.
/// Whitelist = full image paths in NT device form (<c>\Device\HarddiskVolume3\...\app.exe</c>).
/// </summary>
public sealed partial class HidHideClient
{
    private const string ControlDevice = @"\\.\HidHide";
    private const uint DeviceType = 32769;
    private const uint MethodBuffered = 0;
    private const uint FileReadData = 1;

    private static uint CtlCode(uint function) => (DeviceType << 16) | (FileReadData << 14) | (function << 2) | MethodBuffered;

    private static readonly uint IoctlGetWhitelist = CtlCode(2048);
    private static readonly uint IoctlSetWhitelist = CtlCode(2049);
    private static readonly uint IoctlGetBlacklist = CtlCode(2050);
    private static readonly uint IoctlSetBlacklist = CtlCode(2051);
    private static readonly uint IoctlGetActive = CtlCode(2052);
    private static readonly uint IoctlSetActive = CtlCode(2053);

    /// <summary>True when the HidHide driver is installed and its control device can be opened.</summary>
    public static bool IsInstalled()
    {
        using var h = TryOpen();
        return h is not null;
    }

    public IReadOnlyList<string> GetBlacklist() => MultiString.Decode(Get(IoctlGetBlacklist));
    public void SetBlacklist(IEnumerable<string> ids) => Set(IoctlSetBlacklist, MultiString.Encode(ids));
    public IReadOnlyList<string> GetWhitelist() => MultiString.Decode(Get(IoctlGetWhitelist));
    public void SetWhitelist(IEnumerable<string> paths) => Set(IoctlSetWhitelist, MultiString.Encode(paths));

    public bool GetActive()
    {
        using var h = Open();
        var buffer = new byte[1];
        if (!DeviceIoControl(h, IoctlGetActive, null, 0, buffer, 1, out _, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        return buffer[0] != 0;
    }
    public void SetActive(bool active) => Set(IoctlSetActive, [active ? (byte)1 : (byte)0]);

    private static SafeFileHandle? TryOpen()
    {
        var h = CreateFileW(ControlDevice, GenericRead, FileShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (!h.IsInvalid) return h;
        h.Dispose();
        return null;
    }

    private static SafeFileHandle Open() =>
        TryOpen() ?? throw new InvalidOperationException("HidHide driver is not installed or not accessible.");

    private static byte[] Get(uint ioctl)
    {
        using var h = Open();
        // First call returns the required size (in WCHARs per HidHide's own client; over-allocate to be safe).
        if (!DeviceIoControl(h, ioctl, null, 0, null, 0, out var needed, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        if (needed == 0) return [];
        var buffer = new byte[needed * sizeof(char)];
        if (!DeviceIoControl(h, ioctl, null, 0, buffer, (uint)buffer.Length, out var got, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        return buffer.AsSpan(0, (int)got).ToArray();
    }

    private static void Set(uint ioctl, byte[] data)
    {
        using var h = Open();
        if (!DeviceIoControl(h, ioctl, data, (uint)data.Length, null, 0, out _, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    /// <summary>"C:\Games\x.exe" → "\Device\HarddiskVolume3\Games\x.exe" (format HidHide expects).</summary>
    public static string ToNtImagePath(string path)
    {
        var full = Path.GetFullPath(path);
        var drive = full[..2]; // "C:"
        var buffer = new char[1024];
        var len = QueryDosDeviceW(drive, buffer, (uint)buffer.Length);
        if (len == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        var device = new string(buffer, 0, Array.IndexOf(buffer, '\0'));
        return device + full[2..];
    }

    private const uint GenericRead = 0x80000000;
    private const uint FileShareReadWrite = 0x3;
    private const uint OpenExisting = 3;

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security,
        uint creation, uint flags, IntPtr template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(SafeFileHandle device, uint ioctl, byte[]? inBuffer, uint inSize,
        byte[]? outBuffer, uint outSize, out uint returned, IntPtr overlapped);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint QueryDosDeviceW(string deviceName, [Out] char[] targetPath, uint max);
}

/// <summary>REG_MULTI_SZ-style UTF-16 string list: "a\0b\0\0".</summary>
public static class MultiString
{
    public static byte[] Encode(IEnumerable<string> items)
    {
        var sb = new StringBuilder();
        foreach (var s in items.Where(s => s.Length > 0)) sb.Append(s).Append('\0');
        sb.Append('\0');
        return Encoding.Unicode.GetBytes(sb.ToString());
    }

    public static IReadOnlyList<string> Decode(ReadOnlySpan<byte> data) =>
        Encoding.Unicode.GetString(data[..(data.Length & ~1)])
            .Split('\0', StringSplitOptions.RemoveEmptyEntries);
}
