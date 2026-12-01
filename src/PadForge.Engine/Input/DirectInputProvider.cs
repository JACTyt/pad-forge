using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Engine.Hiding;
using SharpGen.Runtime;
using Vortice.DirectInput;

namespace PadForge.Engine.Input;

/// <summary>
/// DirectInput8 game controllers (joysticks, wheels, legacy gamepads).
/// Default layout: X/Y → left stick, Z/Rz → right stick, Rx/Ry → Aux0/Aux1, sliders → Aux2/Aux3,
/// POV0 → D-pad, buttons 0..31 → button0..button31 (Xbox DInput order: A, B, X, Y, LB, RB, Back, Start, LS, RS).
/// Remap anything device-specific in the profile.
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
            return new DirectInputDevice(Describe(instance, device), device);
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

    public void Dispose() => _dinput.Dispose();

    private sealed class DirectInputDevice(InputDeviceInfo info, IDirectInputDevice8 device) : IInputDevice
    {
        private JoystickState _js = new();

        public InputDeviceInfo Info { get; } = info;

        public bool TryRead(ref PadState state)
        {
            if (!Poll()) return false;
            var js = _js;

            state.Set(PadAxis.LeftX, Norm(js.X));
            state.Set(PadAxis.LeftY, -Norm(js.Y));
            state.Set(PadAxis.RightX, Norm(js.Z));
            state.Set(PadAxis.RightY, -Norm(js.RotationZ));
            state.Set(PadAxis.Aux0, Norm(js.RotationX));
            state.Set(PadAxis.Aux1, Norm(js.RotationY));
            state.Set(PadAxis.Aux2, Norm(js.Sliders[0]));
            state.Set(PadAxis.Aux3, Norm(js.Sliders[1]));

            var buttons = js.Buttons;
            uint mask = 0;
            for (var i = 0; i < PadState.ButtonCount && i < buttons.Length; i++)
            {
                if (buttons[i]) mask |= 1u << i;
            }
            state.Buttons = mask;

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

        /// <summary>Default DirectInput axis range 0..65535 → −1..1.</summary>
        private static float Norm(int v) => v / 32767.5f - 1f;

        public void SetFeedback(in FeedbackCommand command)
        {
            // DirectInput force feedback (constant/periodic effects) is not implemented yet: Info.Feedback = None.
        }

        public void Dispose()
        {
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
