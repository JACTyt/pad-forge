namespace PadForge.App.Services;

/// <summary>Short contextual help for the "?" button (Ukrainian / English).</summary>
public static class PageHelp
{
    public enum Topic
    {
        Devices,
        DeviceEmulation,
        KeyboardEditor,
        Tester,
        Profiles,
        ProfileEditor,
        Drivers,
        Settings,
    }

    public static (string Title, string Body) Get(Topic topic) =>
        L.Language == "en" ? En[topic] : Uk[topic];

    private static readonly Dictionary<Topic, (string, string)> Uk = new()
    {
        [Topic.Devices] = ("Пристрої",
            "Рядок ліворуч = контролер (або клавіатура й миша). Перемикач вмикає емуляцію одразу.\n" +
            "Зелена смужка — емуляція працює, помаранчева — чекає на пристрій.\n" +
            "⇄ — яким контролером його бачить гра; ⚙ — активний профіль; ✨ — профіль увімкнувся сам для гри.\n\n" +
            "Контролер, який Windows бачить двічі (XInput і DirectInput), показано одним рядком; " +
            "вхід обирається на вкладці «Емуляція». Віртуальні пади PadForge у списку не з’являються."),
        [Topic.DeviceEmulation] = ("Емуляція",
            "Оберіть, яким контролером пристрій бачитиме гра (наведіть на плитку — підказка):\n" +
            "Xbox 360 — найсумісніший; Xbox Series X|S — експериментально (Xbox 360 з ID Series); " +
            "DualShock 4 — значки PlayStation; DualSense і Switch 2 Pro — потрібен VIIPER.\n\n" +
            "«Модель» (експериментально) — під яким конкретним контролером (VID:PID) пад бачать Steam та ігри.\n" +
            "«Приховати оригінал» — ігри не бачитимуть фізичний контролер ні через XInput, ні через DirectInput (потрібен HidHide).\n" +
            "Порядок запуску: спершу PadForge з приховуванням, потім Steam і гра. Програми, запущені раніше (зазвичай Steam), " +
            "бачать оригінал, доки їх не перезапустити або не перепідключити геймпад."),
        [Topic.KeyboardEditor] = ("Клавіші",
            "«Призначити…» → натисніть клавішу, кнопку миші або прокрутіть колесо. Кілька клавіш на одну кнопку — можна.\n\n" +
            "Миша керує обраним стіком. Камера «пливе» — зменште anti-deadzone; дрібні рухи не працюють — збільште.\n\n" +
            "F8 — пауза. Ctrl+Alt+Shift+Backspace — аварійне вимкнення (завжди працює)."),
        [Topic.Tester] = ("Тест",
            "Ліворуч — що надходить від контролера, праворуч — що бачить гра після профілю.\n" +
            "Low / High — тест моторів вібрації (вимикається сам через 2 с)."),
        [Topic.Profiles] = ("Профілі",
            "Профіль — перепризначення кнопок, стіки, вібрація й автоперемикання.\n" +
            "● — застосувати до цього пристрою. ✎ — редагувати (вкладка «Маппінг»).\n" +
            "✨ — профіль вмикається сам, коли запущена вказана гра.\n\n" +
            "🌐 Глобальний — доступний усім геймпадам. 📌 Лише ця модель — бачать тільки такі самі контролери. Клік по позначці перемикає.\n" +
            "Один профіль можна застосувати до кількох геймпадів — тоді біля нього видно, хто ще його використовує.\n" +
            "У клавіатури й миші свої профілі (які клавіші що натискають); з геймпадними вони не змішуються.\n" +
            "Геймпади й клавіатуру можна емулювати одночасно.\n\n" +
            "Профілі — звичайні JSON-файли: ними можна ділитися (імпорт / папка)."),
        [Topic.ProfileEditor] = ("Маппінг",
            "Клікніть кнопку на малюнку → праворуч оберіть, що її натискає, або «Навчити» і натисніть на контролері.\n" +
            "Значок на кнопці — вона перепризначена; зелена — натиснута зараз.\n\n" +
            "Вкладки: стіки (deadzone і криві з графіком), вібрація, автоперемикання (.exe ігор).\n" +
            "Не забудьте «Зберегти»."),
        [Topic.Drivers] = ("Драйвери",
            "ViGEmBus — обов’язковий (Xbox 360, DualShock 4, Xbox Series X|S).\n" +
            "VIIPER — для DualSense і Switch 2 Pro (winget install Alia5.VIIPER).\n" +
            "HidHide — щоб ховати оригінал від ігор.\n\n" +
            "«Аварійно відновити» — якщо контролер зник для всіх програм."),
        [Topic.Settings] = ("Налаштування",
            "Тема й мова застосовуються одразу, емуляція не переривається.\n" +
            "Частота опитування: 1000 Гц — мінімальна затримка, 250–500 Гц — економніше."),
    };

