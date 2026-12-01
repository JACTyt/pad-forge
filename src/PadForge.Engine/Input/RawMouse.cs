using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PadForge.Engine.Input;

/// <summary>
/// Relative mouse motion and wheel via Raw Input (works while a game captures/centres the cursor, and in background).
/// A message-only window on its own thread receives WM_INPUT; counts accumulate until <see cref="Take"/>.
/// Reference-counted: the thread runs while at least one consumer holds it.
/// </summary>
internal static unsafe partial class RawMouse
{
    private static readonly Lock Gate = new();
    private static int _users;
    private static Thread? _thread;
    private static IntPtr _hwnd;
    private static long _dx;
    private static long _dy;
    private static int _wheel;

    public static void Acquire()
    {
        lock (Gate)
        {
            if (_users++ > 0) return;
            using var ready = new ManualResetEventSlim();
            _thread = new Thread(() => Run(ready)) { IsBackground = true, Name = "PadForge raw mouse" };
            _thread.Start();
            ready.Wait(TimeSpan.FromSeconds(2));
        }
    }

    public static void Release()
    {
        lock (Gate)
        {
            if (--_users > 0) return;
            if (_hwnd != IntPtr.Zero) PostMessageW(_hwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
            _thread?.Join(TimeSpan.FromSeconds(1));
            _thread = null;
            _hwnd = IntPtr.Zero;
        }
    }

    /// <summary>Returns and resets accumulated motion (counts) and wheel notches (+ up, − down).</summary>
    public static (int Dx, int Dy, int Wheel) Take() =>
        ((int)Interlocked.Exchange(ref _dx, 0), (int)Interlocked.Exchange(ref _dy, 0), Interlocked.Exchange(ref _wheel, 0));

    private static void Run(ManualResetEventSlim ready)
    {
        var className = "PadForgeRawMouse";
        fixed (char* name = className)
        {
            var wc = new WndClassEx
            {
                Size = (uint)sizeof(WndClassEx),
                WndProc = &WndProc,
                Instance = GetModuleHandleW(null),
                ClassName = name,
            };
            RegisterClassExW(&wc);
            _hwnd = CreateWindowExW(0, name, name, 0, 0, 0, 0, 0, HwndMessage, IntPtr.Zero, wc.Instance, IntPtr.Zero);
        }

        var device = new RawInputDevice { UsagePage = 0x01, Usage = 0x02, Flags = RidevInputSink, Target = _hwnd };
        RegisterRawInputDevices(&device, 1, (uint)sizeof(RawInputDevice));
        ready.Set();

        Msg msg;
        while (GetMessageW(&msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
    }

    [UnmanagedCallersOnly]
    private static IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        switch (message)
        {
            case WmInput:
                OnInput(lParam);
                return IntPtr.Zero;
            case WmClose:
                var device = new RawInputDevice { UsagePage = 0x01, Usage = 0x02, Flags = RidevRemove, Target = IntPtr.Zero };
                RegisterRawInputDevices(&device, 1, (uint)sizeof(RawInputDevice));
                DestroyWindow(hwnd);
                return IntPtr.Zero;
            case WmDestroy:
                PostQuitMessage(0);
                return IntPtr.Zero;
        }
        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private static void OnInput(IntPtr handle)
    {
        const int bufferSize = 64;
        var buffer = stackalloc byte[bufferSize];
        var size = (uint)bufferSize;
        var headerSize = (uint)(8 + 2 * IntPtr.Size);
        if (GetRawInputData(handle, RidInput, buffer, &size, headerSize) == unchecked((uint)-1)) return;
        if (Unsafe.Read<uint>(buffer) != RimTypeMouse) return;

        var mouse = buffer + headerSize;
        var flags = Unsafe.Read<ushort>(mouse);
        var buttonFlags = Unsafe.Read<ushort>(mouse + 4);
        var buttonData = Unsafe.Read<short>(mouse + 6);
        var lastX = Unsafe.Read<int>(mouse + 12);
        var lastY = Unsafe.Read<int>(mouse + 16);

        if ((flags & MouseMoveAbsolute) == 0)
        {
            Interlocked.Add(ref _dx, lastX);
            Interlocked.Add(ref _dy, lastY);
        }
        if ((buttonFlags & RiMouseWheel) != 0) Interlocked.Add(ref _wheel, buttonData / 120 is 0 ? Math.Sign(buttonData) : buttonData / 120);
    }

    private const uint WmInput = 0x00FF;
    private const uint WmClose = 0x0010;
    private const uint WmDestroy = 0x0002;
    private const uint RidevInputSink = 0x00000100;
    private const uint RidevRemove = 0x00000001;
    private const uint RidInput = 0x10000003;
    private const uint RimTypeMouse = 0;
    private const ushort MouseMoveAbsolute = 0x01;
    private const ushort RiMouseWheel = 0x0400;
    private static readonly IntPtr HwndMessage = new(-3);

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WndClassEx
    {
        public uint Size;
        public uint Style;
        public delegate* unmanaged<IntPtr, uint, IntPtr, IntPtr, IntPtr> WndProc;
        public int ClsExtra;
        public int WndExtra;
        public IntPtr Instance;
        public IntPtr Icon;
        public IntPtr Cursor;
        public IntPtr Background;
        public char* MenuName;
        public char* ClassName;
        public IntPtr IconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }

    [LibraryImport("user32.dll")] private static partial ushort RegisterClassExW(WndClassEx* wc);
    [LibraryImport("user32.dll")] private static partial IntPtr CreateWindowExW(uint exStyle, char* className, char* name, uint style,
        int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DestroyWindow(IntPtr hwnd);
    [LibraryImport("user32.dll")] private static partial IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
    [LibraryImport("user32.dll")] private static partial int GetMessageW(Msg* msg, IntPtr hwnd, uint min, uint max);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool TranslateMessage(Msg* msg);
    [LibraryImport("user32.dll")] private static partial IntPtr DispatchMessageW(Msg* msg);
    [LibraryImport("user32.dll")] private static partial void PostQuitMessage(int code);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool PostMessageW(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool RegisterRawInputDevices(RawInputDevice* devices, uint count, uint size);
    [LibraryImport("user32.dll")] private static partial uint GetRawInputData(IntPtr handle, uint command, void* data, uint* size, uint headerSize);
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial IntPtr GetModuleHandleW(string? name);
}
