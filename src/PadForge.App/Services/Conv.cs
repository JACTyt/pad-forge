using Avalonia.Data.Converters;

namespace PadForge.App.Services;

/// <summary>Small value converters used in XAML.</summary>
public static class Conv
{
    /// <summary>Dims options that are not available yet.</summary>
    public static readonly IValueConverter AvailableOpacity =
        new FuncValueConverter<bool, double>(available => available ? 1.0 : 0.55);
}
