using PadForge.App.Services;

namespace PadForge.App.ViewModels;

public sealed record HelpSection(string Title, string Body);

/// <summary>Built-in tutorial. Shown automatically on first launch.</summary>
public sealed class HelpViewModel : PageViewModel
{
    public override string Title => L.T("Довідка");

    public IReadOnlyList<HelpSection> Sections { get; } = L.Language == "en" ? En : Uk;

    private static readonly HelpSection[] Uk =
    [
        new("Як працює PadForge",
            "Гра бачить не ваш фізичний контролер, а віртуальний, який створює PadForge.\n" +
            "Фізичний контролер (або клавіатура з мишею) → PadForge (перепризначення, deadzone, криві) → віртуальний Xbox 360 або DualShock 4 → гра.\n" +
            "Вібрація з гри йде назад: віртуальний контролер → PadForge → ваш фізичний контролер."),
        new("Швидкий старт",
            "1. «Драйвери»: має бути встановлений ViGEmBus (без нього віртуальних контролерів немає). HidHide — за бажанням, щоб ховати оригінал.\n" +
            "2. Підключіть контролер — він з’явиться на екрані «Пристрої».\n" +
            "3. У картці оберіть «Емулювати як» (Xbox 360 — найсумісніший варіант) і ввімкніть перемикач «Емуляція».\n" +
            "4. Готово: запускайте гру. Перевірити, що бачить гра, можна на екрані «Тестер».\n" +
            "Вибір запам’ятовується: наступного разу емуляція стартує сама, щойно контролер підключено."),
        new("«Емулювати як» і «Профіль» — у чому різниця",
            "«Емулювати як» — яким контролером PadForge представиться грі: Xbox 360 чи DualShock 4. Від цього залежать підказки кнопок у грі, підтримка у старих іграх, lightbar тощо.\n" +
            "«Профіль» — що яка кнопка робить: перепризначення, deadzone стіків, криві чутливості, сила вібрації. «За замовчуванням» — кнопки йдуть як є.\n" +
            "Тобто тип — «який геймпад бачить гра», профіль — «як мої кнопки на нього лягають». Профілі створюються й редагуються на екрані «Профілі»."),
        new("Чому мій контролер видно двічі (XInput і DirectInput)",
            "Це нормально: більшість геймпадів Windows показує одночасно через два інтерфейси — XInput (для сучасних ігор) і DirectInput (для старих). Це один і той самий пристрій.\n" +
            "Емулюйте лише ОДИН із них, інакше гра отримає подвійний ввід. Простіше — XInput (правильна розкладка кнопок і вібрація з коробки). DirectInput — якщо потрібно приховати оригінал через HidHide (приховування XInput поки не підтримується).\n" +
            "PadForge позначає такі пари в картках пристроїв."),
        new("Приховування оригіналу (HidHide)",
            "Якщо гра бачить і фізичний, і віртуальний контролер, у ній може бути подвійний ввід. Позначте «Приховати оригінал від ігор» — фізичний пристрій побачить лише PadForge.\n" +
            "Якщо контролер раптом «зник» для всіх програм (наприклад, після збою), натисніть «Аварійно відновити» на екрані «Драйвери» або в меню трею."),
        new("Клавіатура й миша як геймпад",
            "Пристрій «Клавіатура й миша» перетворює клавіші на кнопки геймпада, а рух миші — на стік. Це для ігор, які підтримують лише геймпад.\n" +
            "За замовчуванням: WASD — лівий стік, миша — правий стік, Space — A, ЛКМ — RT, ПКМ — LT, Q/E — LB/RB, Tab/Esc — Back/Start. Кнопка «Клавіші…» в картці — змінити розкладку і чутливість миші.\n" +
            "F8 (налаштовується) вмикає/вимикає емуляцію клавіатури — зручно, щоб набрати текст у чаті. Гра при цьому бачить і справжні клавіатуру з мишею."),
        new("Автоперемикання профілів",
            "У редакторі профілю на вкладці «Автоперемикання» додайте .exe гри. Коли гра стає активним вікном, PadForge сам вмикає цей профіль, а після виходу повертає звичайний."),
        new("Чому немає PS5 (DualSense) і Xbox One / Series",
            "Віртуальні контролери створює драйвер. ViGEmBus уміє лише Xbox 360 і DualShock 4.\n" +
            "DualSense можна емулювати через інший драйвер — VIIPER (USB/IP); підтримка в розробці.\n" +
            "Xbox One / Series говорять з Windows власним протоколом GIP, і жоден відкритий емулятор його поки не відтворює — це дослідницьке завдання. Поки що для них є «режим сумісності» — Xbox 360 з тією ж розкладкою.\n" +
            "Як ДЖЕРЕЛО (фізичний контролер) DualSense і Xbox One/Series вже працюють — через XInput або DirectInput."),
        new("Фонова робота",
            "Закриття вікна згортає PadForge у трей — емуляція продовжується. У встановленій версії емуляція працює в окремому фоновому процесі й не зупиняється, навіть якщо вікно закрити чи воно впаде. «Вихід» у меню трею зупиняє все."),
    ];

