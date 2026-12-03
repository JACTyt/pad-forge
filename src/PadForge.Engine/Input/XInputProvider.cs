using System.Runtime.InteropServices;
using PadForge.Core;
using PadForge.Core.Feedback;

namespace PadForge.Engine.Input;

internal static partial class XInputNative
{
    public const int MaxSlots = 4;
    public const uint ErrorSuccess = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct Gamepad
    {
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short ThumbLX;
        public short ThumbLY;
        public short ThumbRX;
        public short ThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct State
    {
        public uint PacketNumber;
        public Gamepad Gamepad;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Vibration
    {
        public ushort LeftMotorSpeed;
        public ushort RightMotorSpeed;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CapabilitiesEx
    {
        public byte Type;
        public byte SubType;
        public ushort Flags;
        public Gamepad Gamepad;
        public Vibration Vibration;
        public ushort VendorId;
        public ushort ProductId;
        public ushort ProductVersion;
        public ushort Unknown1;
        public uint Unknown2;
    }

    // Ordinal 100 = XInputGetStateEx: same as XInputGetState but also reports the Guide button.
    [LibraryImport("xinput1_4.dll", EntryPoint = "#100")]
    public static partial uint GetStateEx(uint userIndex, out State state);

    [LibraryImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
    public static partial uint SetState(uint userIndex, ref Vibration vibration);

    // Ordinal 108 = XInputGetCapabilitiesEx: exposes VID/PID.
    [LibraryImport("xinput1_4.dll", EntryPoint = "#108")]
    public static partial uint GetCapabilitiesEx(uint reserved, uint userIndex, uint flags, out CapabilitiesEx caps);

    public const ushort DpadUp = 0x0001, DpadDown = 0x0002, DpadLeft = 0x0004, DpadRight = 0x0008,
        Start = 0x0010, Back = 0x0020, LeftThumb = 0x0040, RightThumb = 0x0080,
        LeftShoulder = 0x0100, RightShoulder = 0x0200, Guide = 0x0400,
        A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;
}

/// <summary>XInput slots 0..3. Slots occupied by our own virtual pads are skipped.</summary>
public sealed class XInputProvider : IInputProvider
{
    private readonly Func<IReadOnlySet<int>> _excludedSlots;

    public XInputProvider(Func<IReadOnlySet<int>>? excludedSlots = null)
    {
        _excludedSlots = excludedSlots ?? (() => new HashSet<int>());
    }

    public string Api => "xinput";

    public static string IdFor(int slot) => $"xinput:{slot}";

    public IReadOnlyList<InputDeviceInfo> Enumerate()
    {
        var excluded = _excludedSlots();
        var result = new List<InputDeviceInfo>();
        for (var slot = 0; slot < XInputNative.MaxSlots; slot++)
        {
            if (excluded.Contains(slot)) continue;
            if (XInputNative.GetStateEx((uint)slot, out _) != XInputNative.ErrorSuccess) continue;
            result.Add(Describe(slot));
        }
        return result;
    }

    public IInputDevice? Open(string id)
    {
        if (!id.StartsWith("xinput:", StringComparison.Ordinal)
            || !int.TryParse(id.AsSpan("xinput:".Length), out var slot)
            || slot is < 0 or >= XInputNative.MaxSlots
            || _excludedSlots().Contains(slot)
            || XInputNative.GetStateEx((uint)slot, out _) != XInputNative.ErrorSuccess)
        {
            return null;
        }
        return new XInputDevice(Describe(slot), (uint)slot);
    }

    private static InputDeviceInfo Describe(int slot)
    {
        ushort? vid = null, pid = null;
        try
        {
            if (XInputNative.GetCapabilitiesEx(1, (uint)slot, 0, out var caps) == XInputNative.ErrorSuccess)
            {
                vid = caps.VendorId;
                pid = caps.ProductId;
            }
        }
        catch (EntryPointNotFoundException)
        {
            // Older xinput1_4 without ordinal 108: VID/PID stay unknown.
        }
        // The physical XUSB device behind the slot, for hiding (null if ambiguous: several identical pads).
        var instanceId = vid is { } v && pid is { } p ? Hiding.PnpTree.XusbInstanceFor(v, p) : null;
        return new InputDeviceInfo(IdFor(slot), $"XInput Controller #{slot + 1}", "xinput", vid, pid,
            FeedbackCapabilities.Gamepad, instanceId);
    }

    public void Dispose()
    {
    }

    private sealed class XInputDevice(InputDeviceInfo info, uint slot) : IInputDevice
    {
        public InputDeviceInfo Info { get; } = info;

        public bool TryRead(ref PadState state)
        {
            if (XInputNative.GetStateEx(slot, out var raw) != XInputNative.ErrorSuccess) return false;
            var g = raw.Gamepad;
            var b = g.Buttons;

            state.Buttons = 0;
            state.Set(PadButton.South, (b & XInputNative.A) != 0);
            state.Set(PadButton.East, (b & XInputNative.B) != 0);
            state.Set(PadButton.West, (b & XInputNative.X) != 0);
            state.Set(PadButton.North, (b & XInputNative.Y) != 0);
            state.Set(PadButton.LeftShoulder, (b & XInputNative.LeftShoulder) != 0);
            state.Set(PadButton.RightShoulder, (b & XInputNative.RightShoulder) != 0);
            state.Set(PadButton.Back, (b & XInputNative.Back) != 0);
            state.Set(PadButton.Start, (b & XInputNative.Start) != 0);
            state.Set(PadButton.LeftStick, (b & XInputNative.LeftThumb) != 0);
            state.Set(PadButton.RightStick, (b & XInputNative.RightThumb) != 0);
            state.Set(PadButton.Guide, (b & XInputNative.Guide) != 0);
            state.Set(PadButton.DpadUp, (b & XInputNative.DpadUp) != 0);
            state.Set(PadButton.DpadDown, (b & XInputNative.DpadDown) != 0);
            state.Set(PadButton.DpadLeft, (b & XInputNative.DpadLeft) != 0);
            state.Set(PadButton.DpadRight, (b & XInputNative.DpadRight) != 0);

            state.Set(PadAxis.LeftX, g.ThumbLX / 32767f);
            state.Set(PadAxis.LeftY, g.ThumbLY / 32767f);
            state.Set(PadAxis.RightX, g.ThumbRX / 32767f);
            state.Set(PadAxis.RightY, g.ThumbRY / 32767f);
            state.LeftTrigger = g.LeftTrigger / 255f;
            state.RightTrigger = g.RightTrigger / 255f;
            return true;
        }

        public void SetFeedback(in FeedbackCommand command)
        {
            var v = new XInputNative.Vibration
            {
                LeftMotorSpeed = (ushort)(Math.Clamp(command.LowFreq, 0f, 1f) * ushort.MaxValue),
                RightMotorSpeed = (ushort)(Math.Clamp(command.HighFreq, 0f, 1f) * ushort.MaxValue),
            };
            XInputNative.SetState(slot, ref v);
        }

        public void Dispose()
        {
            var off = new XInputNative.Vibration();
            XInputNative.SetState(slot, ref off);
        }
    }
}
