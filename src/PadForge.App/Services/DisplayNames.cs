using PadForge.Core.Profiles;

namespace PadForge.App.Services;

public static class DisplayNames
{
    public static string ToDisplayName(this VirtualPadKind kind) => kind switch
    {
        VirtualPadKind.Xbox360 => "Xbox 360",
        VirtualPadKind.DualShock4 => "DualShock 4",
        VirtualPadKind.DualSense => "DualSense",
        VirtualPadKind.XboxOne => "Xbox One",
        VirtualPadKind.XboxSeries => "Xbox Series X|S",
        VirtualPadKind.Switch2Pro => "Switch 2 Pro",
        VirtualPadKind.GenericDInput => L.T("DirectInput-геймпад"),
        _ => kind.ToString(),
    };

    public static string ApiDisplayName(string api) => api switch
    {
        "xinput" => "XInput",
        "dinput" => "DirectInput",
        "hid" => "HID",
        _ => api,
    };
}
