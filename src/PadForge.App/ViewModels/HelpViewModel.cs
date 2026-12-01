using PadForge.App.Services;

namespace PadForge.App.ViewModels;

public sealed record HelpSection(string Icon, string Title, string Body)
{
    public Avalonia.Media.Geometry? IconGeometry => Icons.Get(Icon);
}

/// <summary>Built-in tutorial. Shown automatically on first launch.</summary>
public sealed class HelpViewModel : PageViewModel
{
    public override string Title => L.T("Довідка");

    public override Avalonia.Media.Geometry? Icon => Icons.Get("HelpCircleOutline");

    public IReadOnlyList<HelpSection> Sections { get; } = L.Language == "en" ? En : Uk;

    private static readonly HelpSection[] Uk =
    [
        new("SwapHorizontal", "Як це працює",
            "Гра бачить не ваш контролер, а віртуальний від PadForge: фізичний пристрій → PadForge (маппінг, криві) → віртуальний Xbox 360 / DualShock 4 / DualSense → гра. Вібрація йде назад."),
        new("Play", "Швидкий старт",
            "1. «Драйвери»: ViGEmBus має бути встановлений.\n" +
            "2. «Пристрої»: увімкніть перемикач на плитці контролера.\n" +
            "3. Грайте. Вибір запам’ятовується."),
        new("GamepadVariantOutline", "Сторінка пристрою",
            "Клік по плитці відкриває пристрій:\n" +
            "⇄ Емуляція — яким контролером бачить гра;\n" +
            "🎮 Маппінг — що яка кнопка робить;\n" +
            "📄 Профілі — набори маппінгу, автоперемикання за грою;\n" +
            "〰 Тест — живий стан."),
        new("AutoFix", "Автоперемикання",
            "У маппінгу профілю, вкладка «Автоперемикання», додайте .exe гри — профіль вмикатиметься сам, коли гра активна."),
        new("AlertCircleOutline", "Контролер видно двічі?",
            "Це нормально: той самий пристрій через XInput і DirectInput. Емулюйте один. XInput — простіше; DirectInput — якщо треба ховати оригінал."),
        new("KeyboardOutline", "Клавіатура й миша",
            "Плитка «Клавіатура й миша» → вкладка «Клавіші». WASD — стік, миша — правий стік. F8 — пауза, Ctrl+Alt+Shift+Backspace — аварійне вимкнення."),
        new("GamepadSquareOutline", "PS5 і Xbox Series",
            "DualSense — через VIIPER (winget install Alia5.VIIPER). Xbox One/Series віртуально поки неможливий (закритий протокол GIP) — використовуйте Xbox 360. Як фізичні контролери обидва вже працюють."),
        new("Power", "Фон і трей",
            "Закриття вікна згортає в трей — емуляція працює далі. «Вихід» у треї зупиняє все."),
    ];

    private static readonly HelpSection[] En =
    [
        new("SwapHorizontal", "How it works",
            "The game sees a virtual controller from PadForge, not yours: physical device → PadForge (mapping, curves) → virtual Xbox 360 / DualShock 4 / DualSense → game. Rumble travels back."),
        new("Play", "Quick start",
            "1. \"Drivers\": ViGEmBus must be installed.\n" +
            "2. \"Devices\": turn on the switch on your controller's tile.\n" +
            "3. Play. Your choice is remembered."),
        new("GamepadVariantOutline", "Device page",
            "Click a tile to open the device:\n" +
            "⇄ Emulation — which controller the game sees;\n" +
            "🎮 Mapping — what each button does;\n" +
            "📄 Profiles — mapping sets, auto-switch per game;\n" +
            "〰 Test — live state."),
        new("AutoFix", "Auto-switch",
            "In a profile's mapping, \"Auto-switch\" tab, add the game's .exe — the profile turns on by itself while the game is active."),
        new("AlertCircleOutline", "Controller listed twice?",
            "Normal: the same device via XInput and DirectInput. Emulate one. XInput is simpler; DirectInput if you need to hide the original."),
        new("KeyboardOutline", "Keyboard and mouse",
            "\"Keyboard + mouse\" tile → \"Keys\" tab. WASD — stick, mouse — right stick. F8 — pause, Ctrl+Alt+Shift+Backspace — emergency off."),
        new("GamepadSquareOutline", "PS5 and Xbox Series",
            "DualSense — via VIIPER (winget install Alia5.VIIPER). A virtual Xbox One/Series isn't possible yet (closed GIP protocol) — use Xbox 360. Both already work as physical controllers."),
        new("Power", "Background and tray",
            "Closing the window minimizes to tray — emulation keeps running. \"Exit\" in the tray stops everything."),
    ];
}
