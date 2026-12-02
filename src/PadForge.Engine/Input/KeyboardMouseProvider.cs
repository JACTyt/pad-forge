using System.Diagnostics;
using System.Runtime.InteropServices;
using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.KeyboardMouse;

namespace PadForge.Engine.Input;

/// <summary>
/// The keyboard and mouse as one input device ("kbm:0"). Keys/mouse buttons become pad controls per
/// <see cref="KeyboardMouseLayout"/> (reloaded when the file changes); mouse motion drives a stick.
/// The game still receives the real keyboard/mouse too — use the toggle key to pause emulation.
/// </summary>
public sealed partial class KeyboardMouseProvider(string layoutPath) : IInputProvider
{
    private readonly string _defaultLayoutPath = layoutPath;
    private volatile string _activeLayoutPath = layoutPath;

    public const string DeviceId = "kbm:0";

    /// <summary>Fixed, non-configurable panic combo: Ctrl+Alt+Shift+Backspace.</summary>
    public const string EmergencyCombo = "Ctrl+Alt+Shift+Backspace";

    private static readonly int[] EmergencyKeys = [0x11, 0x12, 0x10, 0x08]; // Ctrl, Alt, Shift, Backspace

    /// <summary>
    /// Raised (on the thread pool) when the user presses <see cref="EmergencyCombo"/>: the host must stop
    /// keyboard &amp; mouse emulation and not auto-restart it.
    /// </summary>
    public static event Action? EmergencyStop;

    public string Api => "kbm";

    /// <summary>The default keyboard profile (<c>keyboard-mouse.json</c>).</summary>
    public string LayoutPath => _defaultLayoutPath;

    /// <summary>
    /// Keyboard profile in use; set by the host from the keyboard's assignment. An open device switches to it
    /// within a second, without re-plugging the virtual pad.
    /// </summary>
    public string ActiveLayoutPath
    {
        get => _activeLayoutPath;
        set => _activeLayoutPath = value;
    }

    private static readonly InputDeviceInfo Info =
        new(DeviceId, "Keyboard + mouse", "kbm", null, null, FeedbackCapabilities.None);

    public IReadOnlyList<InputDeviceInfo> Enumerate() => [Info];

    public IInputDevice? Open(string id) => id == DeviceId ? new KeyboardMouseDevice(() => _activeLayoutPath) : null;

    public void Dispose()
    {
    }

    private sealed partial class KeyboardMouseDevice : IInputDevice
    {
        private static readonly TimeSpan ReloadCheck = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan WheelPulse = TimeSpan.FromMilliseconds(60);

        private readonly Func<string> _currentPath;
        private string _path;
        private readonly Func<int, bool> _isDown;
        private KeyboardMouseMapper _mapper;
        private MouseStickFilter _filter;
        private DateTime _layoutStamp;
        private long _lastReloadCheck;
        private long _lastRead;
        private long _wheelUpUntil;
        private long _wheelDownUntil;
        private bool _enabled = true;
        private bool _toggleWasDown;
        private bool _panicWasDown;
        private bool _disposed;

        public KeyboardMouseDevice(Func<string> currentPath)
        {
            _currentPath = currentPath;
            _path = currentPath();
            _isDown = IsDown;
            (_mapper, _filter, _layoutStamp) = LoadLayout();
            _lastReloadCheck = _lastRead = Stopwatch.GetTimestamp();
            RawMouse.Acquire();
        }

        public InputDeviceInfo Info => KeyboardMouseProvider.Info;

        private (KeyboardMouseMapper, MouseStickFilter, DateTime) LoadLayout()
        {
            var layout = KeyboardMouseLayout.Load(_path);
            var stamp = File.Exists(_path) ? File.GetLastWriteTimeUtc(_path) : DateTime.MinValue;
            return (new KeyboardMouseMapper(layout), new MouseStickFilter(layout.Mouse), stamp);
        }

        public bool TryRead(ref PadState state)
        {
            var now = Stopwatch.GetTimestamp();
            if (Stopwatch.GetElapsedTime(_lastReloadCheck, now) >= ReloadCheck)
            {
                _lastReloadCheck = now;
                var path = _currentPath();
                var stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
                if (path != _path || stamp != _layoutStamp)
                {
                    _path = path;
                    (_mapper, _filter, _layoutStamp) = LoadLayout();
                }
            }

            var elapsedMs = Stopwatch.GetElapsedTime(_lastRead, now).TotalMilliseconds;
            _lastRead = now;
            var (dx, dy, wheel) = RawMouse.Take();
            if (wheel > 0) _wheelUpUntil = now + (long)(WheelPulse.TotalSeconds * Stopwatch.Frequency);
            if (wheel < 0) _wheelDownUntil = now + (long)(WheelPulse.TotalSeconds * Stopwatch.Frequency);

            // Panic combo works always, even while paused, and cannot be remapped.
            var panic = true;
            foreach (var k in EmergencyKeys) panic &= (GetAsyncKeyState(k) & 0x8000) != 0;
            if (panic && !_panicWasDown)
            {
                _enabled = false;
                ThreadPool.QueueUserWorkItem(_ => EmergencyStop?.Invoke());
            }
            _panicWasDown = panic;

            if (_mapper.ToggleCode is { } toggle)
            {
                var down = (GetAsyncKeyState(toggle) & 0x8000) != 0;
                if (down && !_toggleWasDown) _enabled = !_enabled;
                _toggleWasDown = down;
            }

            var (mx, my) = _filter.Update(dx, dy, elapsedMs);
            state = _enabled ? _mapper.Map(_isDown, mx, my) : default;
            return true;
        }

        private bool IsDown(int code) => code switch
        {
            InputKeys.WheelUp => Stopwatch.GetTimestamp() < _wheelUpUntil,
            InputKeys.WheelDown => Stopwatch.GetTimestamp() < _wheelDownUntil,
            _ => (GetAsyncKeyState(code) & 0x8000) != 0,
        };

        public void SetFeedback(in FeedbackCommand command)
        {
            // Keyboard and mouse have no motors.
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            RawMouse.Release();
        }

        [LibraryImport("user32.dll")]
        private static partial short GetAsyncKeyState(int vKey);
    }
}
