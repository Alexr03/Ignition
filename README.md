<div align="center">

<img src="mark.png" width="96" alt="Ignition logo">

# Ignition

**A desktop launcher for [larp][larp], the fork of [VIctory][victory] that runs the Xbox Series build of GTA VI on Windows.**

[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)](#requirements)
[![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)](#building-from-source)
[![License: MIT](https://img.shields.io/badge/license-MIT-555555)](LICENSE)
[![Unofficial](https://img.shields.io/badge/status-unofficial%20fan%20project-555555)](#disclaimer)

[Features](#features) · [Install](#installation) · [Usage](#usage) · [Settings](#settings) · [Updating](#updating) · [Building](#building-from-source) · [Disclaimer](#disclaimer) · [License](#license)

</div>

<br>

> [!IMPORTANT]
> Ignition is an unofficial fan project and only a launcher. It isn't affiliated with Rockstar Games,
> Take-Two Interactive, Microsoft, or the makers of larp and the tools it uses, and it doesn't include
> the game. See the [full disclaimer](#disclaimer).

![The Play page](docs/screenshot-play.png)

Ignition puts what larp's `configure.cmd`, `series-x.cmd`, `series-s.cmd` and `options.ini` do into
one window. It starts `bin\larp.exe` with the same switches and `LARP_*` environment variables as the
scripts and reads and writes the same files, so the scripts keep working alongside it.

## Features

- Start the game as an Xbox Series X or Series S, with its output shown on the Log page and written
  to `logs\play.log`.
- Set the game folder, frame-rate cap (30, 40 or 60 fps), streamed-texture budget and intro video.
- Installs larp from the release zip on first start, and updates it when a newer zip is put next to
  `Launcher.exe`. A failed update is rolled back.
- A background slideshow, or a single picture of your choice.
- Seven opening animations, picked in Settings or replayed with Ctrl+1 to Ctrl+7.
- Shortcuts to the saves folder, the log, the game folder and the package folder.
- Opens in under a second and uses no CPU while idle.
- Dark title bar, rounded corners on Windows 11 and high-DPI scaling.

<table>
  <tr>
    <td><img src="docs/screenshot-settings.png" alt="Settings"></td>
    <td><img src="docs/screenshot-settings-launcher.png" alt="Launcher settings"></td>
  </tr>
  <tr>
    <td align="center"><sub>Settings: game folder, frame rate, stream budget</sub></td>
    <td align="center"><sub>Settings: opening animation, background, about</sub></td>
  </tr>
</table>

## Requirements

| | |
|---|---|
| **OS** | Windows 10 or 11, 64-bit |
| **Runtime** | .NET Framework 4.8 (included with Windows 10 1903 and later) |
| **GPU** | An NVIDIA card with a current driver (a larp requirement) |
| **Game** | Your own copy of the game's Xbox Series files, with `game_scarlett_master.exe` |
| **larp** | A larp release zip, downloaded separately |

## Installation

1. Put `Launcher.exe` in an empty folder.
2. Put the larp release zip next to it, without unpacking it.
3. Run `Launcher.exe`. It installs larp into the folder and opens. If the zip isn't there yet, it
   waits for it, or you can pick it from another folder with **Choose larp.zip**.
4. In **Settings**, set the **game folder** (the one that contains `game_scarlett_master.exe`).

A zip next to the launcher goes to the Recycle Bin after installing; one picked from another folder
is left where it is. If the folder already has other files in it, Ignition asks first.

If you already have larp unpacked, put `Launcher.exe` next to its `bin\` folder instead.

<details>
<summary>Package layout after installing</summary>

```
larp\
├── Launcher.exe            Ignition
├── README.txt
├── BUILD.txt               which larp build this is
├── options.ini             frame-rate cap and stream budget (read by larp at each launch)
├── launcher.ini            the launcher's own choices (console, intro, opening)
├── game-dir.txt            the game folder (written by the launcher or configure.cmd)
├── assets\
│   ├── backgrounds\        pictures for the slideshow (written by the launcher on first start)
│   ├── fonts\              empty; put Helvetica Now here if you have it
│   └── logos\              the game logo and sidebar icon (written on first start)
├── scripts\
│   ├── configure.cmd
│   ├── series-x.cmd
│   └── series-s.cmd
├── bin\                    larp itself
├── cache\                  translated shaders (made during the first runs)
├── data\                   the game's saves and settings
└── logs\play.log
```

</details>

## Usage

| Where | What it does |
|---|---|
| **Play** | Starts the game as the selected console. While it runs the button becomes **Stop** and the game's settings are locked. |
| **Console** | Xbox Series X or Series S. Remembered between runs. |
| **&#8942; menu** | Settings, open the game folder, open the log, saves folder, package folder. |
| **Settings** tile / tab | Everything in [Settings](#settings). |
| **Log** tile / tab | The game's output, live. |
| **Sidebar** | The game, plus shortcuts to the saves, the log, the game folder and the package folder. Collapse it with the arrow at the bottom. |

**Keyboard**

| Keys | Action |
|---|---|
| Ctrl+1 to Ctrl+7 | Replay an opening animation |
| Any key or click during the opening | Skip it |
| Enter in the game-folder box | Apply the typed path |

In the game itself, larp adds F9 (performance overlay) and F10 (its settings menu, including DLSS or
FSR upscaling, frame generation and Reflex).

## Settings

| Group | Setting | Stored in |
|---|---|---|
| **Game** | Game folder | `game-dir.txt` |
| | Play the intro video | `launcher.ini` |
| **Performance** | Frame rate: 30, 40 or 60 fps | `options.ini` (`frame_rate`) |
| | Stream budget: the game's default, or a value in MB | `options.ini` (`stream_budget`) |
| **Launcher** | Opening animation | `launcher.ini` (`opening`) |
| | Background picture: slideshow, a picture of your own, or the default | `assets\` |
| **About** | Build information, update instructions, font in use, disclaimer | |

**Stream budget.** Lower it if your graphics card's memory fills up (the VRAM row of the F9
overlay). The game's own budget is 6236 MB as a Series X and 3977 MB as a Series S; a value at or
above that changes nothing.

### Opening animations

| # | Name | What you see |
|---|---|---|
| 1 | Classic | The window fades in and the page's pieces slide into place. |
| 2 | Logo to corner | The logo appears centred on black, then glides to its corner as the page fades in. |
| 3 | Scene fade-up | The art fades up from black out of a slight zoom, then the controls rise in. |
| 4 | Sidebar wipe | The sidebar is there at once; a soft-edged wipe opens the page. |
| 5 | Loading line | The centred logo with a line growing under it, then it dissolves into the page. |
| 6 | Quiet | The finished window fades in; nothing moves. |
| 7 | Logo + scene | The logo goes to its corner, rests, then the scene fades up and the controls rise in. |

## Updating

1. Download the new `larp.zip`.
2. Put it next to `Launcher.exe`. The launcher can be open or closed.
3. Confirm the prompt.

The update replaces `bin\`, the scripts, `README.txt`, `BUILD.txt` and anything new in the zip, and
merges `options.ini` so your values stay. `data\`, `cache\`, `logs\`, `game-dir.txt` and
`launcher.ini` are left alone. If anything fails, the old files are put back. Afterwards the zip goes
to the Recycle Bin.

## Customising

The backgrounds and game logos are built into `Launcher.exe` and written into `assets\` on first
start. From then on the launcher uses the files in `assets\`.

- **Backgrounds:** add or remove `.jpg`, `.png` or `.bmp` files in `assets\backgrounds`. With the
  folder empty, Settings > Background picture uses a single picture instead.
- **Logos:** `assets\logos\full_size_logo.png` (the title on the Play page) and `symbol_logo.png`
  (the sidebar icon). A deleted logo is restored at the next start.
- **Fonts:** the launcher is designed around Helvetica Now, which is a commercial font and isn't
  included. Put its `.ttf` or `.otf` files in `assets\fonts`, or install it in Windows, and the
  launcher uses it; otherwise it uses Arial.

## Building from source

Requires the [.NET SDK](https://dotnet.microsoft.com/download) 6 or later. The exe targets .NET
Framework 4.8, which Windows already has.

```powershell
powershell -ExecutionPolicy Bypass -File launcher\build.ps1
```

This builds `launcher\out\Launcher.exe` and copies it into the package's folder. Close the launcher
first, since a running exe can't be replaced.

<details>
<summary>Source layout</summary>

| File | Contents |
|---|---|
| `Program.cs` | Entry point; finding the package; reading and writing its files |
| `MainForm.cs` | The window: Play, Settings and Log pages, launching larp, the update watcher |
| `Opening.cs` | The seven opening animations |
| `Controls.cs` | Theme, fonts and the custom controls (hero picture, sidebar, tiles, buttons) |
| `Dialog.cs` | Dark message boxes and card headers |
| `Animation.cs` | The shared animation clock, easing, fades and slides |
| `GdiBitmap.cs` | Fast GDI bitmaps used to composite animation frames |
| `Updater.cs` | Reading, staging and applying `larp.zip` updates, with rollback |
| `Setup.cs` | The first-start window that installs larp from a zip |
| `Native.cs` | Windows details: rounded corners, window and taskbar icons, app identity |
| `mark.png`, `icon.ico` | The launcher's logo and the app icon (both embedded in the exe) |
| `art\backgrounds`, `art\logos` | The default artwork, embedded in the exe and written into `assets\` on first start |

</details>

<details>
<summary>How it stays fast</summary>

- Animations are composited from pictures of the page drawn once before they start, instead of
  moving live controls.
- The background picture is decoded and scaled on another thread while the window is built.
- Fonts are loaded from their files directly; listing every installed font took seconds on systems
  with thousands of them.
- .NET multi-core JIT compiles the launcher's code ahead on other cores after the first start.
- One timer drives all animations and stops when nothing moves.

</details>

## Troubleshooting

> [!NOTE]
> Ignition only starts larp. If GTA VI doesn't launch, crashes or runs badly, check [larp's GitHub
> page][larp] or ask in [larp's Fluxer channel][fluxer]. Include `logs\play.log` (also on the Log page) and
> `BUILD.txt` with your report.

<details>
<summary>It shows "Install larp" and waits</summary>

larp isn't installed yet. Put the larp release zip in the same folder, or click
**Choose larp.zip**. Zips without `bin\larp.exe` inside are ignored.
</details>

<details>
<summary>The Play page says "No game folder yet"</summary>

Set the game folder in Settings. It must be the folder that contains `game_scarlett_master.exe`.
</details>

<details>
<summary>The taskbar shows an old name or icon</summary>

Unpin the launcher and pin it again.
</details>


## Credits

- **[larp][larp]**, the fork of **[VIctory][victory]** that runs the game, by their respective authors.
  The VIctory repository has since been taken down.
- The translation layers, upscalers and other components larp uses, by their respective authors.

## Disclaimer

Ignition is an unofficial, fan-made launcher. It is not affiliated with, endorsed, sponsored or
approved by Rockstar Games, Take-Two Interactive or Microsoft. Grand Theft Auto, its names, logos and
artwork, Xbox and all other trademarks and copyrighted material belong to their respective owners
and are used here only to identify the game. Ignition does not include the game: it needs your own
copy.

Ignition is only a front end, made separately: its author made the launcher and nothing else, and is
not affiliated with the makers of larp, its translation layers or any other tools and components it
starts. Those belong to their respective authors.

## License

Ignition's source code is released under the [MIT License](LICENSE): you can use, change and
redistribute it freely, as long as the copyright notice stays with it.

The license covers only the launcher's own code and build files, and its own logo and icon. It does
not cover:

- the Grand Theft Auto VI artwork in `art\` and shown in `docs\`, which belongs to Rockstar Games /
  Take-Two Interactive;
- larp, VIctory, and the translation layers and other software the launcher installs or starts, which
  have their own licenses;
- the game, which is not included;
- fonts, none of which are included.

[larp]: https://github.com/gamingwithhomie/larp
[victory]: https://github.com/Marvisak/VIctory
[fluxer]: https://fluxer.gg/AIsq2bg7
