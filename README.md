# PadForge

Безкоштовний open-source (MIT) емулятор геймпадів для Windows 10/11. Будь-який фізичний контролер
(XInput, DirectInput, згодом HID/Sony) → віртуальний Xbox 360 / DualShock 4 (далі — DualSense, Xbox One/Series),
з маппінгом, профілями та зворотним каналом (rumble, lightbar).

Дизайн: [`PadForge — дизайн-документ емулятора геймпадів.md`](PadForge%20—%20дизайн-документ%20емулятора%20геймпадів.md).

## Стан

| Частина | Стан |
| --- | --- |
| `PadForge.Core` — `PadState`, Mapping Engine (deadzone, криві, ремап, half-axis, шари), профілі JSON + валідація, FFB-переклад, watchdog | ✅ + unit-тести |
| `PadForge.Engine` — XInput і DirectInput рідери, бекенд ViGEmBus (Xbox 360, DS4), цикл реального часу до 1000 Гц, перепідключення | ✅ прототип |
| `PadForge.Cli` — `list` / `monitor` / `run` / `profiles` | ✅ прототип |
| HidHide, HID/Sony рідер, DInput FFB, VIIPER-бекенд (DualSense) | ⏳ далі |
| Desktop UI (Avalonia, трей, інсталятор + portable), Windows Service | ⏳ далі |

## Структура

```
src/PadForge.Core       чисте ядро без залежностей від Windows (net10.0)
src/PadForge.Engine     рідери, бекенди, real-time цикл (net10.0-windows)
src/PadForge.Cli        консольний прототип
tests/                  xUnit
schemas/                JSON Schema профілю
profiles/examples/      приклади профілів
```

## Збірка й запуск

Потрібні .NET SDK 10 і (для емуляції) драйвер [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases).

```powershell
dotnet test PadForge.slnx
dotnet run --project src/PadForge.Cli -- list
dotnet run --project src/PadForge.Cli -- monitor 1
dotnet run --project src/PadForge.Cli -- run 1 --target ds4
dotnet run --project src/PadForge.Cli -- run 1 --profile profiles/examples/elden-ring-ds4-as-xbox360.json
```

## Portable-режим

Файл `portable.txt` поруч з `.exe` → дані (профілі, логи, налаштування) у `.\data` замість `%APPDATA%\PadForge`.

## Профілі

Один JSON-файл = один профіль; схема — [`schemas/profile.schema.json`](schemas/profile.schema.json).
Імена контролів: `a`/`cross`, `b`/`circle`, `x`/`square`, `y`/`triangle`, `lb`/`l1`, `rb`/`r1`, `back`/`share`,
`start`/`options`, `ls`/`l3`, `rs`/`r3`, `guide`/`ps`, `dpad_up`…, `touchpad`, `mic`, `paddle1..4`, `button0..31`;
осі `lx ly rx ry aux0..3` (з суфіксом `+`/`-` — половина осі, `~` — повна вісь як 0..1, для DInput-тригерів);
тригери `lt`/`l2`, `rt`/`r2`. Ціль `none` вимикає контрол, `macro:<name>` зарезервовано під макроси.

DirectInput-пристрій за замовчуванням: X/Y → лівий стік, Z/Rz → правий, Rx/Ry → `aux0`/`aux1`, слайдери → `aux2`/`aux3`,
POV → D-pad, кнопки → `button0..31`. Наприклад, DS4 через DInput: `{ "from": "aux0~", "to": "lt" }`.

## Ліцензія

MIT — див. [LICENSE](LICENSE).
