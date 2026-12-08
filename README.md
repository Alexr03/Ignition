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
- Installs larp on first start, either downloaded from GitHub or from a zip or folder you already
  have. The **larp** dropdown offers four builds, each from its own GitHub releases and kept up to
  date from there: **larp [CNF]**, **larp [LarpCity]**, **larp [DelusionFix]** and **larp [dilih]**.
  The same dropdown is under **Settings > Game > Translation layer**, next to Darner and Custom.
- Finds larp already next to it: on first start, a larp zip or an unzipped larp folder beside
  `Launcher.exe` (up to two folders deep) is offered with **Use it**, or **No, see other options**.
- Runs any other fork of larp too, with no list of supported forks. Pick **Custom** and give the
  fork's GitHub repository, or choose its zip or the folder it was unzipped into with **Is your fork
  not on GitHub?**, or drop the zip next to `Launcher.exe` at any time. Ignition looks for `larp.exe`
  anywhere in it (in a `bin\` folder, or with its files around it, or under another name, found by
  what it holds) and lays the files out the way it keeps larp's own. A build whose `BUILD.txt` isn't
  larp's, or that has none, is a fork: it is named from the zip's or folder's name, its `BUILD.txt` or
  its changelog, so the version shown is the fork's and its updates are compared by that version.
  Its launch script (`bin\launch.ps1`) is read, never run, and the switches it would set from
  `options.ini` are passed to larp, with `bin\extra-env.txt`. Libraries a fork leaves to its own setup
  script (`SDL3.dll`, `D3D12\`) are kept from the larp it replaces. Before installing, Ignition says
  what it found. Saves and settings stay in Ignition's `data\`, so Settings and the Saves tab work as
  with larp; an unzipped folder that was played from brings its `data\` along on first start.
- Also runs [Darner](https://github.com/tyr0nsur/Darner), another translation layer (NVIDIA RTX cards
  only). Pick larp or Darner under **Settings > Game > Translation layer**; Ignition downloads and
  updates Darner from its GitHub releases, starts it with `darner.exe play`, keeps its settings in
  Darner's own `darner-settings.txt`, and follows it when its F1 menu saves and restarts.
  With Darner, Settings shows Darner's own settings in place of larp's: its presets, resolution, DLSS, ray tracing,
  Reflex, sharpening, frame generation, lighting, screen effects, texture quality and video memory, display and
  controls, plus auto-detect for the PC. They are written into `darner-settings.txt` the way its F1 menu writes them,
  and what F1 saves shows in Ignition. Switching the layer opens Ignition again on Settings, where it was, with the
  other layer's settings.
- Checks GitHub at start for new versions of larp and of Ignition itself, and installs them when you
  agree. The larp build is matched to your graphics card (NVIDIA, or larp's AMD test build on Radeon
  cards). A failed update is rolled back.
- A background slideshow, or a single picture of your choice. The slideshow stops while the game runs.
- Seven opening animations, picked in Settings or replayed with Ctrl+1 to Ctrl+7.
- Backs up your saves before every larp update, or whenever you ask.
- A save manager on the **Saves** tab: rename a save, play from it, export it to a zip and import it
  on another PC, restore a backup, open its folder, or delete it (to the Recycle Bin, after a backup).
  Coming from another launcher? **Transfer saves** finds the saves it kept (larp's own folder, Darner,
  a fork's own folder such as `%APPDATA%\GimzzyLarp`, or a folder you pick) and copies them in. The other launcher keeps its copies.
- All of larp's graphics settings in Settings, written into larp's `settings.ini`, in larp's own two parts:
  - **What larp confirms works:** resolution, upscaler and mode, sharpening, frame generation, Reflex, texture
    detail, motion blur, HUD and the like.
  - **Untested game settings:** render distance, quality levels, shadows and ray tracing, reflections, water and
    the rest. larp passes these to the game, but its authors haven't confirmed the game uses them, so many may
    change nothing.

  At the top, **What the game uses** says what you'll get: the upscaler and its mode with the size it renders at,
  frame generation, Reflex and texture detail, with Default spelled out as what larp picks by itself. The upscaler
  and frame generator are cards that say who makes each, what it does and whether it runs on this PC. Every option
  has a line on what it does. Ignition reads the setting names of larp 1.2.4 and those of older builds.

  Groups have a **Lowest** button, and there are presets and **Auto-detect for this PC** (by graphics card,
  video memory and screen). They are locked while the game runs, because larp's F10 menu would overwrite a change
  made meanwhile; what F10 saved shows in Ignition after the game closes.
- Which graphics card the game runs on and which sound output it plays on, set as Windows' own per-app settings
  (the Graphics settings page and the volume mixer), so they also show there. With larp, Settings lists which
  upscalers and frame generators this PC can use (by the card and the files in `bin\`), and the upscaler and frame
  generator lists mark the ones it can't with "not on this PC".
- The game's window is called **Grand Theft Auto VI** in place of the game's code name, with its logo as the window
  and taskbar icon. `larp.exe` itself gets the same name and logo in its file details, so Task Manager lists it as
  Grand Theft Auto VI too; the file keeps its name, because the graphics driver's settings for larp go by it.
- **Copy bug report** puts your versions, graphics card, driver, settings and the end of the log on
  the clipboard, sized for one Discord message.
- Shows the size of the shader cache and clears it when needed. **Prepare shaders** compiles the shaders without
  playing and then says how many were new. After the first full compile there is nothing left to do until a larp or
  driver update or a cleared cache, so it tells you that before it starts.
- A controls window with **Keyboard & mouse** and **Controller** tabs. Each key row says what it does in the game
  and which controller button it stands for. The keys come in three layouts:
  - **PC**: Space jumps, Shift runs, Ctrl crouches, R reloads, for the game's own Default control scheme.
  - **larp's default**: for the game's Classic control scheme.
  - **Custom**: whatever you change.

  Ignition moves an untouched `controls.ini` to the PC layout once. Click a key to rebind it. The window also has
  mouse sensitivity, the mouse camera (direct, or as a stick), VISE's own mouse and keyboard plugin on or off,
  and the controller's input mode, button prompts and DualSense triggers and light
  bar. Saved to `controls.ini`.
- A **Crash** tab: type the code the game ended with (or the `+0x…` number from `crashes.log`) for
  what it usually means and how to fix it, plus a list of common problems and their solutions.
- A Mods tab: browse mods as cards or a list in three sizes, search and filter them, open one to read what it does and see its pictures and videos from its GitHub, and install, update or uninstall it in one click. A Load order view turns each mod on or off and sets the order they load in. Mods load through [VISE](https://github.com/letilav0/VISE), which Ignition installs and keeps up to date by itself; one switch turns VISE, and every mod and ReShade with it, on or off. It works with Darner too: there VISE and ReShade go beside `darner.exe`, mods made for Darner go into Darner's own mods folder, and larp and Darner each keep their own installed mods. The list is [`mods.json`](mods.json), and [MODS.md](MODS.md) explains how a mod is added.
  Rest the pointer on the tab to pick its other page, **ReShade**; a click opens the mod browser.
- **Mods > ReShade** installs [ReShade][reshade] in one click: the newest version from
  reshade.me, put beside `larp.exe` (or `darner.exe`) as `dxgi.dll` (its setup is never run, the DLL is taken out of it).
  Pick a look (Sharper, Vivid, Cinematic, None, or your own from ReShade's menu), the keys for its menu,
  effects and screenshots, its frame-rate counter and performance mode, and where screenshots go.
  The effect packages are the same list ReShade's own setup offers, each downloaded from its GitHub;
  unticking one takes it out again. **Open effects folder** opens `reshade-shaders\Shaders`, where your
  own `.fx` effects go. ReShade can be turned off or uninstalled (to the Recycle Bin), and
  it stays in place when larp updates.
- Turns mods in `mods\` (Darner's own mods folder with Darner) on and off, or starts the game without any:
  for that start VISE, ReShade and Darner's mod DLLs are held back too, and come back when the game ends.
- Closes the game the way its own close button does, so larp keeps the pipelines it compiled and
  the next start doesn't compile them again.
- Shows in Discord what you're doing (playing, or which page of the launcher you're on, with the time) and your
  GTA VI play time in all (Rich Presence).
- Nine languages: English, German, Spanish, Portuguese (Brazil), French, Italian, Russian, Polish
  and Turkish.
- Four designs, each arranging the whole window its own way, with its own fonts, corners and letter case
  (the Settings, Log and Crash pages and the popups change with it):
  - **Classic**: the sidebar and the picture, labels in capitals.
  - **Showcase**: a top bar, a play card at the bottom right, quick-access cards and a footer; Settings has a
    row of section pills.
  - **Dashboard**: the picture in a framed card, with a status and updates column and shortcut posters;
    Settings has a section list down its left side.
  - **Library**: an icon rail, a big heading, a banner and poster cards; Settings has filter-style sections.
  The designs other than Classic write labels in sentence case. Their shortcut tiles each show a still picture
  from the backgrounds folder (or part of background.jpg); only the big picture changes.
- Seven color sets, separate from the design (any colors go with any design): Ignition, Neon, Terminal,
  Daylight (light), Amber, Ember and Paper (light).
- Graphics settings: frame rate, stream budget, resolution, upscaler, frame generation, Reflex, texture detail, and
  the game's own quality settings (shadows, ray tracing, reflections, lighting …), written into larp's settings.ini.
- Three Play page layouts for the Classic design: Classic, Minimal and Centered.
- Can install larp from another GitHub repository (a fork) in place of larp's own releases.
- Warns when the graphics driver is more than about nine months old.
- Shows your total play time and this session's on the Play page.
- Shortcuts to the saves folder, the log, the game folder and the package folder, and a desktop
  shortcut on request.
- Opens in under a second and uses no CPU while idle.
- Dark title bar, rounded corners on Windows 11 and high-DPI scaling.

<table>
  <tr>
    <td><img src="docs/screenshot-settings.png" alt="Settings"></td>
    <td><img src="docs/screenshot-settings-launcher.png" alt="Launcher settings"></td>
  </tr>
  <tr>
    <td align="center"><sub>Settings: game folder, controls, mods</sub></td>
    <td align="center"><sub>Settings: language, design, colors, play page layout</sub></td>
  </tr>
  <tr>
    <td><img src="docs/screenshot-mods.png" alt="Mods"></td>
    <td><img src="docs/screenshot-mod-page.png" alt="A mod's page"></td>
  </tr>
  <tr>
    <td align="center"><sub>Mods: VISE, search, filters, cards or a list in three sizes</sub></td>
    <td align="center"><sub>A mod's page (showcase design): its pictures and videos from GitHub, Install</sub></td>
  </tr>
  <tr>
    <td><img src="docs/screenshot-crash.png" alt="Crash"></td>
    <td></td>
  </tr>
  <tr>
    <td align="center"><sub>Crash: look up an exit code, step-by-step fixes, common issues</sub></td>
    <td></td>
  </tr>
</table>

## Requirements

| | |
|---|---|
| **OS** | Windows 10 or 11, 64-bit |
| **Runtime** | .NET Framework 4.8 (included with Windows 10 1903 and later) |
| **GPU** | An NVIDIA card with a current driver. larp also publishes a test build for AMD Radeon cards, which Ignition picks on PCs that have one |
| **Game** | Your own copy of the game's Xbox Series files, with `game_scarlett_master.exe` |
| **larp** | Downloaded by Ignition on first start, or a larp zip or folder you already have |
| **Darner** (optional) | An NVIDIA RTX card; downloaded by Ignition from Darner's GitHub releases |

## Installation

1. Put `Launcher.exe` in an empty folder and run it.
2. If larp is already next to `Launcher.exe` (a zip, or a folder it was unzipped into), Ignition
   asks whether to use it. Otherwise, pick what to install: the **larp** dropdown gets the newest
   build of the one you pick (CNF, LarpCity, DelusionFix or dilih) for your graphics card from its
   GitHub releases and installs it into the folder; **Darner** gets Darner; **Custom** asks for a
   larp fork's GitHub repository, and **Is your fork not on GitHub?** under it takes the fork's zip
   or folder instead. A zip put next to `Launcher.exe` while the window waits is installed as soon
   as it appears.
3. Click **Choose a folder** on the Play page and pick the game folder (the one that contains
   `game_scarlett_master.exe`). The button says **Play** from then on.

A zip dropped next to the launcher while it waits goes to the Recycle Bin after installing; one
picked, or found and used at the start, is left where it is, and so is a folder; a downloaded one is
deleted. If the folder already has other files in it,
Ignition asks first.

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
├── controls.ini            your keyboard and mouse keys (made by Edit controls)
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
├── backups\                zipped copies of data\ (the newest 10)
└── logs\play.log
```

</details>

## Usage

| Where | What it does |
|---|---|
| **Play** | Starts the game as the selected console. While it runs the button becomes **Stop** and the game's settings are locked. Until a game folder is set it says **Choose a folder** and opens the folder picker. |
| **Console** | Xbox Series X or Series S. Remembered between runs. |
| **&#8942; menu** | Settings, open the game folder, open the log, saves folder, copy bug report, desktop shortcut, package folder. |
| **Settings** tile / tab | Everything in [Settings](#settings). |
| **Log** tile / tab | The game's output, live. |
| **Crash** tab | Looks up the code the game ended with, and lists common problems and their solutions. When the game crashes, its code is already filled in here. |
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
| | Sound output: Windows' default or one of the PC's outputs, set for the game each time it starts | `launcher.ini` (`game_audio`, `game_audio_name`); Windows keeps it for the game's exe |
| | Edit controls: keyboard and mouse keys and sensitivity; controller input mode, button prompts, DualSense triggers and light bar | `controls.ini`, `launcher.ini` (`controls_mode`, `prompts`, `ds_triggers`, `ds_trigger_rumble`, `ds_lightbar`) |
| | Mods: tick the ones to load, or start without any | `mods\` (unticked ones end in `.off`), `launcher.ini` (`no_mods`) |
| | Saves: back up now, open the backups folder | `backups\` |
| | larp's graphics: presets, auto-detect, and every setting by group | the game's `settings.ini` |
| | Shader cache: its size, and clearing it | `cache\` |
| | Graphics card: the cards and drivers, which one the game runs on (shown when the PC has more than one), and what larp can use on it | Windows' graphics preference for `larp.exe` or `darner.exe` (`HKCU\Software\Microsoft\DirectX\UserGpuPreferences`) |
| **Performance** | Frame rate: 30, 40 or 60 fps | `options.ini` (`frame_rate`) |
| | Stream budget: the game's default, or a value in MB | `options.ini` (`stream_budget`) |
| **Launcher** | Language (Ignition restarts in it) | `launcher.ini` (`language`) |
| | Design: Classic, Showcase, Dashboard or Library (Ignition restarts in it) | `launcher.ini` (`design`) |
| | Colors: Ignition, Neon, Terminal, Daylight, Amber, Ember or Paper | `launcher.ini` (`colors`) |
| | Play page layout: Classic, Minimal or Centered | `launcher.ini` (`layout`) |
| | Show in Discord what you're playing | `launcher.ini` (`discord`, `discord_app_id`) |
| | Opening animation | `launcher.ini` (`opening`) |
| | Background picture: slideshow, a picture of your own, or the default | `assets\` |
| | Show Ignition's version under the logo (off by default) | `launcher.ini` (`show_version`) |
| | Check GitHub for updates at start, and **Check now** | `launcher.ini` (`github_updates`) |
| | larp build: Auto, NVIDIA or AMD | `launcher.ini` (`larp_build`) |
| | larp source: larp's own releases, or another GitHub repository as `owner/name` | `launcher.ini` (`larp_repo`) |
| **About** | Build information, graphics card and driver, font in use, disclaimer | |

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

At start, Ignition looks at the releases of [larp][larp] and of [Ignition][ignition] on GitHub. When
there is something newer it asks, with three choices: update now, not now, or skip that version.
**Settings > Launcher > Check now** looks again on demand (it also offers skipped versions), and the
check at start can be turned off there. It uses GitHub's public API without an account.

**larp.** The build is picked to suit the graphics card: the stable NVIDIA build, or larp's AMD test
build on a PC with a Radeon card and no NVIDIA card. **Settings > Launcher > larp build** can force
either one, for example on a laptop with two graphics chips; switching builds installs the FULL zip.
The prompt shows the release's notes, so you can see what changed before installing. If your installed larp is the same minor version
(1.1.x to 1.1.y) and the same build, the small UPDATE zip is used; otherwise the FULL zip.

**Ignition.** The new `Launcher.exe` is downloaded, put in place of the running one, and started.
The old one is removed at the next start.

**From a zip.** You can still put a larp zip (FULL or UPDATE) next to `Launcher.exe`, open or
closed, and confirm the prompt.

A FULL zip replaces `bin\`, the scripts, `README.txt`, `BUILD.txt` and anything new in the zip, and
merges `options.ini` so your values stay. An UPDATE zip replaces only what it brings (`larp.exe`,
its scripts, the shader replacements) and keeps the DLLs, DLSS, FSR and D3D12 files already in
`bin\`. Either way `data\`, `cache\`, `logs\`, `game-dir.txt` and `launcher.ini` are left alone, and
if anything fails the old files are put back. Before any larp update, `data\` is zipped into
`backups\`. If VISE, mods or ReShade are installed, a FULL zip first asks what to do with them:
**Update with mods** brings them into the new `bin\` as they are, **Update without mods**
uninstalls every mod and leaves VISE and ReShade behind with the old `bin\`, and **Cancel** changes
nothing. Downloads are kept in `%LOCALAPPDATA%\Ignition\downloads`
until they are installed.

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
| `Updater.cs` | Reading, staging and applying larp zips (FULL and UPDATE), with rollback |
| `Extras.cs` | Graphics card and driver, bug report, shader cache, save backups, play time, desktop shortcut |
| `GitHub.cs` | Release checks for larp and Ignition, graphics-card detection, downloads, replacing the launcher |
| `Setup.cs` | The first-start window that installs larp (from a zip or GitHub) or Darner |
| `Darner.cs`, `MainForm.Darner.cs`, `DarnerSettings.cs` | Darner: its releases, installing and updating it, its settings file and the F1 rows Settings shows, and the translation layer section in Settings |
| `Mods.cs`, `ModsPage.cs`, `ModViews.cs`, `Vise.cs` | The Mods tab: the list from mods.json and each mod's gallery from its README, installing, uninstalling, turning mods on and off and their load order, the browser page with its cards, list and gallery, and installing VISE and turning it on and off |
| `ReShade.cs`, `MainForm.ReShade.cs` | Mods > ReShade: downloading ReShade and its effect packages, `ReShade.ini`, the looks, and the page |
| `bridge\` | `vicehook-bridge.asi` (C, built with `build.cmd`): the VISE plugin that starts ViceHook for ViceHook mods like Kerosene. Ignition carries the built file. |
| `MainForm.Features.cs` | The Crash tab, play time, Play page layouts, Discord, mods, language and larp source settings |
| `ControlsWindow.cs` | The controls window (keyboard & mouse, controller) |
| `LarpSettings.cs`, `MainForm.Graphics.cs` | larp's graphics settings, their groups, presets and auto-detect, and the Graphics section in Settings |
| `Saves.cs`, `SavesPage.cs`, `SaveWindow.cs` | The save manager: reading larp's save folders, renaming, exporting, importing, restoring and deleting saves |
| `CrashHelp.cs` | Crash codes, what they mean and how to fix them; the common problems |
| `DiscordPresence.cs` | Discord Rich Presence over Discord's local pipe |
| `Design.cs` | The designs (arrangement, font, corners, letter case) and the color sets, combined and read by `Theme` at start |
| `MainForm.Shells.cs`, `Shell.cs` | The Showcase, Dashboard and Library arrangements, and their chips, console switch, brand mark and Settings section list |
| `Lang.cs`, `lang\*.txt` | The languages: each file pairs the English text with its translation (embedded in the exe) |
| `Hardware.cs`, `MainForm.Hardware.cs` | The graphics cards and what larp can use on them, Windows' per-app graphics preference and sound output, and their Settings rows |
| `GameWindow.cs` | Names the game's window Grand Theft Auto VI and gives it the game's icon and taskbar identity |
| `ExeIdentity.cs` | Writes the name Grand Theft Auto VI and the game's logo into `larp.exe`'s file details, for Task Manager |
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
> page][larp] or ask in [larp's Fluxer channel][fluxer]. Click **Copy bug report** on the Log page (or in
> the &#8942; menu) and paste it with your question, and attach `logs\play.log` for the whole log.

<details>
<summary>It shows "Install larp" and waits</summary>

larp isn't installed yet. Pick a build from the **larp** dropdown, put a larp zip in the same
folder, or choose a zip or folder under **Custom**. Zips without a `larp.exe` inside are ignored, and
so are UPDATE zips, which only update an installed larp.
</details>

<details>
<summary>The Play button says "Choose a folder"</summary>

No game folder is set yet. Click it and pick the folder that contains `game_scarlett_master.exe`
(or set it in Settings).
</details>

<details>
<summary>The update check says it couldn't reach GitHub</summary>

The check needs an internet connection to `api.github.com` and `github.com`. GitHub also limits how
often one address may ask (60 times an hour), which a normal start never comes close to. Updating
from a zip works offline.
</details>

<details>
<summary>Pipelines compile again every time I start the game</summary>

larp writes what it compiled when the game closes. Close the game with its own close button,
Alt+F4 or **Stop**, not Task Manager, and always start it from the same folder. A graphics driver
update, or a larp update that changes shaders, needs one full compile.
</details>

<details>
<summary>The game doesn't start, or its picture is wrong, with ReShade</summary>

Turn ReShade off under **Mods > ReShade** and start the game again. If it works then, try the **None**
look, or switch on **Performance mode**. Ignition won't put ReShade in when `bin\` already has a
`dxgi.dll` from another tool.
</details>

<details>
<summary>The taskbar shows an old name or icon</summary>

Unpin the launcher and pin it again.
</details>


## Credits

- **[larp][larp]**, the fork of **[VIctory][victory]** that runs the game, by their respective authors.
  The VIctory repository has since been taken down.
- **[VISE][vise]**, the mod loader the Mods tab installs, by **[Letilav](https://github.com/letilav0)**.
- **[ReShade][reshade]**, by **crosire**, and the effect packages it lists, by their authors.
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
- larp, VIctory, VISE, ReShade, and the translation layers and other software the launcher installs or starts, which
  have their own licenses;
- the game, which is not included;
- fonts, none of which are included.

[larp]: https://github.com/gamingwithhomie/larp
[victory]: https://github.com/Marvisak/VIctory
[vise]: https://github.com/letilav0/VISE
[reshade]: https://reshade.me
[fluxer]: https://fluxer.gg/AIsq2bg7
[ignition]: https://github.com/zro-zro-zro-zro/Ignition/releases
