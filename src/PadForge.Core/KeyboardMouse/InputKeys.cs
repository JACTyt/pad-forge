namespace PadForge.Core.KeyboardMouse;

/// <summary>Key names used in keyboard layouts ↔ Windows virtual-key codes (+ pseudo codes for the wheel).</summary>
public static class InputKeys
{
    public const int WheelUp = 0x1001;
    public const int WheelDown = 0x1002;

    private static readonly Dictionary<string, int> ByName = Build();
    private static readonly Dictionary<int, string> ByCode = ByName.GroupBy(p => p.Value).ToDictionary(g => g.Key, g => g.First().Key);

    public static IReadOnlyCollection<string> Names => ByName.Keys;

    private static Dictionary<string, int> Build()
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["MouseLeft"] = 0x01, ["MouseRight"] = 0x02, ["MouseMiddle"] = 0x04, ["MouseX1"] = 0x05, ["MouseX2"] = 0x06,
            ["WheelUp"] = WheelUp, ["WheelDown"] = WheelDown,
            ["Backspace"] = 0x08, ["Tab"] = 0x09, ["Enter"] = 0x0D, ["Pause"] = 0x13, ["CapsLock"] = 0x14,
            ["Escape"] = 0x1B, ["Space"] = 0x20, ["PageUp"] = 0x21, ["PageDown"] = 0x22, ["End"] = 0x23, ["Home"] = 0x24,
            ["Left"] = 0x25, ["Up"] = 0x26, ["Right"] = 0x27, ["Down"] = 0x28,
            ["Insert"] = 0x2D, ["Delete"] = 0x2E,
            ["LeftShift"] = 0xA0, ["RightShift"] = 0xA1, ["LeftCtrl"] = 0xA2, ["RightCtrl"] = 0xA3,
            ["LeftAlt"] = 0xA4, ["RightAlt"] = 0xA5,
            ["NumLock"] = 0x90, ["ScrollLock"] = 0x91,
            ["Semicolon"] = 0xBA, ["Plus"] = 0xBB, ["Comma"] = 0xBC, ["Minus"] = 0xBD, ["Period"] = 0xBE,
            ["Slash"] = 0xBF, ["Tilde"] = 0xC0, ["OpenBracket"] = 0xDB, ["Backslash"] = 0xDC, ["CloseBracket"] = 0xDD,
            ["Quote"] = 0xDE,
            ["NumPadMultiply"] = 0x6A, ["NumPadAdd"] = 0x6B, ["NumPadSubtract"] = 0x6D, ["NumPadDecimal"] = 0x6E,
            ["NumPadDivide"] = 0x6F,
        };
        for (var c = 'A'; c <= 'Z'; c++) d[c.ToString()] = c;
        for (var i = 0; i <= 9; i++)
        {
            d["D" + i] = 0x30 + i;
            d["NumPad" + i] = 0x60 + i;
        }
        for (var i = 1; i <= 24; i++) d["F" + i] = 0x6F + i;
        return d;
    }

    public static bool TryGetCode(string? name, out int code)
    {
        code = 0;
        return name is not null && ByName.TryGetValue(name.Trim(), out code);
    }

    public static string? NameOf(int code) => ByCode.GetValueOrDefault(code);

    public static bool IsMouse(int code) => code is >= 0x01 and <= 0x06 and not 0x03 || code is WheelUp or WheelDown;
}