    private static readonly Dictionary<Topic, (string, string)> En = new()
    {
        [Topic.Devices] = ("Devices",
            "A row on the left = a controller (or the keyboard & mouse). The switch turns emulation on right away.\n" +
            "Green bar — emulating, orange — waiting for the device.\n" +
            "⇄ — which controller the game sees; ⚙ — active profile; ✨ — a profile switched on by itself for a game.\n\n" +
            "A controller Windows exposes twice (XInput and DirectInput) is one row; pick the input on the \"Emulation\" tab. " +
            "PadForge's own virtual pads never show up here."),
        [Topic.DeviceEmulation] = ("Emulation",
            "Choose which controller the game will see (hover a tile for details):\n" +
            "Xbox 360 — most compatible; Xbox Series X|S — experimental (Xbox 360 with the Series ID); " +
            "DualShock 4 — PlayStation prompts; DualSense and Switch 2 Pro — need VIIPER.\n\n" +
            "\"Model\" (experimental) — which specific controller (VID:PID) Steam and games see.\n" +
            "\"Hide the original\" — games won't see the physical controller via XInput or DirectInput (needs HidHide).\n" +
            "Start-up order: PadForge with hiding first, then Steam and the game. Programs started earlier (usually Steam) " +
            "keep seeing the original until restarted or the controller is re-plugged."),
        [Topic.KeyboardEditor] = ("Keys",
            "\"Assign…\" → press a key or mouse button, or scroll the wheel. Several keys per button are fine.\n\n" +
            "The mouse drives the chosen stick. Camera drifts — lower anti-deadzone; small moves ignored — raise it.\n\n" +
            "F8 — pause. Ctrl+Alt+Shift+Backspace — emergency off (always works)."),
        [Topic.Tester] = ("Test",
            "Left — what comes from the controller, right — what the game sees after the profile.\n" +
            "Low / High — test the rumble motors (stops by itself after 2 s)."),
        [Topic.Profiles] = ("Profiles",
            "A profile = button remapping, sticks, rumble and auto-switching.\n" +
            "● — apply to this device. ✎ — edit (\"Mapping\" tab).\n" +
            "✨ — the profile turns on by itself when the listed game runs.\n\n" +
            "🌐 Global — available to every gamepad. 📌 This model only — seen only by identical controllers. Click the badge to switch.\n" +
            "One profile can be used by several gamepads — the list shows who else uses it.\n" +
            "The keyboard & mouse have their own profiles (which keys press what); they never mix with gamepad ones.\n" +
            "Gamepads and the keyboard can be emulated at the same time.\n\n" +
            "Profiles are plain JSON files you can share (import / folder)."),
        [Topic.ProfileEditor] = ("Mapping",
            "Click a button on the picture → choose on the right what presses it, or \"Learn\" and press it on the controller.\n" +
            "A badge means the button is remapped; green means it's pressed right now.\n\n" +
            "Tabs: sticks (deadzones and curves with a graph), rumble, auto-switch (game .exe).\n" +
            "Don't forget to \"Save\"."),
        [Topic.Drivers] = ("Drivers",
            "ViGEmBus — required (Xbox 360, DualShock 4, Xbox Series X|S).\n" +
            "VIIPER — for DualSense and Switch 2 Pro (winget install Alia5.VIIPER).\n" +
            "HidHide — to hide the original from games.\n\n" +
            "\"Emergency restore\" — if a controller vanished for all programs."),
        [Topic.Settings] = ("Settings",
            "Theme and language apply instantly; emulation is not interrupted.\n" +
            "Polling rate: 1000 Hz — lowest latency, 250–500 Hz — lighter on CPU."),
    };
}
