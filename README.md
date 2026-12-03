# PadForge

Free, open-source (MIT) gamepad emulator for Windows 10/11. Any physical controller — or the keyboard & mouse — becomes a
virtual **Xbox 360, Xbox Series X|S, DualShock 4, DualSense or Switch 2 Pro** controller, with visual mapping, profiles
that switch automatically per game, and feedback back to your hands (rumble, lightbar).

> 🇺🇦 **Українською.** PadForge — безкоштовний емулятор геймпадів для Windows: будь-який контролер або клавіатура з
> мишею стає віртуальним Xbox 360, Xbox Series X|S, DualShock 4, DualSense чи Switch 2 Pro. Перепризначення кнопок,
> профілі з автоперемиканням за грою, вібрація. Інтерфейс — українською та англійською.
> Посібник користувача: [docs/user-guide.md](docs/user-guide.md).

**📖 [User guide](docs/user-guide.md)** — installation, every screen, profiles, keyboard & mouse, troubleshooting.

## Download

[Releases](https://github.com/JACTyt/pad-forge/releases):

- `PadForge-<version>-setup-win-x64.exe` — installer: the app + background agent, optional autostart, and — with your
  consent — the ViGEmBus and HidHide drivers (downloaded from their authors' GitHub, verified by SHA-256).
- `PadForge-<version>-portable-win-x64.zip` — a single `PadForge.exe`, no installation; data kept next to it in `data\`.
- `SHA256SUMS.txt` — checksums of both.

Drivers: **ViGEmBus** (Xbox 360 / Series / DS4), **VIIPER** for DualSense and Switch 2 Pro
(`winget install Alia5.VIIPER`), **HidHide** to hide the original controller. The app's **Drivers** page links to all of
them.

## Features

| Area | Status |
| --- | --- |
| Inputs: XInput, DirectInput (auto-detected axis layout), keyboard & mouse | ✅ |
| Outputs: Xbox 360 and DualShock 4 (ViGEmBus), DualSense and Switch 2 Pro (VIIPER) | ✅ |
| Xbox Series X\|S — Xbox 360 protocol with the Series ID | 🧪 experimental |
| Pose as a specific controller model (VID:PID from SDL's list, same protocol only) | 🧪 experimental |
| Mapping engine: remap, dead zones (radial/axial, inner/outer), curves, half axes, layers; up to 1000 Hz | ✅ |
| Profiles: global or per controller model, shared by several pads, separate keyboard profiles, auto-switch by game `.exe` | ✅ |
| Several controllers and the keyboard emulated in parallel | ✅ |
| Rumble and lightbar back to the physical controller; motor test | ✅ |
| Hide the original controller from games (HidHide), emergency restore | ✅ |
| Desktop app (Avalonia): master-detail controller pages, live test view, toasts, light/dark theme, UA/EN | ✅ |
| Background agent (emulation survives closing/crashing the UI), tray, single instance, clean `--exit` | ✅ |
| Installer, portable build, CI and automatic releases | ✅ |
| DirectInput rumble (two-motor force feedback) | ✅ |
| Hiding XInput pads (whole device: XInput + HID nodes) | ✅ |
| HID/Sony readers, macros, true Xbox One/Series (GIP) output | ⏳ planned |

## Process architecture

```
PadForge.exe (UI, Avalonia, tray) ──named pipe (current user only)──▶ PadForge.Agent.exe
                                                                      1000 Hz engine, profiles,
                                                                      auto-switch, HidHide
```

- **Installed:** the UI starts the agent (or connects to the running one). The agent is a background process in the
  user's session — not a session-0 service, which could see neither the foreground window (auto-switch) nor
  XInput/DirectInput. Closing or crashing the UI keeps emulation running; **Exit** in the tray stops the agent too.
- **Portable:** the engine runs inside `PadForge.exe`.

## Repository layout

```
src/PadForge.Core       pure core: pad state, mapping, profiles, controller models, host contracts (net10.0)
src/PadForge.Engine     readers, output backends (ViGEm, VIIPER), real-time loop, HidHide, EmulationService
src/PadForge.Ipc        named-pipe server/client (JSON lines)
src/PadForge.Agent      background agent
src/PadForge.App        desktop app (Avalonia)
src/PadForge.Cli        console prototype
tests/                  xUnit (core, engine, IPC)
installer/              Inno Setup script
build/                  build, release and code-generation scripts
schemas/                profile JSON Schema
profiles/examples/      example profiles
docs/                   user guide
```

## Build

Requires the .NET 10 SDK. For emulation: [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases); to hide the
original: [HidHide](https://github.com/nefarius/HidHide/releases); for DualSense / Switch 2 Pro:
[VIIPER](https://github.com/Alia5/VIIPER/releases).

```powershell
dotnet test PadForge.slnx
dotnet run --project src/PadForge.App                  # UI (from bin\ the engine runs in-process)
./build/publish-portable.ps1 -Zip                      # artifacts/PadForge-<v>-portable-win-x64.zip
./build/build-installer.ps1 -Version 0.2.0             # artifacts/PadForge-0.2.0-setup-win-x64.exe
./build/gen-controller-models.ps1                      # refresh the model list from SDL's controller_list.h
```

The installer builds without a system-wide Inno Setup: the script takes the compiler from the `Tools.InnoSetup` NuGet
package into `artifacts/tools`.

To restart a running PadForge during development use `PadForge.exe --exit` rather than killing the process — a killed
process leaves a dead icon in the tray.

## Releases and versioning

Versions are automatic (`.github/workflows/release.yml`, `build/next-version.ps1`):

| Trigger | Result |
| --- | --- |
| Push to `main` | GitHub Release with the next **patch** version: `v0.1.0` → `v0.1.1` → … |
| Actions → Release → *Run workflow* | choose `patch` / `minor` / `major`, an explicit version (`1.0.0`, `1.0.0-rc.1`) or a pre-release (`-pre.<run>`) |
| Push a tag `vX.Y.Z` | release exactly that version |
| `[skip release]` in the commit message, or only `*.md` / `docs/` changed | no release |

`<Version>` in `Directory.Build.props` is a floor: raise it (e.g. to `0.3.0`) to start the next release from there.
Each release runs the tests and publishes the installer, the portable zip and `SHA256SUMS.txt` (also kept as a
workflow artifact for 30 days). Pull requests run `ci.yml`: build, tests and both packages as artifacts.

## Profiles

One JSON file = one profile; schema: [`schemas/profile.schema.json`](schemas/profile.schema.json). Gamepad profiles live
in `profiles\`, keyboard profiles in `profiles\keyboard\`. Edit them in the app (**Mapping** tab) or as JSON — control
names and fields are listed in the [user guide](docs/user-guide.md#7-profiles).

## License

MIT — see [LICENSE](LICENSE). Third-party components (Material Design Icons — Apache 2.0, SDL's controller list — zlib,
libraries, drivers): [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
