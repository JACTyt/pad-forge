using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Engine.Hiding;
using SharpGen.Runtime;
using Vortice.DirectInput;

namespace PadForge.Engine.Input;

/// <summary>Absolute axes a DirectInput device actually has.</summary>
[Flags]
internal enum DiAxes
{
    None = 0,
    X = 1,
    Y = 2,
    Z = 4,
    Rx = 8,
    Ry = 16,
    Rz = 32,
    Slider0 = 64,
    Slider1 = 128,
    All = X | Y | Z | Rx | Ry | Rz | Slider0 | Slider1,
}

/// <summary>Raw axis values, 0..65535 (centre 32767).</summary>
internal readonly record struct DiAxisValues(int X, int Y, int Z, int Rx, int Ry, int Rz, int Slider0, int Slider1);

/// <summary>
/// DirectInput8 game controllers (joysticks, wheels, legacy gamepads). The axis layout depends on which axes exist:
/// <list type="bullet">
/// <item>Z + Rz (DualShock, most generic pads): X/Y → left stick, Z/Rz → right stick, Rx/Ry → Aux0/Aux1.</item>
/// <item>Rx + Ry without Rz (Xbox-compatible pads over DirectInput): Rx/Ry → right stick, and Z carries both
/// triggers on one axis (LT above centre, RT below).</item>
/// </list>
/// Missing axes read as centred (0), never as fully deflected. Sliders → Aux2/Aux3, POV0 → D-pad.
/// Buttons: raw 0..10 → button0..button10 (Xbox DInput order: A, B, X, Y, LB, RB, Back, Start, LS, RS) and
/// raw 11+ → button21+, so extra buttons never land on the D-pad / touchpad / paddle bits.
/// Device-specific orders are remapped in the profile.
/// </summary>
public sealed class DirectInputProvider : IInputProvider
{
    private const string Prefix = "dinput:";
    private readonly IDirectInput8 _dinput = DInput.DirectInput8Create();

    public string Api => "dinput";

