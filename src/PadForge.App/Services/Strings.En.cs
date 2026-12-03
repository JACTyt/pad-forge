namespace PadForge.App.Services;

/// <summary>English translations keyed by the Ukrainian source string.</summary>
public static partial class Strings
{
    public static readonly Dictionary<string, string> En = new()
    {
        // Tray & app
        ["Показати PadForge"] = "Show PadForge",
        ["Зупинити емуляцію"] = "Stop emulation",
        ["Аварійно відновити приховані пристрої"] = "Emergency restore hidden devices",
        ["Вихід (зупинити емуляцію)"] = "Exit (stop emulation)",
        ["Вихід"] = "Exit",
        ["Закрити інтерфейс (емуляція продовжиться)"] = "Close window (emulation keeps running)",
        ["емуляція вимкнена"] = "emulation off",
        ["Фоновий агент не запустився — емуляція працює всередині вікна і зупиниться при виході."] =
            "The background agent did not start — emulation runs inside the window and stops when you exit.",
        ["Portable-режим"] = "Portable mode",
        ["Емуляція у фоновому агенті"] = "Emulation in background agent",
        ["Емуляція в процесі вікна"] = "Emulation inside the window",

        // Toasts
        ["Помилка"] = "Error",
        ["Увага"] = "Warning",
        ["Готово"] = "Done",
        ["Інформація"] = "Info",
        ["Закрити"] = "Close",
        ["Несподівана помилка ({0})"] = "Unexpected error ({0})",

        // Redesign: devices, test, settings, drivers
        ["Оберіть контролер ліворуч"] = "Pick a controller on the left",
        ["Тут з’являться емуляція, маппінг, профілі й тест вибраного пристрою."] =
            "Emulation, mapping, profiles and the live test for the selected device appear here.",
        ["Тип віртуального контролера"] = "Virtual controller type",
        ["Яким пристроєм гра бачитиме цей контролер."] = "Which device the game will see this controller as.",
        ["Windows бачить цей геймпад двічі — оберіть, звідки читати."] =
            "Windows sees this gamepad twice — choose which one to read from.",
        ["Миттєво вимикає емуляцію клавіатури й миші."] = "Instantly turns keyboard & mouse emulation off.",
        ["в ефірі"] = "live",
        ["Створіть профіль, щоб перепризначити кнопки, налаштувати мертві зони й криві стіків."] =
            "Create a profile to remap buttons and tune dead zones and stick curves.",
        ["Затримка"] = "Latency",
        ["Кадрів"] = "Frames",
        ["Вібрація від гри"] = "Rumble from the game",
        ["Перевірити моторчики"] = "Test the motors",
        ["Натисніть будь-яку кнопку"] = "Press any button",
        ["Увімкнути емуляцію"] = "Start emulation",
        ["Увімкніть її, щоб побачити, що отримує гра після маппінгу."] =
            "Turn it on to see what the game receives after mapping.",
        ["Вигляд"] = "Appearance",
        ["Змінюється одразу, без перезапуску."] = "Applies instantly, no restart.",
        ["Мова інтерфейсу"] = "Interface language",
        ["Вікно перебудується; емуляція не зупиняється."] = "The window is rebuilt; emulation keeps running.",
        ["Емуляція відновиться сама після входу в систему."] = "Emulation resumes by itself after you sign in.",
        ["Вікно не з’являтиметься при старті."] = "The window won’t pop up at startup.",
        ["Інакше хрестик повністю закриває програму."] = "Otherwise the close button quits the app.",
        ["{0} Гц"] = "{0} Hz",
        ["Частота опитування: {0} Гц"] = "Polling rate: {0} Hz",
        ["Папка даних"] = "Data folder",
        ["Відкрити"] = "Open",
        ["Компоненти"] = "Components",
        ["працює"] = "working",

        // Profile kinds, scope and sharing
        ["{0}: це профіль геймпада — його не можна застосувати до клавіатури."] =
            "{0}: this is a gamepad profile — it can’t be applied to the keyboard.",
        ["{0}: це профіль клавіатури — його не можна застосувати до геймпада."] =
            "{0}: this is a keyboard profile — it can’t be applied to a gamepad.",
        ["«{0}» тепер глобальний."] = "“{0}” is now global.",
        ["«{0}» тепер лише для цієї моделі."] = "“{0}” is now only for this model.",
        ["Глобальний"] = "Global",
        ["Лише ця модель"] = "This model only",
        ["Глобальний: доступний усім геймпадам. Натисніть, щоб прив’язати до цієї моделі."] =
            "Global: available to every gamepad. Click to bind it to this model.",
        ["Лише для цієї моделі контролера. Натисніть, щоб зробити глобальним."] =
            "Only for this controller model. Click to make it global.",
        ["Модель цього контролера невідома, тому профіль може бути лише глобальним."] =
            "This controller’s model is unknown, so the profile can only be global.",
        ["Профіль використовує «{0}» іншої моделі, тому він має лишатися глобальним."] =
            "“{0}” (another model) uses this profile, so it has to stay global.",
        ["Один профіль можна застосувати до кількох геймпадів."] = "One profile can be used by several gamepads.",
        ["Профілі клавіатури окремі від профілів геймпада."] = "Keyboard profiles are separate from gamepad profiles.",
        ["Цей профіль використовують кілька контролерів; зміни діють на всі."] =
            "Several controllers use this profile; changes apply to all of them.",
        ["Порожній файл."] = "Empty file.",
        ["Профіль клавіатури"] = "Keyboard profile",
        ["профіль клавіатури"] = "keyboard profile",
        ["клавіш: {0}"] = "{0} keys",

        // Switch 2 Pro, Xbox Series, models
        ["Nintendo Switch 2 Pro Controller через VIIPER. Розкладка Nintendo: A праворуч, B знизу; ZL/ZR цифрові."] =
            "Nintendo Switch 2 Pro Controller via VIIPER. Nintendo layout: A on the right, B at the bottom; ZL/ZR are digital.",
        ["Віртуальний пад перепідключено як «{0}»."] = "Virtual pad re-plugged as “{0}”.",
        ["Віртуальні DualSense (PS5) і Switch 2 Pro. Потрібні сервер VIIPER і драйвер usbip-win2 (встановлюється разом із VIIPER)."] =
            "Virtual DualSense (PS5) and Switch 2 Pro. Needs the VIIPER server and the usbip-win2 driver (installed with VIIPER).",
        ["Віртуальні Xbox 360, DualShock 4 і Xbox Series X|S (експериментально, як Xbox 360 з ID Series)"] =
            "Virtual Xbox 360, DualShock 4 and Xbox Series X|S (experimental: an Xbox 360 pad with the Series ID)",
        ["Для віртуального {0} потрібен VIIPER — див. «Драйвери»."] = "A virtual {0} needs VIIPER — see “Drivers”.",
        ["Експериментально: Xbox 360 з ідентифікатором Xbox Series (045E:0B12). Ігри бачать XInput, Steam — «Xbox Series X Controller». Без кнопки Share та імпульсних тригерів."] =
            "Experimental: an Xbox 360 pad with the Xbox Series ID (045E:0B12). Games get XInput, Steam shows “Xbox Series X Controller”. No Share button or impulse triggers.",
        ["Xbox 360 через ViGEmBus. Найсумісніший варіант: XInput, вібрація; працює майже в усіх іграх для ПК."] =
            "Xbox 360 via ViGEmBus. The most compatible choice: XInput and rumble; works in almost every PC game.",
        ["DualShock 4 через ViGEmBus. Значки PlayStation у грах, тачпад, світлова панель і вібрація; для ігор з підтримкою DS4 та PS Remote Play."] =
            "DualShock 4 via ViGEmBus. PlayStation button prompts, touchpad, lightbar and rumble; for games with DS4 support and PS Remote Play.",
        ["DualSense (PS5) через VIIPER. Значки PlayStation, тачпад, гіроскоп, світлова панель і вібрація."] =
            "DualSense (PS5) via VIIPER. PlayStation button prompts, touchpad, gyro, lightbar and rumble.",
        ["Модель"] = "Model",
        ["Під яким пристроєм (VID:PID) пад бачать Steam та ігри."] = "Which device (VID:PID) Steam and games see.",
        ["Під яким пристроєм (VID:PID) пад бачать Steam та ігри. Лише моделі з тим самим протоколом; деякі ігри чи Windows можуть поводитися інакше. Пад перепідключиться."] =
            "Which device (VID:PID) Steam and games see. Only models with the same protocol; some games or Windows may still behave differently. The pad re-plugs.",
        ["Стандартний {0}"] = "Stock {0}",
        ["експериментально"] = "experimental",

        // Mapping tab profile picker
        ["Профіль цього контролера"] = "This controller’s profile",
        ["Перейменувати"] = "Rename",
        ["Назва профілю"] = "Profile name",
        ["Перейменовано: «{0}»."] = "Renamed to “{0}”.",
        ["Профіль «{0}» уже існує."] = "A profile named “{0}” already exists.",
        ["Створити порожній профіль і застосувати його"] = "Create an empty profile and use it",
        ["Оберіть профіль у списку вгорі або створіть новий, щоб перепризначити кнопки, налаштувати мертві зони й криві стіків."] =
            "Pick a profile in the list above or create a new one to remap buttons and tune dead zones and stick curves.",

        // Pads & layout
        ["DirectInput-геймпад"] = "DirectInput gamepad",
        ["Лівий стік X"] = "Left stick X",
        ["Лівий стік Y"] = "Left stick Y",
        ["Правий стік X"] = "Right stick X",
        ["Правий стік Y"] = "Right stick Y",
        ["Тачпад"] = "Touchpad",
        ["Лівий стік"] = "Left stick",
        ["Правий стік"] = "Right stick",
        ["Лівий стік ↑"] = "Left stick ↑",
        ["Лівий стік ↓"] = "Left stick ↓",
        ["Лівий стік ←"] = "Left stick ←",
        ["Лівий стік →"] = "Left stick →",
        ["Правий стік ↑"] = "Right stick ↑",
        ["Правий стік ↓"] = "Right stick ↓",
        ["Правий стік ←"] = "Right stick ←",
        ["Правий стік →"] = "Right stick →",

        // Devices
        ["Пристрої"] = "Devices",
        ["у розробці"] = "in development",
        ["Клавіатура й миша"] = "Keyboard + mouse",
        ["Клавіші → кнопки, миша → стік · аварійне вимкнення: {0}"] = "Keys → buttons, mouse → stick · emergency off: {0}",
        ["Гра бачитиме лише віртуальний контролер. Steam і програми, запущені раніше, — перезапустіть."] =
            "Games will only see the virtual controller. Restart Steam and anything started earlier.",
        ["Клавіатура й миша не приховуються: гра отримує і їх, і віртуальний геймпад."] =
            "Keyboard and mouse are not hidden: the game receives both them and the virtual gamepad.",
        ["Приховування XInput-пристроїв ще не підтримується — для цього емулюйте DirectInput-вхід цього контролера."] =
            "Hiding XInput devices isn't supported yet — emulate this controller's DirectInput entry instead.",
        ["Потрібен драйвер HidHide (екран «Драйвери»)."] = "Requires the HidHide driver (\"Drivers\" screen).",
        ["Цей тип віртуального контролера ще в розробці (див. «Довідка»). Поки що оберіть Xbox 360 або DualShock 4."] =
            "This virtual controller type is still in development (see \"Help\"). For now choose Xbox 360 or DualShock 4.",
        ["Не приховано: {0}"] = "Not hidden: {0}",
        ["Відключено"] = "Disconnected",
        ["Запуск емуляції…"] = "Starting emulation…",
        ["Емуляція вимкнена"] = "Emulation off",
        ["оригінал приховано"] = "original hidden",
        ["Гц"] = "Hz",
        ["Очікую на пристрій… (віртуальний {0} активний)"] = "Waiting for the device… (virtual {0} active)",
        ["Емулюється як {0}"] = "Emulating as {0}",
        ["затримка {0:F3} мс"] = "latency {0:F3} ms",
        ["За замовчуванням"] = "Default",
        ["Профіль «{0}» — автоматично для {1}"] = "Profile \"{0}\" — automatically for {1}",
        ["Профіль «{0}»"] = "Profile \"{0}\"",
        ["За замовчуванням (кнопки як є)"] = "Default (buttons as they are)",
        ["Немає доступного драйвера емуляції. Встановіть ViGEmBus на екрані «Драйвери» і перезапустіть PadForge."] =
            "No emulation driver available. Install ViGEmBus on the \"Drivers\" screen and restart PadForge.",
        ["Це той самий контролер, що й «{0}» ({1}). Емулюйте лише один із них, інакше гра отримає подвійний ввід. Порада: XInput — простіше; DirectInput — якщо потрібно приховати оригінал."] =
            "This is the same controller as \"{0}\" ({1}). Emulate only one of them, otherwise the game gets double input. Tip: XInput is simpler; DirectInput if you need to hide the original.",
        ["Оберіть, яким контролером пристрій має бути для ігор, і ввімкніть емуляцію. Вибір запам’ятовується: наступного разу емуляція стартує сама. Не зрозуміло? Див. «Довідка»."] =
            "Choose which controller the device should be for games and turn emulation on. Your choice is remembered: next time emulation starts by itself. Not sure? See \"Help\".",
        ["Контролерів не знайдено"] = "No controllers found",
        ["Підключіть геймпад через USB або Bluetooth — список оновлюється автоматично. Або використайте клавіатуру й мишу нижче."] =
            "Connect a gamepad via USB or Bluetooth — the list updates automatically. Or use the keyboard and mouse below.",
        ["Емуляція"] = "Emulation",
        ["Емулювати як"] = "Emulate as",
        ["Яким контролером PadForge представиться грі."] = "Which controller PadForge presents to the game.",
        ["Профіль"] = "Profile",
        ["Що яка кнопка робить: перепризначення, deadzone, криві (екран «Профілі»)."] =
            "What each button does: remapping, deadzones, curves (\"Profiles\" screen).",
        ["Приховати оригінал від ігор"] = "Hide the original from games",
        ["Клавіші…"] = "Keys…",

        // Drivers
        ["Драйвери"] = "Drivers",
        ["Віртуальні Xbox 360 і DualShock 4"] = "Virtual Xbox 360 and DualShock 4",
        ["Встановлено, працює"] = "Installed, running",
        ["Приховування фізичного контролера від ігор"] = "Hides the physical controller from games",
        ["Не встановлено"] = "Not installed",
        ["Усі пристрої, приховані PadForge, знову видимі."] = "All devices hidden by PadForge are visible again.",
        ["PadForge не встановлює драйвери без вашої згоди. Після встановлення драйвера емуляції перезапустіть PadForge."] =
            "PadForge never installs drivers without your consent. Restart PadForge after installing the emulation driver.",
        ["Завантажити…"] = "Download…",
        ["Приховані PadForge пристрої"] = "Devices hidden by PadForge",
        ["Якщо контролер «зник» для всіх програм (наприклад, після збою), натисніть кнопку нижче."] =
            "If a controller \"disappeared\" for all programs (e.g. after a crash), click the button below.",
        ["Аварійно відновити"] = "Emergency restore",
        ["Оновити"] = "Refresh",

        // VIIPER
        ["Віртуальний DualSense (PS5). Потрібні сервер VIIPER і драйвер usbip-win2 (встановлюється разом із VIIPER)."] =
            "Virtual DualSense (PS5). Requires the VIIPER server and the usbip-win2 driver (installed together with VIIPER).",
        ["Сервер VIIPER не запущено. Встановіть: winget install Alia5.VIIPER — і запустіть (автозапуск налаштовує його інсталятор)."] =
            "The VIIPER server is not running. Install it: winget install Alia5.VIIPER — and start it (its installer sets up autostart).",
        ["потрібен VIIPER"] = "requires VIIPER",
        ["Для віртуального DualSense потрібен VIIPER — див. екран «Драйвери»."] = "A virtual DualSense requires VIIPER — see the \"Drivers\" screen.",

        // Master-detail device list
        ["XInput: правильна розкладка і вібрація з коробки."] = "XInput: correct layout and rumble out of the box.",
        ["DirectInput: можна сховати оригінал (HidHide); кнопки, можливо, доведеться перепризначити."] =
            "DirectInput: the original can be hidden (HidHide); buttons may need remapping.",
        ["Гра бачить"] = "Game sees",
        ["Вхід"] = "Input",
        ["Контролери"] = "Controllers",
        ["Підключіть геймпад — він з’явиться тут."] = "Connect a gamepad — it will show up here.",

        // Redesign: device tiles & device page
        ["Клавіатура й миша не приховуються."] = "Keyboard and mouse are not hidden.",
        ["Кілька однакових XInput-падів — не можна визначити, який ховати. Використайте DirectInput-вхід."] =
            "Several identical XInput pads — cannot tell which one to hide. Use the DirectInput input.",
        ["Потрібен HidHide."] = "Requires HidHide.",
        ["Для віртуального DualSense потрібен VIIPER — див. «Драйвери»."] = "A virtual DualSense requires VIIPER — see \"Drivers\".",
        ["Цей тип ще в розробці — див. «Довідка»."] = "This type is still in development — see \"Help\".",
        ["Запуск…"] = "Starting…",
        ["Вимкнено"] = "Off",
        ["Очікую на пристрій…"] = "Waiting for the device…",
        ["{0:F2} мс"] = "{0:F2} ms",
        ["Збережено."] = "Saved.",
        ["кнопки як є"] = "buttons as they are",
        ["Емуляція вимкнена — показано лише фізичний стан."] = "Emulation is off — showing the physical state only.",
        ["{0:F3} мс · кадрів {1:N0}"] = "{0:F3} ms · frames {1:N0}",
        ["Немає драйвера емуляції — див. «Драйвери»."] = "No emulation driver — see \"Drivers\".",
        ["Той самий контролер, що й «{0}» ({1}). Емулюйте лише один."] = "Same controller as \"{0}\" ({1}). Emulate only one.",
        ["Як у Windows"] = "Like Windows",
        ["Світла"] = "Light",
        ["Темна"] = "Dark",
        ["Назад"] = "Back",
        ["Аварійне вимкнення:"] = "Emergency off:",
        ["Маппінг"] = "Mapping",
        ["Кнопки зараз ідуть як є."] = "Buttons currently pass through as they are.",
        ["Налаштувати маппінг"] = "Set up mapping",
        ["Застосувати"] = "Apply",
        ["Тест"] = "Test",
        ["Бачить гра"] = "Game sees",
        ["Тест вібрації: низькочастотний мотор"] = "Rumble test: low-frequency motor",
        ["Тест вібрації: високочастотний мотор"] = "Rumble test: high-frequency motor",
        ["Клавіші"] = "Keys",
        ["Підключіть геймпад (USB або Bluetooth)"] = "Connect a gamepad (USB or Bluetooth)",
        ["Емулюється як"] = "Emulated as",
        ["Тема"] = "Theme",
        ["Закриття вікна згортає в трей"] = "Closing the window minimizes to tray",

        // Help
        ["Довідка по цій сторінці"] = "Help for this page",
        ["Довідка"] = "Help",

        // Keyboard & mouse editor
        ["Не використовувати"] = "Not used",
        ["«{0}»: натисніть клавішу, кнопку миші або прокрутіть колесо… (Esc — скасувати)"] =
            "\"{0}\": press a key or mouse button, or scroll the wheel… (Esc — cancel)",
        ["Натисніть клавішу для паузи емуляції… (Esc — без клавіші)"] = "Press the key that pauses emulation… (Esc — no key)",
        ["Зберегти"] = "Save",
        ["Скасувати"] = "Cancel",
        ["Які клавіші натискають кнопки віртуального геймпада. Одну кнопку можуть натискати кілька клавіш. Зміни застосовуються протягом секунди, навіть під час гри."] =
            "Which keys press the virtual gamepad's buttons. Several keys can press the same button. Changes apply within a second, even in game.",
        ["Призначити…"] = "Assign…",
        ["Очистити"] = "Clear",
        ["Миша"] = "Mouse",
        ["Рух миші керує"] = "Mouse movement controls",
        ["Чутливість"] = "Sensitivity",
        ["Крива"] = "Curve",
        ["Згладжування, мс"] = "Smoothing, ms",
        ["Інвертувати вертикаль"] = "Invert vertical",
        ["Anti-deadzone — мінімальне відхилення стіка при русі миші, щоб подолати мертву зону гри. Якщо камера «пливе», зменшіть; якщо дрібні рухи не працюють — збільште."] =
            "Anti-deadzone is the minimum stick deflection while the mouse moves, to overcome the game's deadzone. If the camera drifts, lower it; if small movements don't register, raise it.",
        ["Пауза емуляції"] = "Pause emulation",
        ["Клавіша, що вмикає/вимикає емуляцію клавіатури (наприклад, щоб писати в чаті)."] =
            "Key that turns keyboard emulation on/off (e.g. to type in chat).",
        ["Відновити типову розкладку"] = "Restore default layout",

        // Profile editor
        ["Ціль: {0}"] = "Target: {0}",
        ["Лінійна"] = "Linear",
        ["Експонента"] = "Exponent",
        ["Власні точки (з JSON)"] = "Custom points (from JSON)",
        ["— вимкнено"] = "— disabled",
        ["Файл: {0}"] = "File: {0}",
        ["Оберіть контрол на схемі, натисніть «Навчити» і натисніть кнопку або відхиліть стік на фізичному контролері."] =
            "Pick a control on the diagram, click \"Learn\" and press a button or move a stick on the physical controller.",
        ["Немає фізичного пристрою для навчання."] = "No physical device to learn from.",
        ["Спершу оберіть контрол на схемі."] = "Pick a control on the diagram first.",
        ["«{0}»: натисніть кнопку або відхиліть стік на фізичному контролері… (10 с)"] =
            "\"{0}\": press a button or move a stick on the physical controller… (10 s)",
        ["Пристрій відключено."] = "Device disconnected.",
        ["Час вийшов — нічого не натиснуто."] = "Timed out — nothing was pressed.",
        ["Додаткові правила з JSON (збережуться без змін): "] = "Extra rules from JSON (kept unchanged): ",
        ["Шари (shift-layers): {0} — редагуються в JSON і збережуться без змін."] = "Shift layers: {0} — edited in JSON and kept unchanged.",
        ["Тачпад (клік)"] = "Touchpad (click)",
        ["Кнопка {0}"] = "Button {0}",
        ["Вісь {0}"] = "Axis {0}",
        [" (лише +)"] = " (+ only)",
        [" (лише −)"] = " (− only)",
        [" (як тригер 0..1)"] = " (as trigger 0..1)",
        ["Редактор профілю"] = "Profile editor",
        ["Назва"] = "Name",
        ["Цільовий контролер"] = "Target controller",
        ["Приховувати оригінал"] = "Hide the original",
        ["Кнопки й осі"] = "Buttons & axes",
        ["Скинути все до прямого маппінгу"] = "Reset everything to direct mapping",
        ["Навчання"] = "Learn",
        ["Фізичний контролер"] = "Physical controller",
        ["Джерело (фізичний контрол)"] = "Source (physical control)",
        ["Навчити (натисни на контролері)"] = "Learn (press on the controller)",
        ["Перемапувати все"] = "Remap everything",
        ["Покроково: PadForge підсвічує кожен контрол на схемі, а ви натискаєте його на фізичному контролері."] =
            "Step by step: PadForge highlights each control on the diagram and you press it on the physical controller.",
        ["Пропустити"] = "Skip",
        ["Стоп"] = "Stop",
        ["Перемапування зупинено: {0} з {1}. Не забудьте зберегти профіль."] =
            "Remap stopped at {0} of {1}. Remember to save the profile.",
        ["Перемапування завершено. Перевірте схему і збережіть профіль."] =
            "Remap finished. Check the diagram and save the profile.",
        ["{0}/{1} «{2}»: {3}"] = "{0}/{1} “{2}”: {3}",
        ["відхиліть стік вправо"] = "push the stick right",
        ["відхиліть стік вгору"] = "push the stick up",
        ["натисніть на контролері"] = "press it on the controller",
        ["Поріг"] = "Threshold",
        ["Аналог → кнопка: поріг натискання (0 = типово 0.5). Аналог → аналог: значення нижче порогу обнуляються."] =
            "Analog → button: press threshold (0 = default 0.5). Analog → analog: values below the threshold are zeroed.",
        ["Інвертувати"] = "Invert",
        ["Скинути цей контрол"] = "Reset this control",
        ["Стіки й тригери"] = "Sticks & triggers",
        ["Тригери"] = "Triggers",
        ["Лівий: deadzone"] = "Left: deadzone",
        ["Правий: deadzone"] = "Right: deadzone",
        ["Вібрація й LED"] = "Rumble & LED",
        ["Загальна сила вібрації"] = "Overall rumble strength",
        ["Низькочастотний мотор"] = "Low-frequency motor",
        ["Високочастотний мотор"] = "High-frequency motor",
        ["Тригерні мотори → основні"] = "Trigger motors → main",
        ["Watchdog (с, 0 = вимк.)"] = "Watchdog (s, 0 = off)",
        ["Свій колір lightbar"] = "Custom lightbar color",
        ["Watchdog гасить мотори, якщо гра не оновлювала вібрацію довше заданого часу (захист від «завислої» вібрації)."] =
            "The watchdog stops the motors if the game hasn't refreshed rumble for longer than this (protects against stuck rumble).",
        ["Автоперемикання"] = "Auto-switch",
        ["Коли одна з цих програм стає активним вікном, PadForge вмикає цей профіль на пристроях, що емулюються (з урахуванням source.match). Після виходу з гри повертається звичайний профіль; тип віртуального контролера при цьому не змінюється, щоб гра не втрачала геймпад при alt-tab."] =
            "When one of these programs becomes the active window, PadForge turns this profile on for emulating devices (respecting source.match). Leaving the game restores the usual profile; the virtual controller type stays the same so the game doesn't lose the gamepad on alt-tab.",
        ["Прибрати"] = "Remove",
        ["Додати"] = "Add",
        ["Запущені програми…"] = "Running programs…",
        ["Оновити список"] = "Refresh list",
        ["Зовнішня"] = "Outer",
        ["Осьова deadzone (замість радіальної)"] = "Axial deadzone (instead of radial)",
        ["Інверт. X"] = "Invert X",
        ["Інверт. Y"] = "Invert Y",

        // Profiles
        [" · авто: {0}"] = " · auto: {0}",
        ["Помилка: {0}"] = "Error: {0}",
        ["Профілі"] = "Profiles",
        ["Один файл — один профіль. Папка: {0}"] = "One file — one profile. Folder: {0}",
        ["Збережено «{0}»."] = "Saved \"{0}\".",
        ["Новий профіль"] = "New profile",
        [" (копія)"] = " (copy)",
        ["«{0}» переміщено в кошик."] = "\"{0}\" moved to the Recycle Bin.",
        ["Імпортовано: {0}"] = "Imported: {0}",
        ["Новий"] = "New",
        ["Імпорт…"] = "Import…",
        ["Дублювати"] = "Duplicate",
        ["Редагувати"] = "Edit",
        ["Видалити"] = "Delete",
        ["Відкрити папку"] = "Open folder",
        ["Імпорт профілів PadForge"] = "Import PadForge profiles",
        ["Профіль PadForge (JSON)"] = "PadForge profile (JSON)",

        // Settings
        ["Налаштування"] = "Settings",
        ["Portable: дані зберігаються поруч із програмою (файл portable.txt), емуляція працює всередині вікна."] =
            "Portable: data is stored next to the program (portable.txt), emulation runs inside the window.",
        ["Встановлена версія: емуляція у фоновому агенті (PadForge.Agent.exe) — продовжується, навіть якщо вікно закрито або впало. Дані в %APPDATA%\\PadForge."] =
            "Installed version: emulation runs in the background agent (PadForge.Agent.exe) and keeps going even if the window is closed or crashes. Data in %APPDATA%\\PadForge.",
        ["Дані в %APPDATA%\\PadForge; емуляція працює всередині вікна."] = "Data in %APPDATA%\\PadForge; emulation runs inside the window.",
        ["Автозапуск: {0}"] = "Autostart: {0}",
        ["Не вдалося зберегти: {0}"] = "Could not save: {0}",
        ["Мова / Language"] = "Language / Мова",
        ["Запуск і трей"] = "Startup & tray",
        ["Запускати разом з Windows"] = "Start with Windows",
        ["Запускати згорнутим у трей"] = "Start minimized to tray",
        ["Закриття вікна згортає в трей (емуляція продовжується)"] = "Closing the window minimizes to tray (emulation continues)",
        ["Продуктивність"] = "Performance",
        ["Частота опитування"] = "Polling rate",
        ["1000 Гц — мінімальна затримка; менша частота економить CPU."] = "1000 Hz — lowest latency; a lower rate saves CPU.",
        ["Дані"] = "Data",
        ["Відкрити папку даних"] = "Open data folder",

        // Tester
        ["Тестер"] = "Tester",
        ["Затримка маппінгу {0:F3} мс (макс {1:F3}) · кадрів {2:N0} · звітів {3:N0}"] =
            "Mapping latency {0:F3} ms (max {1:F3}) · frames {2:N0} · reports {3:N0}",
        ["Вібрація на фізичному: low {0:P0} · high {1:P0}"] = "Rumble on physical: low {0:P0} · high {1:P0}",
        ["Немає активної емуляції. Увімкніть її на екрані «Пристрої» — тут з’явиться живий стан фізичного і віртуального контролера."] =
            "No active emulation. Turn it on on the \"Devices\" screen — the live state of the physical and virtual controller will appear here.",
        ["Фізичний"] = "Physical",
        ["Віртуальний (бачить гра)"] = "Virtual (what the game sees)",
        ["Зворотний зв’язок"] = "Feedback",
        ["Rumble: низькочастотний"] = "Rumble: low frequency",
        ["Rumble: високочастотний"] = "Rumble: high frequency",
        ["Стоп"] = "Stop",
        ["Тестова вібрація вимикається автоматично через 2 с (watchdog)."] = "Test rumble turns off automatically after 2 s (watchdog).",
    };
}