    private static readonly HelpSection[] En =
    [
        new("How PadForge works",
            "The game doesn't see your physical controller but a virtual one that PadForge creates.\n" +
            "Physical controller (or keyboard and mouse) → PadForge (remapping, deadzones, curves) → virtual Xbox 360 or DualShock 4 → game.\n" +
            "Rumble from the game travels back: virtual controller → PadForge → your physical controller."),
        new("Quick start",
            "1. \"Drivers\": ViGEmBus must be installed (no virtual controllers without it). HidHide is optional, to hide the original.\n" +
            "2. Connect a controller — it appears on the \"Devices\" screen.\n" +
            "3. In its card choose \"Emulate as\" (Xbox 360 is the most compatible) and turn on \"Emulation\".\n" +
            "4. Done: start your game. The \"Tester\" screen shows what the game sees.\n" +
            "Your choice is remembered: next time emulation starts by itself as soon as the controller is connected."),
        new("\"Emulate as\" vs \"Profile\"",
            "\"Emulate as\" is which controller PadForge presents to the game: Xbox 360 or DualShock 4. It affects in-game button prompts, support in older games, the lightbar and so on.\n" +
            "\"Profile\" is what each button does: remapping, stick deadzones, sensitivity curves, rumble strength. \"Default\" passes buttons through as they are.\n" +
            "In short: the type is \"which gamepad the game sees\", the profile is \"how my buttons map onto it\". Profiles are created and edited on the \"Profiles\" screen."),
        new("Why is my controller listed twice (XInput and DirectInput)?",
            "That's normal: most gamepads appear in Windows through two interfaces at once — XInput (for modern games) and DirectInput (for older ones). It is the same device.\n" +
            "Emulate only ONE of them, otherwise the game gets double input. XInput is simpler (correct button layout and rumble out of the box). Use DirectInput if you need to hide the original with HidHide (hiding XInput isn't supported yet).\n" +
            "PadForge marks such pairs in the device cards."),
        new("Hiding the original (HidHide)",
            "If the game sees both the physical and the virtual controller, you may get double input. Tick \"Hide the original from games\" — only PadForge will see the physical device.\n" +
            "If a controller suddenly \"disappeared\" for all programs (e.g. after a crash), click \"Emergency restore\" on the \"Drivers\" screen or in the tray menu."),
        new("Keyboard and mouse as a gamepad",
            "The \"Keyboard + mouse\" device turns keys into gamepad buttons and mouse motion into a stick — for games that only support gamepads.\n" +
            "Defaults: WASD — left stick, mouse — right stick, Space — A, LMB — RT, RMB — LT, Q/E — LB/RB, Tab/Esc — Back/Start. The \"Keys…\" button in its card changes the layout and mouse sensitivity.\n" +
            "F8 (configurable) pauses/resumes keyboard emulation — handy for typing in chat. The game still sees the real keyboard and mouse as well."),
        new("Profile auto-switching",
            "In the profile editor, add the game's .exe on the \"Auto-switch\" tab. When the game becomes the active window, PadForge turns this profile on and switches back when you leave."),
        new("Why no PS5 (DualSense) and Xbox One / Series?",
            "Virtual controllers are created by a driver. ViGEmBus only supports Xbox 360 and DualShock 4.\n" +
            "DualSense can be emulated through another driver — VIIPER (USB/IP); support is in development.\n" +
            "Xbox One / Series talk to Windows over their own GIP protocol that no open-source emulator reproduces yet — this is a research task. For now use \"compatibility mode\": Xbox 360 with the same layout.\n" +
            "As a SOURCE (physical controller) DualSense and Xbox One/Series already work — via XInput or DirectInput."),
        new("Running in the background",
            "Closing the window minimizes PadForge to the tray — emulation continues. In the installed version emulation runs in a separate background process and keeps going even if the window is closed or crashes. \"Exit\" in the tray menu stops everything."),
    ];
}
