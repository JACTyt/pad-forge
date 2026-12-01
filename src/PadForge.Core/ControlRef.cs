using System.Diagnostics.CodeAnalysis;

namespace PadForge.Core;

public enum ControlKind : byte
{
    None = 0,
    Button,
    Axis,
    Trigger,
    Macro,
}

public enum AxisHalf : byte
{
    Full = 0,
    Positive,
    Negative,
    /// <summary>Full axis rescaled to 0..1: −1 → 0, +1 → 1. For DirectInput triggers resting at −1.</summary>
    Unipolar,
}

/// <summary>
/// Reference to a single control of <see cref="PadState"/>: a button, a full/half axis or a trigger.
/// Parsed from profile names such as <c>"cross"</c>, <c>"a"</c>, <c>"lx+"</c>, <c>"l2"</c>, <c>"button12"</c>.
/// </summary>
public readonly record struct ControlRef(ControlKind Kind, byte Index, AxisHalf Half = AxisHalf.Full)
{
    public static readonly ControlRef None = default;

    public static ControlRef Button(PadButton b) => new(ControlKind.Button, (byte)b);
    public static ControlRef Axis(PadAxis a, AxisHalf half = AxisHalf.Full) => new(ControlKind.Axis, (byte)a, half);
    public static ControlRef Trigger(PadTrigger t) => new(ControlKind.Trigger, (byte)t);

    /// <summary>True for a full axis (value range −1..1); everything else reads as 0..1.</summary>
    public bool IsSigned => Kind == ControlKind.Axis && Half == AxisHalf.Full;

    /// <summary>Reads the control value: −1..1 for full axes, 0..1 for everything else.</summary>
    public float Read(in PadState s) => Kind switch
    {
        ControlKind.Button => s.IsPressed(Index) ? 1f : 0f,
        ControlKind.Axis => Half switch
        {
            AxisHalf.Positive => Math.Max(0f, s.Axes[Index]),
            AxisHalf.Negative => Math.Max(0f, -s.Axes[Index]),
            AxisHalf.Unipolar => (s.Axes[Index] + 1f) * 0.5f,
            _ => s.Axes[Index],
        },
        ControlKind.Trigger => Index == 0 ? s.LeftTrigger : s.RightTrigger,
        _ => 0f,
    };

    /// <summary>Removes the control's contribution from the state (sets it to rest).</summary>
    public void Clear(ref PadState s)
    {
        switch (Kind)
        {
            case ControlKind.Button:
                s.Set(Index, false);
                break;
            case ControlKind.Axis:
                var v = s.Axes[Index];
                if (Half is AxisHalf.Full or AxisHalf.Unipolar
                    || (Half == AxisHalf.Positive && v > 0f)
                    || (Half == AxisHalf.Negative && v < 0f))
                {
                    s.Axes[Index] = 0f;
                }
                break;
            case ControlKind.Trigger:
                if (Index == 0) s.LeftTrigger = 0f;
                else s.RightTrigger = 0f;
                break;
        }
    }

    private static readonly Dictionary<string, ControlRef> Aliases = BuildAliases();

    private static Dictionary<string, ControlRef> BuildAliases()
    {
        var d = new Dictionary<string, ControlRef>(StringComparer.OrdinalIgnoreCase);

        void Btn(PadButton b, params string[] names)
        {
            d[b.ToString()] = Button(b);
            foreach (var n in names) d[n] = Button(b);
        }

        Btn(PadButton.South, "a", "cross");
        Btn(PadButton.East, "b", "circle");
        Btn(PadButton.West, "x", "square");
        Btn(PadButton.North, "y", "triangle");
        Btn(PadButton.LeftShoulder, "lb", "l1");
        Btn(PadButton.RightShoulder, "rb", "r1");
        Btn(PadButton.Back, "back", "view", "select", "share", "create");
        Btn(PadButton.Start, "start", "menu", "options");
        Btn(PadButton.LeftStick, "ls", "l3");
        Btn(PadButton.RightStick, "rs", "r3");
        Btn(PadButton.Guide, "guide", "home", "ps", "xbox");
        Btn(PadButton.DpadUp, "dpad_up", "up");
        Btn(PadButton.DpadDown, "dpad_down", "down");
        Btn(PadButton.DpadLeft, "dpad_left", "left");
        Btn(PadButton.DpadRight, "dpad_right", "right");
        Btn(PadButton.Touchpad, "touchpad", "touch");
        Btn(PadButton.Misc, "misc", "mic", "capture");
        Btn(PadButton.Paddle1, "paddle1", "p1");
        Btn(PadButton.Paddle2, "paddle2", "p2");
        Btn(PadButton.Paddle3, "paddle3", "p3");
        Btn(PadButton.Paddle4, "paddle4", "p4");
        for (var i = 0; i < PadState.ButtonCount; i++)
            d["button" + i] = new ControlRef(ControlKind.Button, (byte)i);

        void Ax(PadAxis a, params string[] names)
        {
            foreach (var n in names.Append(a.ToString()))
            {
                d[n] = Axis(a);
                d[n + "+"] = Axis(a, AxisHalf.Positive);
                d[n + "-"] = Axis(a, AxisHalf.Negative);
                d[n + "~"] = Axis(a, AxisHalf.Unipolar);
            }
        }

        Ax(PadAxis.LeftX, "lx");
        Ax(PadAxis.LeftY, "ly");
        Ax(PadAxis.RightX, "rx");
        Ax(PadAxis.RightY, "ry");
        Ax(PadAxis.Aux0, "aux0");
        Ax(PadAxis.Aux1, "aux1");
        Ax(PadAxis.Aux2, "aux2");
        Ax(PadAxis.Aux3, "aux3");

        foreach (var n in new[] { "lt", "l2", "LeftTrigger" }) d[n] = Trigger(PadTrigger.Left);
        foreach (var n in new[] { "rt", "r2", "RightTrigger" }) d[n] = Trigger(PadTrigger.Right);

        d["none"] = None;
        return d;
    }

    public static bool TryParse(string? text, out ControlRef control)
    {
        control = None;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        if (text.StartsWith("macro:", StringComparison.OrdinalIgnoreCase))
        {
            control = new ControlRef(ControlKind.Macro, 0);
            return text.Length > "macro:".Length;
        }
        return Aliases.TryGetValue(text, out control);
    }

    public static ControlRef Parse(string text) =>
        TryParse(text, out var c) ? c : throw new FormatException($"Unknown control '{text}'.");

    /// <summary>Canonical profile name; <see cref="Parse"/> round-trips it. Macros return "macro".</summary>
    public string ToName() => Kind switch
    {
        ControlKind.Button => (PadButton)Index switch
        {
            PadButton.South => "a",
            PadButton.East => "b",
            PadButton.West => "x",
            PadButton.North => "y",
            PadButton.LeftShoulder => "lb",
            PadButton.RightShoulder => "rb",
            PadButton.Back => "back",
            PadButton.Start => "start",
            PadButton.LeftStick => "ls",
            PadButton.RightStick => "rs",
            PadButton.Guide => "guide",
            PadButton.DpadUp => "dpad_up",
            PadButton.DpadDown => "dpad_down",
            PadButton.DpadLeft => "dpad_left",
            PadButton.DpadRight => "dpad_right",
            PadButton.Touchpad => "touchpad",
            PadButton.Misc => "misc",
            PadButton.Paddle1 => "paddle1",
            PadButton.Paddle2 => "paddle2",
            PadButton.Paddle3 => "paddle3",
            PadButton.Paddle4 => "paddle4",
            _ => "button" + Index,
        },
        ControlKind.Axis => (PadAxis)Index switch
        {
            PadAxis.LeftX => "lx",
            PadAxis.LeftY => "ly",
            PadAxis.RightX => "rx",
            PadAxis.RightY => "ry",
            _ => "aux" + (Index - (int)PadAxis.Aux0),
        } + Half switch
        {
            AxisHalf.Positive => "+",
            AxisHalf.Negative => "-",
            AxisHalf.Unipolar => "~",
            _ => "",
        },
        ControlKind.Trigger => Index == 0 ? "lt" : "rt",
        ControlKind.Macro => "macro",
        _ => "none",
    };

    /// <summary>Every parseable control except macros and none: buttons, axes (full, halves, unipolar), triggers.</summary>
    public static IReadOnlyList<ControlRef> All { get; } = BuildAll();

    private static ControlRef[] BuildAll()
    {
        var list = new List<ControlRef>();
        for (var i = 0; i < PadState.ButtonCount; i++) list.Add(new ControlRef(ControlKind.Button, (byte)i));
        list.Add(Trigger(PadTrigger.Left));
        list.Add(Trigger(PadTrigger.Right));
        for (var i = 0; i < PadState.AxisCount; i++)
        {
            foreach (var half in Enum.GetValues<AxisHalf>()) list.Add(new ControlRef(ControlKind.Axis, (byte)i, half));
        }
        return list.ToArray();
    }

    [ExcludeFromCodeCoverage]
    public override string ToString() => Kind switch
    {
        ControlKind.Button => ((PadButton)Index).ToString(),
        ControlKind.Axis => ((PadAxis)Index) + Half switch
        {
            AxisHalf.Positive => "+",
            AxisHalf.Negative => "-",
            AxisHalf.Unipolar => "~",
            _ => "",
        },
        ControlKind.Trigger => ((PadTrigger)Index) + "Trigger",
        ControlKind.Macro => "macro",
        _ => "none",
    };
}
