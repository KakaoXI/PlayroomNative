# PlayroomNative — Astro's Playroom (PPSA01325) on Windows with AnyKyty

<a href="https://recomplauncher.com/game/playroomnative"><picture><source media="(prefers-color-scheme: dark)" srcset="https://recomplauncher.com/assets/press/launcher/badge-light.svg"><img alt="Get it on RecompLauncher" src="https://recomplauncher.com/assets/press/launcher/badge-dark.svg" height="48"></picture></a>
<a href="https://recompstore.com/dev/kakaoxi"><picture><source media="(prefers-color-scheme: dark)" srcset="https://recompstore.com/assets/press/verified-light.svg"><img alt="Verified developer on RecompStore" src="https://recompstore.com/assets/press/verified-dark.svg" height="48"></picture></a>

An unofficial Windows port of **Astro's Playroom** (PS5, 2020, title ID `PPSA01325`, version `01.905.000`), built on
your PC from your **own decrypted dump** with [AnyKyty](https://github.com/simnJS/AnyPS5/tree/AnyKyty). It comes with
a settings launcher, PC keyboard and mouse controls, DualSense support and **NVIDIA DLSS** on RTX cards.

> **NVIDIA DLSS support was contributed by [@miomjon](https://github.com/miomjon)**
> ([PlayroomNative-DLSS](https://github.com/miomjon/PlayroomNative-DLSS)): DLSS Super Resolution in place of the
> game's own TAA, fed with the game's motion vectors and depth, with the HUD and the map kept at full resolution.
> Thank you! AMD FSR 2 and 3, for every graphics card, are coming soon.

> **No game files are in this repository or in its releases**: no executable of the game, assets, shaders, keys,
> saves or firmware. You need your own legally obtained, decrypted dump of the game: a folder with `eboot.bin`,
> `sce_sys\` and the game data. Not affiliated with or endorsed by Sony Interactive Entertainment or Team ASOBI.

## How to play

### 1. Release package (recommended)

1. Download **`PlayroomNative-<version>-Windows-x64.zip`** from the
   [latest release](https://github.com/KakaoXI/PlayroomNative/releases/latest) and unzip it anywhere.
2. Start **`PlayroomNative.exe`**, choose the folder of your dump (**Folder...**) or its `.zar` archive (**.zar...**),
   and press **Convert**. It takes under a minute: the dump is only read, and its data is linked, not copied.
3. Press **Play**.

Nothing else has to be installed: no Python, compiler or extra download. Windows 10/11 x64 and a graphics card with
Vulkan 1.3 are needed.

### 2. RecompLauncher

The package includes a [`recomplauncher.json`](Source/package/recomplauncher.json), so
[RecompLauncher](https://recomplauncher.com) can install it from the releases, ask for your dump, convert it, show the
settings on the game's page and keep it up to date. Get it from its
[RecompLauncher page](https://recomplauncher.com/game/playroomnative).

### 3. From source

Double-click **`install.bat`** (or run `powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1`). It checks
Git and Python and installs only what is missing, asking first. Then it:

- finds and checks your dump;
- builds AnyKyty from the pinned commit and downloads the fonts (every download is checked by SHA-256 or a pinned
  commit);
- converts the game;
- builds `PlayroomNative.exe` and creates a desktop shortcut.

The first install takes 10–30 minutes and about 15 GB. Details and the manual steps: [BUILD.md](BUILD.md).

### Checking your copy

Your dump is checked before anything is converted, so a wrong copy is refused with a one-line reason instead of
crashing later:

| Who checks | What | When it fails |
|---|---|---|
| RecompLauncher (`inputs` → `check` in `recomplauncher.json`) | the folder has `eboot.bin`, and its title ID is `PPSA01325` | another game's copy is refused with the ID it has |
| `PlayroomNative.exe` (window, `--prepare`, also inside a `.zar`) | `sce_sys\param.json` is readable, its title ID is `PPSA01325` and its `contentVersion` is `01.905.000` | "This is not Astro's Playroom (PPSA01325)." or "Version … found; only 01.905.000 is supported." |
| The conversion | `eboot.bin` is a decrypted executable the relinker can read | the conversion stops and the log says why |

RecompLauncher's "verified copy" badge (`dumps`) is not used: it compares the CRC32 of a single disc image with
[Redump](http://redump.org), and a PS5 dump is a folder of thousands of files with no Redump entry. Its values must
never be guessed, so a copy is checked by title ID and version instead.

## What the release package contains

| In the zip | What it is |
|---|---|
| `PlayroomNative.exe` | the launcher: settings window, Convert, Play (also `--prepare` / `--play` for RecompLauncher and scripts) |
| `recomplauncher.json` | how RecompLauncher sets the game up, starts it and shows its settings |
| `runtime\relinker.exe`, `runtime\libs\` | AnyKyty built from the commit in `SOURCE.txt` with the project patches in `licenses\anykyty-patches\`: the relinker and the PS5 system libraries with the Kyty graphics core (GPL-2.0), plus the MinGW runtime DLLs |
| `runtime\zarextract.exe` | reads `eboot.bin`, `sce_module` and `sce_sys` out of a dump packed as `.zar` (AnyKyty's ZArchive and zstd libraries) |
| `runtime\patches\`, `runtime\input\` | the game patches ([PATCHES.md](PATCHES.md)) and the keyboard/mouse profile |
| `runtime\fonts\` | Noto Sans substitutes for the console's system fonts (SIL OFL 1.1) |
| `licenses\`, `SOURCE.txt`, `LICENSE`, `THIRD_PARTY_NOTICES.md` | license texts of every component, and where the exact source of each binary is |
| `README.txt` | short instructions |

Converting creates `Output\anykyty\` beside the launcher: `AstroPlayroom.exe` made from your dump, the libraries,
and `app0\` with links to your dump's data. Saves are in `Output\anykyty\_sd_mem`, logs in `Logs\`. Nothing is
written into the dump.

### Dumps packed as .zar

A [ZArchive](https://github.com/Exzap/ZArchive) (`.zar`) of the dump folder takes about 13 GB instead of more than
30 GB. Two forms work:

- **One `.zar` of the whole dump folder**, with `eboot.bin` at the top of the archive. Choose it with **.zar...** in
  the launcher, or pass `--prepare --game <file.zar>`.
- **A dump folder** with `eboot.bin`, `sce_module\` and `sce_sys\` loose, and the rest of the data in a `.zar` beside
  them, for example `app0.zar`. This form also works from RecompLauncher, which asks for a folder.

The conversion copies `eboot.bin`, `sce_module` and `sce_sys` out of the archive. It then places the archive beside
the game as `Output\anykyty\app0.zar`, which AnyKyty reads directly. Where the archive is, matters:

- **Same drive as PlayroomNative**: a hard link, with no copy and no extra space.
- **Another drive**: a symbolic link, which needs Windows' developer mode; otherwise the archive is copied. Putting
  PlayroomNative on the same drive as the archive avoids the copy.

### How releases are made

Every release package is built by GitHub Actions ([`release.yml`](.github/workflows/release.yml)) from the tagged
source, on GitHub's servers, not on a personal PC. The run's summary shows the zip's SHA-256. A new release starts as
a draft, is tested, and only then published; RecompLauncher only offers published releases. The packaging script
refuses a zip that contains game files or folder names of the machine that built it.

## The launcher

`PlayroomNative.exe` (v0.3.0) is a full-window launcher with a sidebar, in **English, Italian, Russian, French and
Spanish** (follows Windows, or pick one at the bottom of the sidebar). It opens in a window or **full screen** (F11,
remembered; RecompLauncher's Big Picture mode opens it full screen). The background is your own game's art, read at run
time from your converted game or dump (`sce_sys\pic1.png`): no game art is part of the program or the package. The
settings live in `PlayroomNative.settings.json` beside it, a JSON file you can also edit:

| Section | Settings |
|---|---|
| Play | **Play**, dump folder or `.zar`, Convert / Update, Saves, Logs, your graphics card and what it can do (DLSS, GTX mode), Xbox controller tips |
| Graphics | resolution (follow the display, 1080p, 1440p, 4K or any `WIDTHxHEIGHT`), aspect ratio (16:9, 16:10, 21:9, 21:10), window / fullscreen / borderless, frame-rate limit, VSync, upscale type (game TAA or DLSS on NVIDIA RTX), DLSS mode, output filter (FSR 1, CMAA2, sharpening), HDR, stretch, NVIDIA DLSS indicator switch |
| Controls | Xbox / other pads (Back + sticks for tilt and touchpad), player 1 = last used controller, adaptive trigger strength, vibration and Xbox pad haptics (sliders), tilt angle, microphone, mouse camera speed, touchpad swipe with the mouse (free cursor, or a held key), mouse tilt and its strength |
| Advanced | game language, performance overlay, shader-compiling mode, GPU, hardware ray tracing (kept off on GTX 16 cards, off by default on AMD Radeon), "Compiling shaders" notice, frame-time recording |
| About | version, credits, links |

Command line and every option: [BUILD.md](BUILD.md#launcher-playroomnativeexe) (`--page <section>` opens a section).

**Upscale type** defaults to **Game Original (TAA)**. Choose **DLSS** to select Quality, Balanced, Performance, or Ultra Performance. **Resolution** still controls the output size and **Output filter** retains the existing presentation filters.

**Aspect ratio** (Graphics) widens the picture for 21:9 and 21:10 displays and gives 16:10 displays a taller view: the game's camera is told the new shape, the window is stretched to the display, and the HUD, the menus and the map stay a centered 16:9. Use a window or full screen of the same shape (for example 3440 x 1440 for 21:9, 1920 x 1200 for 16:10). The scene is still drawn into a 16:9 picture (3840 x 2160 or 1920 x 1080) that is stretched, so on a very wide display it is a little softer sideways than a native render; the HUD centering also covers DLSS's replayed HUD (not tested yet). The first Play with a new ratio prepares and caches a matching executable, like a DLSS mode. Full-screen 2D screens (the title screen) stay a centered 16:9 picture with its edge colors extended. See [PATCHES.md](PATCHES.md#aspect-ratio).

DLSS requires an NVIDIA RTX GPU and NVIDIA's `nvngx_dlss.dll`, which is not open source and is not in the package. **RecompLauncher downloads it for you** from NVIDIA's GitHub (Extras step of the setup, signature checked). Without RecompLauncher, put the DLL from NVIDIA's [DLSS](https://github.com/NVIDIA/DLSS) or [Streamline](https://github.com/NVIDIA-RTX/Streamline/releases) release in `runtime\dlss` (the release DLL from `bind`: the one in `development` draws "DLSS SDK - DO NOT DISTRIBUTE" over the game, and the launcher warns about it) beside the launcher, or set `KYTY_DLSS_FOLDER` to its folder. **The game needs a graphics card with mesh shaders**: NVIDIA GTX 16 series or any RTX, AMD Radeon RX 6000 or newer, or Intel Arc. Older cards (GTX 10 series and earlier, RX 400/500, Vega, RX 5000) cannot run it, and the launcher says so. **The processor needs AVX2** (with FMA, BMI1, BMI2, LZCNT and MOVBE), because the game runs the PS5's instructions directly: Intel 4th generation Core (Haswell, 2013) or newer, or any AMD Ryzen. Older processors, such as the Intel Core 2nd/3rd generation or Xeon E3 v1/v2, cannot run it, and the launcher says so. Only DLSS needs an RTX card. On other cards the DLSS choice is greyed out, the launcher says so in bold, and the game's own antialiasing is used. **AMD FSR 2 and 3**, for every graphics card, are coming soon. The first Play in each DLSS mode prepares and caches a matching executable. All modes use the same save folder.

A **"DLSS" text in a corner of the game** is NVIDIA's own DLSS indicator, not part of PlayroomNative: it shows in every game when the indicator is turned on in Windows (NVIDIA app, NVIDIA Profile Inspector or DLSS Swapper set the registry value `ShowDlssIndicator` under `HKEY_LOCAL_MACHINE\SOFTWARE\NVIDIA Corporation\Global\NGXCore`). Turn it off where it was turned on, or set that value to `0`.

DLSS support is the work of [miomjon](https://github.com/miomjon/PlayroomNative-DLSS) (patches `0005`–`0007`). In AnyKyty, NVIDIA's DLSS runs on CUDA, which could not start once AnyKyty had reserved the PS5 address space; patch `0008` starts CUDA first, above the range the game maps at fixed addresses.

**Frame Generation** (NVIDIA DLSS-G through Streamline, from the same contribution) is not offered yet: in AnyKyty, NVIDIA's frame generation does not start (`NGX create feature failed 0xbad0000b`) and switches DLSS off with it. The code is kept; `PLAYROOM_FRAME_GENERATION_EXPERIMENTAL=1` lets a developer try it with a build made with `-StreamlineSdk` ([BUILD.md](BUILD.md)).

## Controls

- **DualSense** works over USB and Bluetooth, including the built-in speaker and haptics. You can connect or
  reconnect a controller during play. With multiple controllers, the last one to connect or send a button
  press takes player 1. Set `ANYPS5_PAD_AUTO_ASSIGN=0` to keep fixed player assignments.
- **Motion (tilt)**: DualSense, DualShock 4 and Switch Pro have a motion sensor and use it. **Xbox controllers (One,
  Series, 360) and most other pads have none**, so tilting them does nothing: instead, **hold Back** (View / Select)
  **and push the right stick** the way you would tilt. The pad stays tilted as long as you hold the stick, and you can
  press L2 / R2 at the same time (zip lines, balancing). Mouse: turn on "Mouse also tilts the controller", capture the
  mouse (middle button or F7) and move it; it stays tilted until you move it back. "Strength" sets how far it tilts.
- **Touchpad on Xbox and other pads**: **Back** alone is the touchpad button. To swipe (the game shows a finger
  sliding on the touchpad), **hold Back and flick the left stick** in that direction: the finger starts in the middle
  of the touchpad and follows the stick; Astro does not walk meanwhile.
- **Vibration**: the launcher's "Vibration" slider scales every controller. On Xbox and other pads the DualSense's fine
  haptics reach the motors at the "Xbox pad haptics" percent (default 20, `ANYPS5_HAPTICS_RUMBLE`); the game's own
  rumble keeps the "Vibration" strength.
- **Adaptive triggers** (DualSense): "Trigger effects" in the launcher sets their strength like the PS5's own "Trigger
  Effect Intensity": Off, Weak (33%), **Medium (66%, the PS5's default)**, Strong (100%), set with a slider from 0 to 100. Before
  v0.3.0 every effect ran at full strength, harder than on a console. Off also works: the game still sees the trigger
  pulled through (gacha machine, minigun). A feedback or vibration trigger counts as pushing only once it moves (as
  KytyPS5 found, KytyPS5/KytyPS5#1132): before, gacha capsules did not break on R2.
- **Tilt angle**: how far Back + right stick or the mouse tilts at full deflection (10-90 degrees, default 45); lower is
  finer for balancing sections.
- **Microphone** (blowing in a few places): the Windows default, or the one chosen in the launcher (a headset, a webcam,
  a DualSense on USB). One that is not plugged in when the game starts falls back to the Windows default.
- **Keyboard and mouse** (PC style):
  - WASD to move, Space to jump, left mouse button to punch.
  - Press the **middle mouse button** (or F7) to use the mouse as the camera.
  - With the cursor free, hold the left mouse button and drag to swipe the touchpad. With the mouse captured, hold
    **Left Alt** (the launcher's "Touchpad key") and move the mouse.
  - F11 for fullscreen, F10 for the performance overlay.
  - Full table: [BUILD.md](BUILD.md#keyboard-and-mouse).

## What this is (and is not)

AnyKyty takes the game's original x86-64 code (`eboot.bin` and its bundled modules) and **relinks** it into a native
Windows executable, `AstroPlayroom.exe`. The game code runs directly on the CPU, with no CPU emulation. It still
depends on a **compatibility runtime**: AnyKyty's reimplementations of the PS5 system libraries (kernel, libc, pad,
audio, save data, …) and the Kyty graphics core, which translates the PS5 GPU command stream to Vulkan. So this is
**not** a source port or a full static recompilation of the game.

On top of a pinned AnyKyty, this project adds:

- **Game patches** applied while relinking ([PATCHES.md](PATCHES.md)): a real-time timestep and physics assert
  handling.
- **The launcher**, including a conversion without Python: a C# port of AnyKyty's `unwrap_self.py`, checked byte for
  byte against the original.
- **The release package** and its RecompLauncher manifest.
- **Build, install and analysis scripts.**

## Base: AnyKyty

| | |
|---|---|
| Repository | <https://github.com/simnJS/AnyPS5> |
| Branch | `AnyKyty` |
| Commit used | [`334040173f`](https://github.com/simnJS/AnyPS5/commit/334040173fef0325fb709057b67420898caf360d) |
| License | GPL-2.0 |
| What it combines | the [AnyPS5](https://github.com/boykopovar/AnyPS5) relinker and system libraries, and the Kyty graphics core ([KytyPS5](https://github.com/KytyPS5/KytyPS5)) in pipelined threads |

The AnyKyty source is used with the project patches in `Source/anykyty-patches/`, which
`Tools/build_anykyty.ps1` applies in order and the release package carries in `licenses/anykyty-patches/`:

| Patch | Change |
|---|---|
| `0001-compile-notice-switch.patch` | `ANYPS5_COMPILE_NOTICE=0` hides the small in-game "Compiling shaders" box (launcher: **Show the "Compiling shaders" notice in game**). The full-screen progress at startup stays. |
| `0002-stick-gyro.patch` | `ANYPS5_STICK_GYRO=1`: on a controller without motion sensors, Back held with the right stick moved turns the motion sensor (`ANYPS5_STICK_GYRO_SPEED` rad/s at full tilt, default 3) instead of the camera. Back alone still presses the touchpad. |
| `0003-mouse-gyro-scale-touch-key.patch` | `ANYPS5_MOUSE_GYRO_SCALE` scales the mouse tilt (launcher: **Strength**, default 0.5). `ANYPS5_MOUSE_TOUCH_KEY` (a key such as `Left Alt`, or `Mouse X1` / `Mouse X2`) held with the mouse captured puts a finger on the touchpad and moves it with the mouse instead of the camera (`ANYPS5_MOUSE_TOUCH_SPEED` touchpad units per count, default 2). |
| `0004-trigger-state-without-dualsense.patch` | Without a DualSense trigger report (DualShock 4, Xbox and other pads, keyboard), the adaptive-trigger state the game asks for (`scePadGetTriggerEffectState`) is worked out from the trigger's travel and the effect the game set, instead of always "off". Fixes the minigun on R2 that aimed but never fired. |
| `0005-playroom-dlss.patch` | DLSS Super Resolution and a native-resolution HUD, including the Options map (by miomjon). |
| `0006-playroom-frame-generation.patch` | Optional Streamline Frame Generation with hardware-checked multipliers (by miomjon; not offered yet, see above). |
| `0007-windows-resource-compiler.patch` | MinGW resource compilation works in Windows paths with spaces (by miomjon). |
| `0008-cuda-before-guest-arena.patch` | With DLSS or Frame Generation chosen, CUDA (which NVIDIA's DLSS runs on) starts before AnyKyty reserves the guest address space, while the range below 512 GB, where the game maps memory at fixed addresses, is held. Without it `cuInit` fails with out of memory and DLSS never starts. |
| `0009-held-tilt-trigger-rumble.patch` | Tilt that holds: on pads without a motion sensor, Back + right stick sets the angle (up to `ANYPS5_TILT_MAX_DEGREES`, default 45) and the accelerometer leans with it, so the game sees the controller tilted (zip lines); the mouse holds its tilt the same way. Off a DualSense, audio haptics reach the motors at `ANYPS5_HAPTICS_RUMBLE` percent (default 30), and only vibration effects rumble Xbox triggers, not resistance. |
| `0010-dualsense-speaker-hotplug.patch` | DualSense speaker audio over USB and Bluetooth, Windows controller reconnection, and automatic player-1 assignment (by miomjon, pull request #4). |
| `0011-trigger-strength.patch` | `ANYPS5_TRIGGER_STRENGTH` (0-100 percent) scales the adaptive trigger effects the game sets, like the PS5's Trigger Effect Intensity; 0 sends them as off and the trigger state then comes from the trigger travel. `ANYPS5_TRIGGER_LOG=1` logs each effect and trigger state. |
| `0012-stick-touchpad-swipe.patch` | `ANYPS5_STICK_TOUCH=1`: on a controller without a touchpad, Back held with the left stick moves a finger from the middle of the touchpad towards its edge (a swipe); the left stick does not move Astro meanwhile. |
| `0016-playroom-aspect-hud.patch` | `PLAYROOM_HUD_ASPECT=<camera aspect>` (set by the launcher's **Aspect ratio**): the final picture is composed with the HUD image blitted into its central 16:9 part, the rest filled from the HUD's own edge column or row, so the window's stretch turns it back into an undistorted centered 16:9 HUD; works on the stock path and on DLSS's replayed HUD. |

The build also maps source paths to relative ones (`-ffile-prefix-map`) so the binaries carry no build-machine folder
names.

## Status (preliminary)

Observed by one tester on Windows 11, i7-13700K, RTX 5080, DualSense, 2560×1440 at 144 Hz. These are results from a
few sessions, **not a verification of the whole game** and not a benchmark.

| Area | Result |
|---|---|
| Boot, menus, saves | work |
| CPU Plaza | playable, mostly 55–60 fps, some stutter |
| Measured run (2026-11-29, CPU Plaza and five worlds, about 3 minutes) | no crash; median 60 fps, 86 % of 30-frame windows at 55 fps or more |
| GPU Jungle | 60 fps in several sections, with some drops and microstutter |
| Cooling Springs | completed (with an earlier runtime; the save carried over) |
| DualSense | haptic feedback works; adaptive triggers not yet verified |
| Keyboard and mouse | playable; mouse camera tuned in v0.1.3 |
| Graphics / audio | no black flashes or audio distortion observed |
| World loading | a freeze of 1–3 s when a world loads |
| Release package and launcher's Play button | conversion tested from a clean folder; starting the game from the package not yet tested by a tester |

## Known issues

- **Memory use looks high** (17-21 GB in Task Manager): most of it is the PS5's 16 GB of shared memory, which AnyKyty
  maps as one block, and game files mapped from disk; Windows can page that out when another program needs memory. The
  game's own private memory is about 7 GB. Lowering the total needs changes in AnyKyty's memory layout and is on the
  roadmap.
- **Freeze when a world loads.** On the first visit, the Kyty core compiles the new world's graphics pipelines while
  the game waits.
  - Quit the game from its menu: the pipelines are then kept in `Output\anykyty\_PipelineCache` and prepared before
    the next start, which shortens later freezes.
  - The rest is the game's own level loading: 1–3 s in the log.
  - Upstream issue: [simnJS/AnyPS5#33](https://github.com/simnJS/AnyPS5/issues/33).
- **World loading is disk-bound.** Entering GPU Jungle reads about 5.5 GiB in about 108,000 small reads, and AnyKyty
  runs them one at a time.
  - A first read patch (v0.1.2) cut the number of reads by four, but was withdrawn after crashes at start.
  - A safer version, with no helper threads, is ready but not yet tested in game.
- **Frame-rate drops.** The graphics core's execute stage is the limit in busy scenes
  ([simnJS/AnyPS5#168](https://github.com/simnJS/AnyPS5/issues/168)). A variable-refresh display (G-SYNC) hides most
  drops; the launcher's 30 FPS limit gives the steadiest play.
- **Physics NaN asserts** in Cooling Springs. The root cause is unknown; the `silence_asserts` patch lets the game
  continue as its own code does.
- **Xbox PC app, "We couldn't browse for those files"** (Xbox Ally): reported when adding the launcher or the game to
  the Xbox app's library. Not yet reproduced. Things to try: right-click the zip before extracting, Properties,
  **Unblock**; keep the folder outside `Downloads` and outside protected folders (for example `C:\Games\PlayroomNative`).
- Only game version `01.905.000` is supported by the patches.

## Roadmap

The goal is a complete, polished unofficial PC port, not only a technical demonstration.

1. ~~One-step install, settings launcher, release package, automatic release builds~~ (v0.1.2–v0.2.1).
2. ~~RecompLauncher listing~~ ([game page](https://recomplauncher.com/game/playroomnative)).
3. **Stability and native performance**: shorter world-load freezes, fewer stutters at 4K / 60 fps.
4. **Upscaling and frame generation**: ~~DLSS Super Resolution~~ (v0.2.5); NVIDIA Frame Generation once DLSS-G starts in AnyKyty; **AMD FSR 2 and 3 for every graphics card, coming soon** (from the same motion vectors and depth).

[AstroHybrid](https://github.com/imnotsharingmyname/pcportastrobot) (Astro Bot, built on the same AnyPS5 + Kyty
approach) shows what such a port can offer. It is used as an architectural reference only: it has no license, so none
of its code is copied here (patch `0010` uses DualSense output report values that its patches also document).

## Repository layout

| Path | Content |
|---|---|
| `install.ps1`, `install.bat` | one-step install from source: tools, dump detection, AnyKyty build, fonts, conversion, launcher, shortcut |
| `Source/launcher/` | `PlayroomNative.exe`: settings window, `--play`, `--prepare` (`PlayroomNative.cs`), conversion with the prebuilt runtime (`Prepare.cs`), C# port of `unwrap_self.py` / `prepare_eboot.py` (`SelfUnwrap.cs`) |
| `Source/package/` | `recomplauncher.json` and license texts for the release package |
| `Source/patches/` | game compatibility patches and DLSS scene-size profiles ([PATCHES.md](PATCHES.md)) |
| `Source/input/anyps5-input.PPSA01325.ini` | PC-style keyboard and mouse profile |
| `.github/workflows/release.yml` | builds the release package for every tag and attaches it to a draft release |
| `Tools/build_anykyty.ps1` | fetch (pinned) and build AnyKyty with WinLibs GCC + LLVM |
| `Tools/build_anykyty_game.ps1` | convert the dump from source (Python tools), assemble `Output\anykyty` |
| `Tools/build_launcher.ps1` | build `PlayroomNative.exe` with the C# compiler that ships with Windows |
| `Tools/package_release.ps1` | make `PlayroomNative-<version>-Windows-x64.zip` (with game-file and privacy checks) |
| `Tools/get_fonts.ps1`, `Tools/release_notes.ps1` | fonts at a pinned commit (SHA-256 checked); release notes from CHANGELOG.md |
| `Tools/check_unwrap_port.ps1` | checks that the C# conversion matches the Python tools byte for byte |
| `Tools/play_anykyty.bat`, `Tools/play_anykyty_measure.bat`, `Tools/play_anykyty_overlay.bat` | start the game from source; record stutter telemetry; show the overlay from the first frame |
| `Tools/check_dump.py`, `Tools/prepare_eboot.py` | read-only dump check; code-cave preparation for the timestep patch |
| `Tools/sample_load.ps1`, `Tools/sample_stacks.ps1`, `Tools/aggregate_stacks.py` | read-only profiling of loads and threads |
| `Tools/bench_anykyty.ps1`, `Tools/bench_report.py` | benchmark without a controller |
| `Tools/find_asserts.py`, `Tools/disasm.py` | analysis of the game's code |
| `astro.paths.json` | defaults for the source scripts; your dump location goes in `astro.paths.local.json` (git-ignored) |

## Credits and licenses

- [AnyKyty](https://github.com/simnJS/AnyPS5/tree/AnyKyty) by simnJS and contributors — GPL-2.0.
- [AnyPS5](https://github.com/boykopovar/AnyPS5) by boykopovar and contributors — GPL-2.0-only. Relinker and system libraries.
- [KytyPS5](https://github.com/KytyPS5/KytyPS5) / Kyty by InoriRus and contributors — graphics core.
- Timestep patch data: ported from [Kestrel](https://github.com/Yugendren/Kestrel) by yugendren (GPL-2.0).
- DLSS Super Resolution, the native-resolution HUD and the Frame Generation groundwork: [miomjon](https://github.com/miomjon/PlayroomNative-DLSS) (GPL-2.0, patches `0005`–`0007`).
- NVIDIA DLSS (`nvngx_dlss.dll`) and Streamline are NVIDIA's; they are not in this repository or its packages.
- [Noto Sans](https://github.com/notofonts/notofonts.github.io) — SIL Open Font License 1.1 (in the release package).
- [Packwright](https://github.com/itsmemac/Packwright) — GPL-3.0, can be used to extract your own package (not distributed).

Details: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). This project: GPL-2.0-only (see [LICENSE](LICENSE)).
