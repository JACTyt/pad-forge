using System.Globalization;
using Avalonia.Markup.Xaml;

namespace PadForge.App.Services;

/// <summary>
/// UI localization. Keys are the Ukrainian source strings; <see cref="Strings.En"/> holds English translations.
/// Switching language recreates the window, so strings are resolved once (no live bindings needed).
/// </summary>
public static class L
{
    public static IReadOnlyList<(string Code, string Name)> Languages { get; } = [("uk", "Українська"), ("en", "English")];

    public static string Language { get; private set; } = "uk";

    public static void SetLanguage(string? code)
    {
        Language = code is "uk" or "en" ? code : DefaultLanguage();
        var culture = CultureInfo.GetCultureInfo(Language == "uk" ? "uk-UA" : "en-US");
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    public static string DefaultLanguage() =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName is "uk" or "ru" or "be" ? "uk" : "en";

    /// <summary>Translates a Ukrainian source string.</summary>
    public static string T(string uk) =>
        Language == "en" && Strings.En.TryGetValue(uk, out var en) ? en : uk;

    /// <summary>Translates a Ukrainian format string, then formats it.</summary>
    public static string F(string uk, params object?[] args) => string.Format(CultureInfo.CurrentCulture, T(uk), args);
}

/// <summary>XAML: <c>Text="{l:T 'Пристрої'}"</c>.</summary>
public sealed class TExtension(string text) : MarkupExtension
{
    public string Text { get; } = text;

    public override object ProvideValue(IServiceProvider serviceProvider) => L.T(Text);
}
