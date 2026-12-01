# PadForge

Безкоштовний open-source (MIT) емулятор геймпадів для Windows 10/11. Будь-який фізичний контролер
(XInput, DirectInput, згодом HID/Sony) → віртуальний Xbox 360 / DualShock 4 (далі — DualSense, Xbox One/Series),
з візуальним маппінгом, профілями з автоперемиканням за грою та зворотним каналом (rumble, lightbar).

Дизайн: [`PadForge — дизайн-документ емулятора геймпадів.md`](PadForge%20—%20дизайн-документ%20емулятора%20геймпадів.md).

## Завантаження

[Releases](https://github.com/JACTyt/pad-forge/releases):

- `PadForge-<версія>-setup-win-x64.exe` — інсталятор: програма + фоновий агент, автозапуск, за згодою — драйвери
  ViGEmBus і HidHide (завантажуються з GitHub автора, перевіряються SHA-256).
- `PadForge-<версія>-portable-win-x64.zip` — один `PadForge.exe` без встановлення; дані поруч у `data\`.

## Стан

| Частина | Стан |
| --- | --- |
| Ядро: `PadState`, Mapping Engine (deadzone, криві, ремап, half-axis, шари), профілі JSON + схема, FFB-переклад, watchdog | ✅ |
| Рушій: XInput/DirectInput, ViGEmBus (Xbox 360, DS4), цикл до 1000 Гц, перепідключення, HidHide | ✅ |
| Десктоп (Avalonia): плитки пристроїв → сторінка пристрою (емуляція, маппінг з learn mode, профілі, тест, клавіші), теми світла/темна, UA/EN, трей | ✅ |
| Віртуальний DualSense через VIIPER; клавіатура й миша як геймпад | ✅ |
| Автоперемикання профілю за активним `.exe` | ✅ |
| Фоновий агент + named pipe IPC (емуляція переживає закриття/падіння UI) | ✅ |
| Інсталятор (Inno Setup), portable, GitHub Actions CI + релізи за тегом | ✅ |
| Клавіатура/миша як джерело, DInput FFB, приховування XInput, HID/Sony, VIIPER (DualSense), EN | ⏳ далі |

## Архітектура процесів

```
PadForge.exe (UI, Avalonia, трей) ──named pipe (лише поточний користувач)──▶ PadForge.Agent.exe
                                                                             рушій 1000 Гц, профілі,
                                                                             автоперемикання, HidHide
```

- **Встановлена версія:** UI запускає агента (або підключається до запущеного). Агент — фоновий процес у сесії
  користувача, а не служба в session 0: там недоступні активне вікно (автоперемикання) і XInput/DirectInput.
  Закриття або падіння UI не зупиняє емуляцію; «Вихід» у треї зупиняє і агента.
- **Portable:** рушій працює всередині `PadForge.exe`.

## Структура

```
src/PadForge.Core       чисте ядро: стан, маппінг, профілі, контракти хоста (net10.0)
src/PadForge.Engine     рідери, бекенди, real-time цикл, HidHide, EmulationService (net10.0-windows)
src/PadForge.Ipc        named pipe сервер/клієнт (JSON lines)
src/PadForge.Agent      фоновий агент
src/PadForge.App        десктоп-застосунок (Avalonia)
src/PadForge.Cli        консольний прототип
tests/                  xUnit (ядро, рушій, IPC)
installer/              Inno Setup
build/                  скрипти збірки
schemas/                JSON Schema профілю
profiles/examples/      приклади профілів
```

## Збірка

Потрібен .NET SDK 10. Для емуляції — [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases),
для приховування оригіналу — [HidHide](https://github.com/nefarius/HidHide/releases).

```powershell
dotnet test PadForge.slnx
dotnet run --project src/PadForge.App                  # UI (з bin\ — рушій у процесі)
./build/publish-portable.ps1 -Zip                      # artifacts/PadForge-<v>-portable-win-x64.zip
./build/build-installer.ps1 -Version 0.2.0             # artifacts/PadForge-0.2.0-setup-win-x64.exe
```

Інсталятор збирається без встановлення Inno Setup у систему: скрипт бере компілятор з NuGet-пакета
`Tools.InnoSetup` в `artifacts/tools`.

## Релізи

CI (`.github/workflows/ci.yml`) на кожен push/PR: збірка, тести, portable-zip та інсталятор як artifacts.
Реліз: `git tag v0.2.0 && git push origin v0.2.0` → `release.yml` збирає й публікує GitHub Release
(`-beta.N`/`-rc.N` у тегу → pre-release).

## Портативний режим

Файл `portable.txt` поруч з `PadForge.exe` → дані (профілі, налаштування, логи) у `.\data` замість `%APPDATA%\PadForge`.

## Профілі

Один JSON-файл = один профіль; схема — [`schemas/profile.schema.json`](schemas/profile.schema.json).
Редагуються у візуальному редакторі (екран «Профілі» → «Редагувати») або як JSON.
Імена контролів: `a`/`cross`, `b`/`circle`, `x`/`square`, `y`/`triangle`, `lb`/`l1`, `rb`/`r1`, `back`/`share`,
`start`/`options`, `ls`/`l3`, `rs`/`r3`, `guide`/`ps`, `dpad_up`…, `touchpad`, `mic`, `paddle1..4`, `button0..31`;
осі `lx ly rx ry aux0..3` (суфікс `+`/`-` — половина осі, `~` — повна вісь як 0..1 для DInput-тригерів);
тригери `lt`/`l2`, `rt`/`r2`. Ціль `none` вимикає контрол, `macro:<name>` зарезервовано під макроси.
`autoSwitch.processes` — список `.exe`, для яких профіль вмикається автоматично.

## Ліцензія

MIT — див. [LICENSE](LICENSE). Сторонні компоненти (іконки Material Design Icons — Apache 2.0, бібліотеки, драйвери) —
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