    public IReadOnlyList<InputDeviceInfo> Enumerate() =>
        _dinput.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly)
            .Select(d =>
            {
                try
                {
                    using var device = _dinput.CreateDevice(d.InstanceGuid);
                    return Describe(d, device);
                }
                catch (SharpGenException)
                {
                    return Describe(d, null);
                }
            })
            // Virtual pads (ours via ViGEmBus/VIIPER, or other emulators') are outputs, not inputs.
            .Where(info => !VirtualDeviceFilter.IsVirtual(info.InstanceId))
            .ToList();

    public IInputDevice? Open(string id)
    {
        if (!id.StartsWith(Prefix, StringComparison.Ordinal) || !Guid.TryParse(id.AsSpan(Prefix.Length), out var guid))
            return null;

        var instance = _dinput.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly)
            .FirstOrDefault(d => d.InstanceGuid == guid);
        if (instance is null) return null;

        var device = _dinput.CreateDevice(guid);
        try
        {
            device.SetDataFormat<RawJoystickState>().CheckError();
            // Force feedback needs exclusive access (other apps can still read the device non-exclusively).
            var exclusive = HasForceFeedback(device)
                            && DiFocusWindow.Get() is var hwnd && hwnd != IntPtr.Zero
                            && device.SetCooperativeLevel(hwnd, CooperativeLevel.Background | CooperativeLevel.Exclusive).Success;
            if (!exclusive)
                device.SetCooperativeLevel(IntPtr.Zero, CooperativeLevel.Background | CooperativeLevel.NonExclusive);
            try
            {
                device.Properties.Range = new InputRange(0, 65535);
            }
            catch (SharpGenException)
            {
                // Some drivers reject range changes; Norm() then assumes the default 0..65535.
            }
            device.Acquire().CheckError();
            var rumble = exclusive ? DiRumble.TryCreate(device) : null;
            var info = Describe(instance, device);
            if (rumble is not null) info = info with { Feedback = DiRumble.Capabilities };
            return new DirectInputDevice(info, device, PresentAxes(device), rumble);
        }
        catch (SharpGenException)
        {
            device.Dispose();
            return null;
        }
    }

    private static InputDeviceInfo Describe(DeviceInstance d, IDirectInputDevice8? device)
    {
        var (vid, pid) = ParseProductGuid(d.ProductGuid);
        string? instanceId = null;
        if (device is not null)
        {
            try
            {
                instanceId = DeviceInstanceId.FromInterfacePath(device.Properties.InterfacePath);
            }
            catch (SharpGenException)
            {
                // Non-HID DirectInput devices have no interface path: they cannot be hidden.
            }
        }
        return new InputDeviceInfo(Prefix + d.InstanceGuid.ToString("D"), d.InstanceName.TrimEnd('\0'), "dinput",
            vid, pid, FeedbackCapabilities.None, instanceId);
    }

    /// <summary>HID product GUIDs are {PIDVID-0000-0000-0000-504944564944} ("PIDVID").</summary>
    internal static (ushort? Vid, ushort? Pid) ParseProductGuid(Guid g)
    {
        Span<byte> b = stackalloc byte[16];
        g.TryWriteBytes(b);
        var isHid = b[10] == 'P' && b[11] == 'I' && b[12] == 'D' && b[13] == 'V' && b[14] == 'I' && b[15] == 'D';
        if (!isHid) return (null, null);
        return ((ushort)(b[0] | b[1] << 8), (ushort)(b[2] | b[3] << 8));
    }

    private static bool HasForceFeedback(IDirectInputDevice8 device)
    {
        try
        {
            return (device.Capabilities.Flags & DeviceFlags.ForceFeedback) != 0;
        }
        catch (SharpGenException)
        {
            return false;
        }
    }

    /// <summary>Which absolute axes the device reports; all of them if the driver will not say.</summary>
    private static DiAxes PresentAxes(IDirectInputDevice8 device)
    {
        try
        {
            var axes = DiAxes.None;
            var sliders = 0;
            foreach (var o in device.GetObjects(DeviceObjectTypeFlags.AbsoluteAxis))
            {
                var t = o.ObjectType;
                if (t == ObjectGuid.XAxis) axes |= DiAxes.X;
                else if (t == ObjectGuid.YAxis) axes |= DiAxes.Y;
                else if (t == ObjectGuid.ZAxis) axes |= DiAxes.Z;
                else if (t == ObjectGuid.RxAxis) axes |= DiAxes.Rx;
                else if (t == ObjectGuid.RyAxis) axes |= DiAxes.Ry;
                else if (t == ObjectGuid.RzAxis) axes |= DiAxes.Rz;
                else if (t == ObjectGuid.Slider) axes |= sliders++ == 0 ? DiAxes.Slider0 : DiAxes.Slider1;
            }
            return axes == DiAxes.None ? DiAxes.All : axes;
        }
        catch (SharpGenException)
        {
            return DiAxes.All;
        }
    }

    /// <summary>Raw DirectInput axes → pad axes and triggers, by the layout the present axes imply.</summary>
    internal static void MapAxes(ref PadState state, DiAxes present, in DiAxisValues v)
    {
        state.Set(PadAxis.LeftX, Axis(present, DiAxes.X, v.X));
        state.Set(PadAxis.LeftY, -Axis(present, DiAxes.Y, v.Y));

        var hasZRz = (present & (DiAxes.Z | DiAxes.Rz)) == (DiAxes.Z | DiAxes.Rz);
        var hasRxRy = (present & (DiAxes.Rx | DiAxes.Ry)) == (DiAxes.Rx | DiAxes.Ry);
        if (!hasZRz && hasRxRy)
        {
            // Xbox-compatible pad: right stick on Rx/Ry, both triggers share Z.
            state.Set(PadAxis.RightX, Axis(present, DiAxes.Rx, v.Rx));
            state.Set(PadAxis.RightY, -Axis(present, DiAxes.Ry, v.Ry));
            var z = Axis(present, DiAxes.Z, v.Z);
            state.Set(PadTrigger.Left, Math.Max(0f, z));
            state.Set(PadTrigger.Right, Math.Max(0f, -z));
            state.Set(PadAxis.Aux0, 0f);
            state.Set(PadAxis.Aux1, 0f);
        }
        else
        {
            state.Set(PadAxis.RightX, Axis(present, DiAxes.Z, v.Z));
            state.Set(PadAxis.RightY, -Axis(present, DiAxes.Rz, v.Rz));
            state.Set(PadAxis.Aux0, Axis(present, DiAxes.Rx, v.Rx));
            state.Set(PadAxis.Aux1, Axis(present, DiAxes.Ry, v.Ry));
            state.Set(PadTrigger.Left, 0f);
            state.Set(PadTrigger.Right, 0f);
        }
        state.Set(PadAxis.Aux2, Axis(present, DiAxes.Slider0, v.Slider0));
        state.Set(PadAxis.Aux3, Axis(present, DiAxes.Slider1, v.Slider1));
    }

    /// <summary>Default DirectInput axis range 0..65535 → −1..1; a missing axis is centred.</summary>
    private static float Axis(DiAxes present, DiAxes axis, int raw) => (present & axis) != 0 ? raw / 32767.5f - 1f : 0f;

    /// <summary>First pad bit for raw buttons beyond the Xbox set (21..31, see <see cref="PadButton"/>).</summary>
    private const int ExtraButtonBit = 21;
    private const int RawXboxButtons = 11;

    /// <summary>Pad bit of a raw DirectInput button: 0..10 as is, 11+ → 21+; −1 if it does not fit.</summary>
    internal static int ButtonBit(int raw)
    {
        var bit = raw < RawXboxButtons ? raw : ExtraButtonBit + (raw - RawXboxButtons);
        return bit < PadState.ButtonCount ? bit : -1;
    }

    /// <summary>Raw DirectInput buttons → pad button bits (see <see cref="ButtonBit"/>).</summary>
    internal static void MapButtons(ref PadState state, ReadOnlySpan<bool> raw)
    {
        uint mask = 0;
        for (var i = 0; i < raw.Length; i++)
        {
            var bit = ButtonBit(i);
            if (bit < 0) break;
            if (raw[i]) mask |= 1u << bit;
        }
        state.Buttons = mask;
    }

    public void Dispose() => _dinput.Dispose();

    private sealed class DirectInputDevice(InputDeviceInfo info, IDirectInputDevice8 device, DiAxes axes, DiRumble? rumble)
        : IInputDevice
    {
        private JoystickState _js = new();

        public InputDeviceInfo Info { get; } = info;

        public bool TryRead(ref PadState state)
        {
            if (!Poll()) return false;
            var js = _js;

            MapAxes(ref state, axes,
                new DiAxisValues(js.X, js.Y, js.Z, js.RotationX, js.RotationY, js.RotationZ, js.Sliders[0], js.Sliders[1]));

            MapButtons(ref state, js.Buttons);

            var pov = js.PointOfViewControllers[0];
            if (pov is >= 0 and < 36000)
            {
                state.Set(PadButton.DpadUp, pov is > 27000 or < 9000);
                state.Set(PadButton.DpadRight, pov is > 0 and < 18000);
                state.Set(PadButton.DpadDown, pov is > 9000 and < 27000);
                state.Set(PadButton.DpadLeft, pov > 18000);
            }
            return true;
        }

        private bool Poll()
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    device.Poll();
                    device.GetCurrentJoystickState(ref _js);
                    return true;
                }
                catch (SharpGenException)
                {
                    try
                    {
                        if (device.Acquire().Failure) return false;
                    }
                    catch (SharpGenException)
                    {
                        return false;
                    }
                }
            }
            return false;
        }

        /// <summary>Rumble through DirectInput force feedback when the device has actuators; otherwise ignored.</summary>
        public void SetFeedback(in FeedbackCommand command) => rumble?.Set(command);

        public void Dispose()
        {
            rumble?.Dispose();
            try
            {
                device.Unacquire();
            }
            catch (SharpGenException)
            {
            }
            device.Dispose();
        }
    }
}
