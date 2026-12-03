using System.Runtime.InteropServices;
using PadForge.Core.Feedback;
using SharpGen.Runtime;
using Vortice.DirectInput;

namespace PadForge.Engine.Input;

/// <summary>
/// Two-motor rumble over DirectInput force feedback: one infinite constant-force effect per actuator axis
/// (first actuator, usually X = left/strong motor; second, usually Y = right/weak motor) — the layout Logitech
/// RumblePads and most dual-motor HID pads expose. Requires the device to be acquired exclusively.
/// </summary>
internal sealed class DiRumble : IDisposable
{
    private const int MaxMagnitude = 10_000; // DI_FFNOMINALMAX
    private const int Infinite = -1;         // INFINITE
    private const int NoTrigger = -1;        // DIEB_NOTRIGGER

    private readonly Lock _lock = new();
    private readonly IDirectInputDevice8 _device;
    private readonly IDirectInputEffect[] _effects;
    private readonly int[] _last;
    private bool _disposed;

    private DiRumble(IDirectInputDevice8 device, IDirectInputEffect[] effects)
    {
        _device = device;
        _effects = effects;
        _last = new int[effects.Length];
    }

    /// <summary>Null when the device has no force feedback actuators or refuses the effects.</summary>
    public static DiRumble? TryCreate(IDirectInputDevice8 device)
    {
        try
        {
            if ((device.Capabilities.Flags & DeviceFlags.ForceFeedback) == 0) return null;
            var actuators = Actuators(device)
                .OrderBy(o => AxisOrder(o.ObjectType))
                .Take(2)
                .ToList();
            if (actuators.Count == 0) return null;

            device.SendForceFeedbackCommand(ForceFeedbackCommand.Reset);
            device.SendForceFeedbackCommand(ForceFeedbackCommand.SetActuatorsOn);

            var effects = new List<IDirectInputEffect>();
            try
            {
                foreach (var axis in actuators)
                    effects.Add(device.CreateEffect(EffectGuid.ConstantForce, Parameters((int)axis.ObjectId, 0)));
            }
            catch (SharpGenException)
            {
                foreach (var e in effects) e.Dispose();
                return null;
            }
            return new DiRumble(device, effects.ToArray());
        }
        catch (SharpGenException)
        {
            return null;
        }
    }

    /// <summary>Feedback capabilities this rumble gives the device.</summary>
    public static FeedbackCapabilities Capabilities => new(MainMotors: true, TriggerMotors: false, Lightbar: false, PlayerLeds: false);

    public void Set(in FeedbackCommand command)
    {
        // One actuator: it carries the stronger motor. Two: low → first (left), high → second (right).
        Span<float> motors = _effects.Length == 1
            ? [Math.Max(command.LowFreq, command.HighFreq)]
            : [command.LowFreq, command.HighFreq];

        lock (_lock)
        {
            if (_disposed) return;
            for (var i = 0; i < _effects.Length; i++)
            {
                var magnitude = (int)(Math.Clamp(motors[i], 0f, 1f) * MaxMagnitude);
                if (magnitude == _last[i]) continue;
                if (Apply(_effects[i], magnitude) || (Reacquire() && Apply(_effects[i], magnitude)))
                    _last[i] = magnitude;
            }
        }
    }

    private static bool Apply(IDirectInputEffect effect, int magnitude)
    {
        try
        {
            var p = new EffectParameters { Parameters = new ConstantForce { Magnitude = magnitude } };
            if (magnitude == 0)
            {
                effect.Stop();
                return true;
            }
            effect.SetParameters(p, EffectParameterFlags.TypeSpecificParameters | EffectParameterFlags.Start);
            return true;
        }
        catch (SharpGenException)
        {
            return false;
        }
    }

    private bool Reacquire()
    {
        try
        {
            return _device.Acquire().Success;
        }
        catch (SharpGenException)
        {
            return false;
        }
    }

    /// <summary>Effect on one axis, addressed by object id (object offsets are rejected with DIERR_INVALIDPARAM).</summary>
    private static EffectParameters Parameters(int axisObjectId, int magnitude)
    {
        var p = new EffectParameters
        {
            Flags = EffectFlags.Cartesian | EffectFlags.ObjectIds,
            Duration = Infinite,
            Gain = MaxMagnitude,
            SamplePeriod = 0,
            TriggerButton = NoTrigger,
            TriggerRepeatInterval = 0,
            StartDelay = 0,
            Parameters = new ConstantForce { Magnitude = magnitude },
        };
        p.SetAxes([axisObjectId], [0]);
        return p;
    }

    /// <summary>
    /// Axes flagged as force feedback actuators. Enumerating with the FFACTUATOR filter returns nothing on some
    /// devices (seen on a Logitech F710 in D mode), so list all axes and check each object's own flags.
    /// </summary>
    internal static IEnumerable<DeviceObjectInstance> Actuators(IDirectInputDevice8 device) =>
        device.GetObjects(DeviceObjectTypeFlags.Axis)
            .Where(o => (o.ObjectId.Flags & DeviceObjectTypeFlags.ForceFeedbackActuator) != 0);

    private static int AxisOrder(Guid type) =>
        type == ObjectGuid.XAxis ? 0 : type == ObjectGuid.YAxis ? 1 : type == ObjectGuid.ZAxis ? 2 : 3;

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var e in _effects)
            {
                try
                {
                    e.Stop();
                    e.Unload();
                }
                catch (SharpGenException)
                {
                }
                e.Dispose();
            }
        }
    }
}

/// <summary>
/// Hidden top-level window that owns exclusive DirectInput access (force feedback needs DISCL_EXCLUSIVE, which
/// needs a real top-level HWND; background mode means it never has to be focused or pump messages).
/// </summary>
internal static class DiFocusWindow
{
    private static readonly Lazy<IntPtr> Handle = new(Create, LazyThreadSafetyMode.ExecutionAndPublication);

    public static IntPtr Get() => Handle.Value;

    private static IntPtr Create()
    {
        var hwnd = CreateWindowExW(0, "STATIC", "PadForge DirectInput", 0, 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        return hwnd;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(int exStyle, string className, string windowName, int style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
}
