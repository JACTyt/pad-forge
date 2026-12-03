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
            "Гра бачить не ваш контролер, а віртуальний від PadForge: фізичний пристрій (або клавіатура й миша) → PadForge (маппінг, криві) → віртуальний Xbox 360 / Xbox Series X|S / DualShock 4 / DualSense / Switch 2 Pro → гра. Вібрація йде назад."),
        new("Play", "Швидкий старт",
            "1. «Драйвери»: ViGEmBus має бути встановлений.\n" +
            "2. «Пристрої»: увімкніть перемикач навпроти контролера.\n" +
            "3. Грайте. Вибір запам’ятовується — наступного разу емуляція стартує сама."),
        new("GamepadVariantOutline", "Сторінка контролера",
            "Оберіть контролер у списку ліворуч:\n" +
            "⇄ Емуляція — яким контролером бачить гра, модель, вхід, приховування;\n" +
            "🎮 Маппінг — вибір профілю й що яка кнопка робить;\n" +
            "📄 Профілі — глобальні й для цієї моделі, спільні для кількох геймпадів;\n" +
            "〰 Тест — фізичний стан поруч із тим, що бачить гра, і тест вібрації."),
        new("AutoFix", "Автоперемикання",
            "У маппінгу профілю, вкладка «Автоперемикання», додайте .exe гри — профіль вмикатиметься сам, коли гра активна."),
        new("AlertCircleOutline", "Контролер видно двічі?",
            "Windows показує деякі пади і через XInput, і через DirectInput — PadForge об’єднує їх в один рядок. На вкладці «Емуляція» → «Вхід»: XInput — аналогові тригери й вібрація (рекомендовано); DirectInput — для падів без XInput."),
        new("EyeOffOutline", "Гра бачить два контролери?",
            "Увімкніть «Приховати оригінал» (потрібен HidHide) — PadForge сховає фізичний пад і для XInput, і для DirectInput. " +
            "Порядок: спершу PadForge з приховуванням, потім Steam і гра. Якщо Steam уже був запущений — повністю вийдіть зі Steam (Steam → Вихід) " +
            "і запустіть знову, або перепідключіть геймпад."),
        new("KeyboardOutline", "Клавіатура й миша",
            "Рядок «Клавіатура й миша» → вкладка «Клавіші». WASD — стік, миша — правий стік. Свої профілі, окремі від геймпадних. F8 — пауза, Ctrl+Alt+Shift+Backspace — аварійне вимкнення."),
        new("GamepadSquareOutline", "PS5, Switch 2 і Xbox Series",
            "DualSense і Switch 2 Pro — через VIIPER (winget install Alia5.VIIPER). Xbox Series X|S — експериментально: Xbox 360 з ідентифікатором Series (справжньої емуляції Xbox One/Series для Windows немає)."),
        new("Power", "Фон і трей",
            "Закриття вікна згортає в трей — емуляція працює далі. «Вихід» у треї зупиняє все."),
    ];

    private static readonly HelpSection[] En =
    [
        new("SwapHorizontal", "How it works",
            "The game sees a virtual controller from PadForge, not yours: physical device (or keyboard & mouse) → PadForge (mapping, curves) → virtual Xbox 360 / Xbox Series X|S / DualShock 4 / DualSense / Switch 2 Pro → game. Rumble travels back."),
        new("Play", "Quick start",
            "1. \"Drivers\": ViGEmBus must be installed.\n" +
            "2. \"Devices\": turn on the switch next to your controller.\n" +
            "3. Play. Your choice is remembered — next time emulation starts by itself."),
        new("GamepadVariantOutline", "Controller page",
            "Pick a controller in the list on the left:\n" +
            "⇄ Emulation — which controller the game sees, model, input, hiding;\n" +
            "🎮 Mapping — choose the profile and what each button does;\n" +
            "📄 Profiles — global or for this model, shared by several pads;\n" +
            "〰 Test — physical state next to what the game sees, rumble test."),
        new("AutoFix", "Auto-switch",
            "In a profile's mapping, \"Auto-switch\" tab, add the game's .exe — the profile turns on by itself while the game is active."),
        new("AlertCircleOutline", "Controller listed twice?",
            "Windows exposes some pads via both XInput and DirectInput — PadForge merges them into one row. On \"Emulation\" → \"Input\": XInput has analog triggers and rumble (recommended); DirectInput is for pads without XInput."),
        new("EyeOffOutline", "Game sees two controllers?",
            "Turn on \"Hide the original\" (needs HidHide) — PadForge hides the physical pad from both XInput and DirectInput. " +
            "Order: PadForge with hiding first, then Steam and the game. If Steam was already running, fully quit it (Steam → Exit) " +
            "and start it again, or re-plug the controller."),
        new("KeyboardOutline", "Keyboard and mouse",
            "\"Keyboard + mouse\" row → \"Keys\" tab. WASD — stick, mouse — right stick. Its own profiles, separate from gamepad ones. F8 — pause, Ctrl+Alt+Shift+Backspace — emergency off."),
        new("GamepadSquareOutline", "PS5, Switch 2 and Xbox Series",
            "DualSense and Switch 2 Pro — via VIIPER (winget install Alia5.VIIPER). Xbox Series X|S — experimental: an Xbox 360 pad with the Series ID (no true Xbox One/Series emulation exists for Windows)."),
        new("Power", "Background and tray",
            "Closing the window minimizes to tray — emulation keeps running. \"Exit\" in the tray stops everything."),
    ];
}
