# Loopybar

An animated pixel theme for the Windows taskbar: a glowing orange edge that dissolves into dark gray, a pixel Start logo, pixel tray icons, clock and weather.

![Loopybar with the scales backdrop](assets/scales.gif)

- Click-through: every button on the real taskbar keeps working.
- No admin rights, no changes to Explorer or system files.
- One small program, built on your PC with the compiler that comes with Windows.
- Your own app icons stay as they are. The backdrop is cut around their shapes.

## Install

In PowerShell:

```powershell
irm https://raw.githubusercontent.com/cloudserv01/loopybar/main/install.ps1 | iex
```

Or download the repository and run `powershell -ExecutionPolicy Bypass -File install.ps1`. It installs for the current user and starts at sign-in.

## Uninstall

```powershell
irm https://raw.githubusercontent.com/cloudserv01/loopybar/main/uninstall.ps1 | iex
```

This removes the program, its settings and the sign-in entry, and puts your light or dark taskbar setting back.

## Colors

![All color presets](assets/presets.gif)

```powershell
& "$env:LOCALAPPDATA\Loopybar\Loopybar.exe" preset cyber-cyan
```

Presets: `indx-orange`, `cyber-cyan`, `matrix-green`, `crimson-pulse`, `ultra-purple`, `mono-silver`.

## Backdrops

```powershell
& "$env:LOCALAPPDATA\Loopybar\Loopybar.exe" style mosaic
```

`scales` is the default. `none` keeps the plain Windows taskbar behind the edge.

![Mosaic backdrop](assets/mosaic.gif)

## Close up

![Edge, Start logo, tray and clock](assets/closeup.png)

The pictures here are drawn by the program itself (`Loopybar.exe render <folder>`). The gray squares stand in for app icons.

## Settings

Edit `%APPDATA%\Loopybar\config.json`. Changes apply within a few seconds.

| Setting | What it does |
| --- | --- |
| `preset` | Color preset. Add your own under `presets` with `main` and `glow`. |
| `texture` | `scales`, `mosaic` or `none` |
| `edges` | `top`, or `all` for all four sides |
| `fill` | Base gray, such as `#1C1C1F`. `auto` picks it for you. |
| `text` | Color of the clock, icons and weather text |
| `animate`, `wave` | Turn the fade, or its movement along the edge, on or off |
| `darkTaskbar` | Turns on the dark taskbar setting in Windows |
| `timeFormat`, `dateFormat` | .NET date formats, such as `HH:mm` and `dd/MM/yy` |
| `weather.city` | Empty: reuse what the Windows Widgets button shows, with no web request. Set a city to use [Open-Meteo](https://open-meteo.com/) (free, no key). |
| `weather.units` | `fahrenheit` or `celsius`, used with `weather.city` |
| `buttonNames` | For Windows in other languages: what the tray button names start with, for example `{ "clock": ["uhr"], "net": ["netzwerk"] }` |

## Several monitors

Each taskbar gets its own overlay. It hides while a full-screen app or game covers that monitor.

## Tested on

Windows 11 26H2 with one monitor at 100 % scaling. Windows 10, several monitors and other scaling levels are supported in the code but have not been tested yet.

## Troubleshooting

- **No weather:** turn on Widgets in the taskbar settings. The weather is drawn in its place.
- **Tray icons are not restyled:** Windows is probably not in English. Set `buttonNames`.
- **No animation:** check that *Animation effects* is on in Windows accessibility settings.
- **Stop it for now:** `& "$env:LOCALAPPDATA\Loopybar\Loopybar.exe" stop`

## How it works

A transparent, click-through window sits on top of each taskbar. UI Automation tells it where the buttons are, and a copy of the taskbar's own picture shows the shape of each icon. It uses roughly 50 MB of memory and about 3 % of one processor core.

## Credits

The block grid and cursor-style fade were inspired by the pixel look of [indx.co](https://www.indx.co/). This project is not affiliated with that site. The font is [Press Start 2P](https://fonts.google.com/specimen/Press+Start+2P), under the SIL Open Font License (`fonts/PressStart2P-OFL.txt`). The code is under the MIT license.