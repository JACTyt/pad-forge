# Third-party notices

PadForge is MIT-licensed. It uses or redistributes the following third-party works.

## Icons — Material Design Icons (Pictogrammers)

`src/PadForge.App/Icons.axaml` contains path data from [Material Design Icons](https://pictogrammers.com/library/mdi/)
(<https://github.com/Templarian/MaterialDesign>), licensed under the
[Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).

## Controller model list — SDL `controller_list.h` (zlib)

`src/PadForge.Core/Profiles/ControllerModels.g.cs` is generated from SDL's `src/joystick/controller_list.h`
(<https://github.com/libsdl-org/SDL>) by `build/gen-controller-models.ps1`; only the VID:PID → name entries of
Xbox 360-class and DualShock 4-class controllers are kept.

```
Copyright (C) Valve Corporation

This software is provided 'as-is', without any express or implied
warranty.  In no event will the authors be held liable for any damages
arising from the use of this software.

Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:

1. The origin of this software must not be misrepresented; you must not
   claim that you wrote the original software. If you use this software
   in a product, an acknowledgment in the product documentation would be
   appreciated but is not required.
2. Altered source versions must be plainly marked as such, and must not be
   misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.
```
## Libraries (NuGet)

| Package | License |
| --- | --- |
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent, Avalonia.Fonts.Inter | MIT |
| CommunityToolkit.Mvvm | MIT |
| Nefarius.ViGEm.Client | MIT |
| Viiper.Client | MIT |
| Vortice.DirectInput | MIT |

## Drivers and servers (not bundled; downloaded only with the user's consent)

| Component | License |
| --- | --- |
| [ViGEmBus](https://github.com/nefarius/ViGEmBus) | BSD-3-Clause |
| [HidHide](https://github.com/nefarius/HidHide) | MIT |
| [VIIPER](https://github.com/Alia5/VIIPER) (separate process) | GPL-3.0 |

Gamepad illustrations in the profile editor are original PadForge artwork. Product names (Xbox, PlayStation,
DualShock, DualSense) are trademarks of their owners and are used only to describe compatibility.
