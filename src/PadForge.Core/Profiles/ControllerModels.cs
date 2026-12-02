namespace PadForge.Core.Profiles;

/// <summary>
/// A specific controller model a virtual pad can present itself as: its USB VID:PID (what Steam, SDL and games use to
/// recognise a controller) on top of a protocol PadForge already emulates (<see cref="Kind"/>).
/// </summary>
public sealed record PadModel(VirtualPadKind Kind, ushort Vid, ushort Pid, string Name)
{
    public string VidPid => $"{Vid:X4}:{Pid:X4}";
}

/// <summary>
/// Known controller models by protocol family (from SDL's controller_list.h). Only same-protocol models are offered:
/// an Xbox 360 virtual pad may pose as any XInput-class pad, a DualShock 4 as any DS4-class pad — never across
/// protocols, where Steam/SDL would expect reports the virtual pad cannot send. Experimental: games and Windows may
/// still treat some IDs differently.
/// </summary>
public static partial class ControllerModels
{
    /// <summary>Xbox Series X|S identity, presented over the Xbox 360 (XInput) protocol.</summary>
    public static readonly PadModel XboxSeries = new(VirtualPadKind.Xbox360, 0x045E, 0x0B12, "Xbox Series X Controller");

    /// <summary>Models that can be emulated with <paramref name="kind"/>'s protocol (empty when the kind has no choice).</summary>
    public static IReadOnlyList<PadModel> For(VirtualPadKind kind) =>
        Known.Where(m => m.Kind == kind).OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>The stock identity of a kind (what it uses when no model is chosen).</summary>
    public static (ushort Vid, ushort Pid)? DefaultId(VirtualPadKind kind) => kind switch
    {
        VirtualPadKind.Xbox360 => (0x045E, 0x028E),
        VirtualPadKind.DualShock4 => (0x054C, 0x05C4),
        VirtualPadKind.XboxSeries => (XboxSeries.Vid, XboxSeries.Pid),
        VirtualPadKind.Switch2Pro => (0x057E, 0x2069),
        _ => null,
    };

    /// <summary>True when <paramref name="model"/> may be used for a virtual pad of <paramref name="kind"/>.</summary>
    public static bool IsCompatible(VirtualPadKind kind, PadModel? model) =>
        model is null || (model.Kind == kind && Known.Any(k => k.Vid == model.Vid && k.Pid == model.Pid));
}
