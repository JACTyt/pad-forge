using PadForge.Core;
using PadForge.Core.Profiles;

namespace PadForge.App.Services;

/// <summary>
/// Labels and chip positions of target controls on the schematic gamepad (canvas 540×300, chip 64×40).
/// Xbox: left stick top-left, D-pad bottom-left. PlayStation: D-pad top-left, sticks bottom, touchpad in the middle.
/// </summary>
public static class PadLayout
{
    public const double Width = 540;
    public const double Height = 300;
    public const double ChipWidth = 64;
    public const double ChipHeight = 40;

    public static bool IsSony(VirtualPadKind kind) => kind is VirtualPadKind.DualShock4 or VirtualPadKind.DualSense;

    /// <summary>Nintendo layout: Xbox-like body, but A right / B bottom, L/R/ZL/ZR, −/+, Home, Capture, GL/GR.</summary>
    public static bool IsNintendo(VirtualPadKind kind) => kind == VirtualPadKind.Switch2Pro;

    public static (string Label, double X, double Y) Describe(VirtualPadKind kind, ControlRef target)
    {
        var sony = IsSony(kind);

        var nintendo = IsNintendo(kind);
        if (target.Kind == ControlKind.Trigger)
            return target.Index == 0
                ? (sony ? "L2" : nintendo ? "ZL" : "LT", 40, 0)
                : (sony ? "R2" : nintendo ? "ZR" : "RT", 436, 0);

        if (target.Kind == ControlKind.Axis)
        {
            var label = (PadAxis)target.Index switch
            {
                PadAxis.LeftX => L.T("Лівий стік X"),
                PadAxis.LeftY => L.T("Лівий стік Y"),
                PadAxis.RightX => L.T("Правий стік X"),
                PadAxis.RightY => L.T("Правий стік Y"),
                _ => target.ToName(),
            };
            return (label, 0, 0);
        }

        var b = (PadButton)target.Index;
        if (sony)
        {
            return b switch
            {
                PadButton.LeftShoulder => ("L1", 40, 48),
                PadButton.RightShoulder => ("R1", 436, 48),
                PadButton.Back => (kind == VirtualPadKind.DualSense ? "Create" : "Share", 150, 64),
                PadButton.Start => ("Options", 326, 64),
                PadButton.Touchpad => (L.T("Тачпад"), 238, 80),
                PadButton.Guide => ("PS", 238, 150),
                PadButton.Misc => ("Mic", 238, 196),
                PadButton.DpadUp => ("↑", 80, 96),
                PadButton.DpadLeft => ("←", 24, 138),
                PadButton.DpadRight => ("→", 136, 138),
                PadButton.DpadDown => ("↓", 80, 180),
                PadButton.North => ("△", 408, 96),
                PadButton.West => ("□", 352, 138),
                PadButton.East => ("○", 464, 138),
                PadButton.South => ("✕", 408, 180),
                PadButton.LeftStick => ("L3", 150, 214),
                PadButton.RightStick => ("R3", 326, 214),
                _ => (target.ToName(), 0, 0),
            };
        }

        if (nintendo)
        {
            return b switch
            {
                PadButton.LeftShoulder => ("L", 40, 48),
                PadButton.RightShoulder => ("R", 436, 48),
                PadButton.Guide => ("Home", 238, 58),
                PadButton.Back => ("−", 168, 110),
                PadButton.Start => ("+", 308, 110),
                PadButton.Misc => ("Capture", 238, 110),
                PadButton.Paddle1 => ("GL", 24, 250),
                PadButton.Paddle2 => ("GR", 452, 250),
                PadButton.North => ("X", 408, 92),
                PadButton.West => ("Y", 352, 134),
                PadButton.East => ("A", 464, 134),
                PadButton.South => ("B", 408, 176),
                _ => Xbox(b, target),
            };
        }
        return Xbox(b, target);
    }

    private static (string Label, double X, double Y) Xbox(PadButton b, ControlRef target)
    {
        return b switch
        {
            PadButton.LeftShoulder => ("LB", 40, 48),
            PadButton.RightShoulder => ("RB", 436, 48),
            PadButton.Guide => ("Guide", 238, 58),
            PadButton.Back => ("Back", 168, 110),
            PadButton.Start => ("Start", 308, 110),
            PadButton.Misc => ("Share", 238, 110),
            PadButton.LeftStick => ("LS", 70, 104),
            PadButton.DpadUp => ("↑", 150, 170),
            PadButton.DpadLeft => ("←", 96, 214),
            PadButton.DpadRight => ("→", 204, 214),
            PadButton.DpadDown => ("↓", 150, 258),
            PadButton.RightStick => ("RS", 300, 214),
            PadButton.North => ("Y", 408, 92),
            PadButton.West => ("X", 352, 134),
            PadButton.East => ("B", 464, 134),
            PadButton.South => ("A", 408, 176),
            _ => (target.ToName(), 0, 0),
        };
    }
}
