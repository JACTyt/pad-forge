namespace PadForge.App.Services;

/// <summary>Short contextual help for the "?" button of each screen (Ukrainian / English).</summary>
public static class PageHelp
{
    public enum Topic
    {
        Devices,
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
            "Тут усі знайдені контролери, а також клавіатура з мишею.\n\n" +
            "• «Емулювати як» — яким контролером PadForge представиться грі (Xbox 360 — найсумісніший).\n" +
            "• «Профіль» — що яка кнопка робить. «За замовчуванням» — кнопки як є.\n" +
            "• «Приховати оригінал» — гра не бачитиме фізичний контролер (потрібен HidHide, лише для DirectInput).\n" +
            "• Перемикач «Емуляція» вмикає віртуальний контролер. Вибір запам’ятовується й відновлюється при наступному підключенні.\n\n" +
            "Якщо контролер видно двічі (XInput і DirectInput) — це той самий пристрій: емулюйте лише один.\n" +
            "Рядок стану показує тип віртуального контролера, активний профіль і затримку."),
        [Topic.KeyboardEditor] = ("Клавіатура й миша",
            "Ліворуч — кнопки віртуального геймпада. «Призначити…» → натисніть клавішу, кнопку миші або прокрутіть колесо. Одну кнопку можуть натискати кілька клавіш; ✕ очищає.\n\n" +
            "Миша: оберіть стік, яким керує рух. Чутливість — швидкість повороту камери. Anti-deadzone долає мертву зону гри: якщо камера «пливе» — зменшіть, якщо дрібні рухи не працюють — збільште. Згладжування прибирає ривки.\n\n" +
            "Пауза (типово F8) вмикає/вимикає емуляцію клавіатури.\n" +
            "Аварійне вимкнення: Ctrl+Alt+Shift+Backspace — працює завжди й не перепризначається.\n\n" +
            "Після «Зберегти» зміни застосовуються протягом секунди, навіть у грі."),
        [Topic.Tester] = ("Тестер",
            "Живий стан контролера, що емулюється.\n\n" +
            "• «Фізичний» — що надходить від вашого контролера.\n" +
            "• «Віртуальний» — що бачить гра після профілю (перепризначення, deadzone, криві).\n\n" +
            "Якщо фізичний реагує, а віртуальний ні — перевірте профіль. Кнопки Rumble перевіряють вібрацію фізичного контролера (вимикається сама через 2 с).\n" +
            "Затримка маппінгу — час обробки одного кадру в PadForge (зазвичай соті частки мс)."),
        [Topic.Profiles] = ("Профілі",
            "Профіль — набір правил: які фізичні кнопки на які віртуальні, deadzone і криві стіків, сила вібрації, колір lightbar, автоперемикання за грою.\n\n" +
            "• «Новий» створює профіль і відкриває редактор.\n" +
            "• «Редагувати» — візуальний редактор; «JSON» — відкрити файл у текстовому редакторі.\n" +
            "• «Імпорт…» — додати профілі, якими з вами поділилися; файли лежать у папці профілів (один файл — один профіль).\n\n" +
            "Профіль призначається пристрою на екрані «Пристрої» або вмикається сам, коли запускається гра з вкладки «Автоперемикання»."),
        [Topic.ProfileEditor] = ("Редактор профілю",
            "«Кнопки й осі»: клікніть кнопку на схемі — праворуч оберіть, який фізичний контрол її натискає, або натисніть «Навчити» і натисніть кнопку на контролері. Підсвічені рамкою — змінені, зелені — натиснуті зараз. «—» означає вимкнено.\n" +
            "Поріг: для стіка/тригера на кнопку — наскільки сильно треба натиснути.\n\n" +
            "«Стіки й тригери»: deadzone (мертва зона в центрі), зовнішня (де стік вважається повністю відхиленим), крива чутливості. Графік показує відповідь і поточне положення стіка.\n\n" +
            "«Вібрація й LED»: сила моторів і колір lightbar.\n" +
            "«Автоперемикання»: .exe ігор, для яких профіль вмикається автоматично.\n\n" +
            "«Цільовий контролер» лише змінює схему й підписи; тип, яким бачить гра, обирається на екрані «Пристрої»."),
        [Topic.Drivers] = ("Драйвери",
            "• ViGEmBus — обов’язковий: створює віртуальні Xbox 360 і DualShock 4. Без нього емуляція неможлива.\n" +
            "• HidHide — необов’язковий: ховає фізичний контролер від ігор, щоб не було подвійного вводу.\n\n" +
            "«Завантажити…» відкриває сторінку релізів автора драйвера. Після встановлення ViGEmBus перезапустіть PadForge.\n\n" +
            "«Аварійно відновити» повертає видимість усіх контролерів, які сховав PadForge (якщо після збою контролер зник для всіх програм)."),
        [Topic.Settings] = ("Налаштування",
            "• Мова інтерфейсу перемикається одразу, емуляція не переривається.\n" +
            "• «Запускати разом з Windows» — PadForge стартує в трей після входу в систему.\n" +
            "• «Закриття вікна згортає в трей» — інакше закриття вікна завершує програму.\n" +
            "• Частота опитування: 1000 Гц — найменша затримка; 250–500 Гц економлять CPU на слабких ПК.\n\n" +
            "Папка даних містить профілі, налаштування та логи. У portable-версії вона поруч із програмою."),
    };

    private static readonly Dictionary<Topic, (string, string)> En = new()
    {
        [Topic.Devices] = ("Devices",
            "All detected controllers, plus the keyboard and mouse.\n\n" +
            "• \"Emulate as\" — which controller PadForge presents to the game (Xbox 360 is the most compatible).\n" +
            "• \"Profile\" — what each button does. \"Default\" passes buttons through as they are.\n" +
            "• \"Hide the original\" — the game won't see the physical controller (needs HidHide, DirectInput only).\n" +
            "• The \"Emulation\" switch turns the virtual controller on. Your choice is remembered and restored on the next connect.\n\n" +
            "If a controller is listed twice (XInput and DirectInput) it's the same device: emulate only one.\n" +
            "The status line shows the virtual controller type, the active profile and latency."),
        [Topic.KeyboardEditor] = ("Keyboard + mouse",
            "On the left are the virtual gamepad's buttons. \"Assign…\" → press a key or mouse button, or scroll the wheel. Several keys can press one button; ✕ clears.\n\n" +
            "Mouse: choose which stick mouse movement drives. Sensitivity is how fast the camera turns. Anti-deadzone beats the game's deadzone: lower it if the camera drifts, raise it if small movements don't register. Smoothing removes jitter.\n\n" +
            "Pause (F8 by default) turns keyboard emulation on/off.\n" +
            "Emergency off: Ctrl+Alt+Shift+Backspace — always works and cannot be remapped.\n\n" +
            "After \"Save\" changes apply within a second, even in game."),
        [Topic.Tester] = ("Tester",
            "Live state of an emulating controller.\n\n" +
            "• \"Physical\" — what comes from your controller.\n" +
            "• \"Virtual\" — what the game sees after the profile (remapping, deadzones, curves).\n\n" +
            "If physical reacts but virtual doesn't, check the profile. Rumble buttons test the physical controller's motors (they stop by themselves after 2 s).\n" +
            "Mapping latency is PadForge's processing time per frame (usually hundredths of a ms)."),
        [Topic.Profiles] = ("Profiles",
            "A profile is a set of rules: which physical buttons drive which virtual ones, stick deadzones and curves, rumble strength, lightbar color, auto-switching per game.\n\n" +
            "• \"New\" creates a profile and opens the editor.\n" +
            "• \"Edit\" — visual editor; \"JSON\" — open the file in a text editor.\n" +
            "• \"Import…\" — add profiles someone shared with you; files live in the profiles folder (one file — one profile).\n\n" +
            "Assign a profile to a device on the \"Devices\" screen, or let it switch on automatically for games listed on the \"Auto-switch\" tab."),
        [Topic.ProfileEditor] = ("Profile editor",
            "\"Buttons & axes\": click a button on the diagram, then choose on the right which physical control presses it — or click \"Learn\" and press a button on the controller. Outlined chips are changed, green ones are pressed right now. \"—\" means disabled.\n" +
            "Threshold: for a stick/trigger driving a button — how far it must be pressed.\n\n" +
            "\"Sticks & triggers\": deadzone (dead area in the centre), outer (where the stick counts as fully deflected), response curve. The graph shows the response and the current stick position.\n\n" +
            "\"Rumble & LED\": motor strength and lightbar color.\n" +
            "\"Auto-switch\": game .exe files that turn this profile on automatically.\n\n" +
            "\"Target controller\" only changes the diagram and labels; the type the game sees is chosen on the \"Devices\" screen."),
        [Topic.Drivers] = ("Drivers",
            "• ViGEmBus — required: creates virtual Xbox 360 and DualShock 4 controllers. No emulation without it.\n" +
            "• HidHide — optional: hides the physical controller from games to avoid double input.\n\n" +
            "\"Download…\" opens the driver author's releases page. Restart PadForge after installing ViGEmBus.\n\n" +
            "\"Emergency restore\" makes every controller PadForge hid visible again (if a controller vanished for all programs after a crash)."),
        [Topic.Settings] = ("Settings",
            "• The interface language switches instantly; emulation is not interrupted.\n" +
            "• \"Start with Windows\" — PadForge starts in the tray after you sign in.\n" +
            "• \"Closing the window minimizes to tray\" — otherwise closing the window exits the program.\n" +
            "• Polling rate: 1000 Hz gives the lowest latency; 250–500 Hz saves CPU on slower PCs.\n\n" +
            "The data folder holds profiles, settings and logs. In the portable version it sits next to the program."),
    };
}
