# Building and running

> **Just want to play?** Use the release package instead: download `PlayroomNative-<version>-Windows-x64.zip` from
> the [latest release](https://github.com/KakaoXI/PlayroomNative/releases/latest), unzip it, start
> `PlayroomNative.exe`, choose your dump, press Convert, then Play. Nothing has to be built or installed.
> This page is for building everything from source and for maintainers.

Tested on Windows 11 x64 (i7-13700K, RTX 5080). All paths are relative to the repository folder.

Two ways to convert a dump exist and give the same `AstroPlayroom.exe` byte for byte:

| | From source (this page) | Release package |
|---|---|---|
| Runtime | AnyKyty built on your PC (`Tools/build_anykyty.ps1`) | AnyKyty prebuilt by GitHub Actions, in `runtime\` |
| Conversion | Python tools (`Tools/build_anykyty_game.ps1`) | `PlayroomNative.exe --prepare` (C# port, no Python) |
| Needs | Git, Python, CMake, Ninja, about 15 GB | nothing beyond Windows and a Vulkan 1.3 GPU |

## Requirements

- Windows 10/11 x64 and a Vulkan-capable GPU driver.
- [Git for Windows](https://git-scm.com/download/win), Python 3.11 or newer, and `python -m pip install cmake ninja`.
  `curl.exe` and `tar.exe` ship with Windows.
- Toolchain (downloaded by `-DownloadToolchain` into `Tools\toolchains`, SHA-256 verified):
  [WinLibs](https://github.com/brechtsanders/winlibs_mingw/releases/tag/15.2.0posix-14.0.0-ucrt-r7) GCC 15.2.0 UCRT r7 and
  [LLVM 21.1.8](https://github.com/llvm/llvm-project/releases/tag/llvmorg-21.1.8), the versions AnyKyty's CI uses.
  The tested build used LLVM 23.1.6 (`clang+llvm-23.1.6-x86_64-pc-windows-msvc`) placed in `Tools\toolchains\llvm\`;
  any one LLVM folder there is used.
- Disk: about 2 GB for the AnyKyty source, 3–5 GB for its build, 4–5 GB for LLVM, under 1 GB for the converted
  game (the game data stays in your dump folder and is linked, not copied).
- Your own decrypted dump of Astro's Playroom `PPSA01325` version `01.905.000`: a folder with `eboot.bin`,
  `sce_module\`, `sce_sys\` and the game data. A package you own can be extracted with
  [Packwright](https://github.com/itsmemac/Packwright) (built from source).

## One-step install

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1     # or double-click install.bat
```

`install.ps1` runs steps 1–4 below for you:

1. checks Git and Python 3.11+ and, only if one is missing, offers to install it with winget (it asks first); installs
   CMake and Ninja with pip only if they are missing. Tools you already have are used as they are;
2. finds your dump: `-DumpDir <folder>`, or `dumpDir` from `astro.paths.local.json`, or a search for folders named
   `*PPSA01325*` two levels deep on your drives, or it asks. The folder must have `eboot.bin` and `sce_sys\param.json`
   with title ID `PPSA01325`; the choice is saved in `astro.paths.local.json`;
3. builds AnyKyty (`Toolsuild_anykyty.ps1 -Setup -DownloadToolchain`; toolchains already in `Tools	oolchains` are
   not downloaded again);
4. downloads the Noto Sans fonts from [notofonts](https://github.com/notofonts/notofonts.github.io) at a pinned commit,
   checking each file's SHA-256;
5. backs up `Outputnykyty\_sd_mem` to `Outputackups\` if it exists, converts the game and creates a desktop
   shortcut (`-NoShortcut` to skip it).

Options: `-Yes` answers every question with yes, `-Jobs <n>` sets the build parallelism. Re-running it is safe.

## 1. Point the scripts at your dump

Create `astro.paths.local.json` (git-ignored) next to `astro.paths.json`:

```json
{ "dumpDir": "D:/Games/PPSA01325" }
```

## 2. Build AnyKyty

```powershell
powershell -File Tools\build_anykyty.ps1 -Setup -DownloadToolchain
```

- `-Setup` clones AnyKyty (<https://github.com/simnJS/AnyPS5>, branch `AnyKyty`) at the pinned commit
  `2b1505e40844cffa9227dfed2f42317069fa1ee6` into `References\simnJS_AnyKyty`, with its submodules.
- The script also downloads the FFmpeg static libraries AnyKyty's build expects
  (`ffmpeg-mingw-x64.zip` from [KytyPS5/ext-ffmpeg-core](https://github.com/KytyPS5/ext-ffmpeg-core/releases/tag/9ac4cfd195f1),
  built by that repository's GitHub Actions) and checks its SHA-256 before use.
- Later builds: `powershell -File Tools\build_anykyty.ps1`. Log: `Logs\anykyty_build.log`.

## 3. Convert the game

```powershell
powershell -File Tools\build_anykyty_game.ps1
```

This unwraps `eboot.bin` and the bundled modules into `Build\elf-input` (AnyKyty's `tools\unwrap_self.py` refuses
encrypted input), prepares the code cave for the timestep patch, relinks with `--windows --registry --to-intel
--patches Source\patches\PPSA01325.toml`, and assembles `Output\anykyty`:

```
Output\anykyty\
  AstroPlayroom.exe
  libs\            AnyKyty system libraries (*.prx) and the toolchain runtime DLLs
  app0\            eboot.bin, sce_sys\, sce_module\*.guest.prx; data folders are junctions to your dump
  anyps5-fonts\    system-font substitutes (see below)
```

Each game patch is checked against the original bytes; a mismatch (another game version) stops the conversion.

## 4. Fonts

The game opens the console's system font sets and stops at boot without them. Put the Noto Sans substitutes
(SIL Open Font License, from [notofonts](https://github.com/notofonts/latin-greek-cyrillic/releases)) in
`Output\anykyty\anyps5-fonts\`: `NotoSans-Light.ttf`, `NotoSans-Regular.ttf`, `NotoSans-Medium.ttf`,
`NotoSans-Bold.ttf` and their `…Italic.ttf` variants. If a `Tools\fonts\` folder (git-ignored) exists, the conversion
script copies it there.

## 5. Play

```powershell
Tools\play_anykyty.bat
```

- Do not press buttons before the opening cinematic starts (the haptics data is still loading).
- Quit the game normally: the graphics pipelines compiled during play are saved in `Output\anykyty\_PipelineCache`
  and prepared before the next start, which shortens the freezes when worlds load.
- Saves: `Output\anykyty\_sd_mem\`. Back this folder up before rebuilding or deleting `Output`.
- Options (environment variables, see AnyKyty's [user guide](https://github.com/simnJS/AnyPS5/blob/AnyKyty/docs/user/ANYKYTY.md#settings)):
  `ANYPS5_VBLANK_HZ=30` for a steady 30 fps, `ANYPS5_LANGUAGE` for the console language, F10 for the overlay.

## Launcher: PlayroomNative.exe

`PlayroomNative.exe` (built by `install.ps1`, or by `Toolsuild_launcher.ps1` with the C# compiler that ships with
Windows) is a small settings window: dump folder and Convert / Update, resolution, window mode, frame-rate limit,
VSync, upscaling (FSR 1, CMAA2, sharpening), HDR, mouse speed, touchpad swipe, vibration, game language, performance
overlay, shader-compiling mode, GPU choice and frame-time recording, plus Play, Saves and Logs. The settings are kept
in `PlayroomNative.settings.json` beside it, a flat JSON file you can also edit by hand; each one becomes an
AnyKyty environment variable (see AnyKyty's [settings](https://github.com/simnJS/AnyPS5/blob/AnyKyty/docs/user/ANYKYTY.md#settings)),
and values it does not recognise are ignored rather than passed on.

| Command | Effect |
|---|---|
| `PlayroomNative.exe` | the settings window |
| `PlayroomNative.exe --play` | starts the game with the saved settings, waits for it and returns its exit code |
| `PlayroomNative.exe --prepare --game <dump folder>` | converts the dump without a window (`install.ps1 -Yes`), printing `progress <0..1> <step>` lines |
| `PlayroomNative.exe --print-env` | prints the environment `--play` would give the game |

## Keyboard and mouse

`Source/input/anyps5-input.PPSA01325.ini` is copied beside the executable and gives PC-style controls
(format: AnyKyty [input mapping](https://github.com/simnJS/AnyPS5/blob/AnyKyty/docs/user/INPUT_MAPPING.md)).
Press the **middle mouse button** (or F7) once after the game starts to capture the mouse as the camera; press it
again to free the cursor. F1 reloads the profile while the game runs. Mouse speed: `MouseSensitivity` in the profile
(4 by default; higher is faster). The launchers set `ANYPS5_MOUSE_TOUCHPAD=1`, so with the cursor free a left-button
drag touches and swipes the touchpad (title screen, rolling ball).

| Action | Keys |
|---|---|
| Move | W A S D |
| Camera | mouse (after middle button / F7), numpad 8 4 2 6 |
| Cross (jump) | Space, Enter |
| Square (punch) | left mouse button, J |
| Circle | Left Shift, C |
| Triangle | F, I |
| R2 / L2 | right mouse button / R |
| R1 / L1 | E / Q |
| Options | Escape |
| Touchpad | Tab (right half), Backspace (left half) |
| Fullscreen / overlay | F11 / F10 |
| Touchpad swipe | free the cursor (middle button / F7), then hold the left mouse button and drag |

## Measuring stutter

```powershell
Tools\play_anykyty_measure.bat
```

writes `Logs\measure_<date>_<time>\` with `run.log`, AnyKyty's flip telemetry (`videoout.jsonl`) and a
`KYTY_SESSION_LOG`. The `[kyty-frames]` lines in `run.log` summarise long frames; see AnyKyty's
[stutter guide](https://github.com/simnJS/AnyPS5/blob/AnyKyty/docs/user/ANYKYTY.md) for `tools\kyty_pipeline_stalls.py`.

## Updating AnyKyty

Change `$AnyKytyCommit` in `Tools\build_anykyty.ps1`, fetch that commit in `References\simnJS_AnyKyty`
(`git fetch --depth 1 origin <commit>; git checkout FETCH_HEAD; git submodule update --init --recursive --depth 1`),
then rebuild (step 2) and convert again (step 3). The dump and the saves are not affected.

## Release packages (maintainers)

Every tag `v*` pushed to GitHub runs [`.github/workflows/release.yml`](.github/workflows/release.yml) on a
`windows-latest` runner: it builds AnyKyty at the pinned commit (`Tools/build_anykyty.ps1 -Setup -DownloadToolchain`),
makes `PlayroomNative-<tag>-Windows-x64.zip` (`Tools/package_release.ps1`) and attaches it to the tag's release. A new
release is created as a **draft** with notes from this tag's CHANGELOG section (`Tools/release_notes.ps1`): download
the zip from the draft, test it, then publish the release. RecompLauncher offers published, non-pre-release releases.

`Tools/package_release.ps1` refuses to make a package that contains game files, or folder names of the machine that
builds it (`Tools/build_anykyty.ps1` compiles with `-ffile-prefix-map`, so the binaries name source files relative to
the repository). To make a package locally: `powershell -File Tools/package_release.ps1 -Version v0.0.0-test`.
`Tools/check_unwrap_port.ps1` checks that the launcher's C# conversion matches the Python tools byte for byte.
