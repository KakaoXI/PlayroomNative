# PlayroomNative — Astro's Playroom (PPSA01325) on Windows with AnyKyty

Build scripts, game patches and notes to run **Astro's Playroom** (PS5, 2020, title ID `PPSA01325`, version
`01.905.000`) on Windows from your **own decrypted dump**, using [AnyKyty](https://github.com/simnJS/AnyPS5/tree/AnyKyty).

> **No game files are in this repository**: no executable, assets, shaders, keys, saves or firmware.
> You need your own legally obtained dump of the game. Not affiliated with Sony Interactive Entertainment or Team ASOBI.

## What this is (and is not)

AnyKyty takes the game's original x86-64 code (`eboot.bin` and its bundled modules) and **relinks** it into a native
Windows executable, `AstroPlayroom.exe`. The game code runs directly on the CPU (no CPU emulation), but it still
depends on a **compatibility runtime**: AnyKyty's reimplementations of the PS5 system libraries (kernel, libc, pad,
audio, save data, …) and the Kyty graphics core, which translates the PS5 GPU command stream to Vulkan.
So this is **not** a full static recompilation or a source port of the game.

This repository adds, on top of a pinned AnyKyty checkout:

- `Source/patches/PPSA01325.toml`: game patches applied while relinking (real-time timestep, physics assert
  handling), see [PATCHES.md](PATCHES.md);
- `Tools/`: scripts that build AnyKyty on Windows, convert the dump and start the game, plus small analysis tools.

## Base: AnyKyty

| | |
|---|---|
| Repository | <https://github.com/simnJS/AnyPS5> |
| Branch | `AnyKyty` |
| Commit used | [`2b1505e40844cffa9227dfed2f42317069fa1ee6`](https://github.com/simnJS/AnyPS5/commit/2b1505e40844cffa9227dfed2f42317069fa1ee6) (2026-11-29; earlier releases used `978fc506c8`, 2026-11-28) |
| License | GPL-2.0 |
| What it combines | the [AnyPS5](https://github.com/boykopovar/AnyPS5) relinker and system libraries, and the Kyty graphics core ([KytyPS5](https://github.com/KytyPS5/KytyPS5)) in pipelined threads |

The AnyKyty source is used unmodified (`Tools/build_anykyty.ps1` can apply project patches from
`Source/anykyty-patches/`; there are none at present). All project-specific changes are game patches applied to the
game executable during conversion.

## Status (preliminary, 2026-11-28)

Observed by one tester on Windows 11, i7-13700K, RTX 5080, DualSense, 2560×1440 at 144 Hz. These are first
results from a few sessions, **not a verification of the whole game** and not a benchmark.

| Area | Result |
|---|---|
| Boot, menus, saves | work |
| CPU Plaza | playable, about **45–60 fps**, some stutter |
| GPU Jungle | **60 fps** in several sections, with some drops and microstutter |
| Cooling Springs | completed (with an earlier runtime; the save carried over) |
| DualSense | haptic feedback works; adaptive triggers not yet verified |
| Graphics / audio | no black flashes or audio distortion observed |
| World loading | a freeze of a few seconds when a world loads; on the second entry into GPU Jungle about 2 s |

See [Known issues](#known-issues) below and [CHANGELOG.md](CHANGELOG.md).

## Quick start

**Easiest: the release package.** Download `PlayroomNative-<version>-Windows-x64.zip` from the
[latest release](https://github.com/KakaoXI/PlayroomNative/releases/latest) and unzip it. It contains no game files;
nothing else needs to be installed. Start `PlayroomNative.exe`, choose the folder of your dump, then press **Convert**
(under a minute: the dump is only read and its data folders are linked, not copied), then **Play**.

**From source**:

Double-click **`install.bat`** (or run `powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1`). It checks
Git and Python (offering to install them with winget), finds your dump, builds AnyKyty, downloads the font
substitutes, converts the game, builds the settings launcher `PlayroomNative.exe` and creates a desktop shortcut to it. Every download is checked against a pinned SHA-256
digest or commit. A first install takes 10–30 minutes and about 15 GB of disk space. Details: [BUILD.md](BUILD.md).

The same steps by hand:

```powershell
python -m pip install cmake ninja
powershell -File Tools\build_anykyty.ps1 -Setup -DownloadToolchain   # first time: AnyKyty source + toolchain
powershell -File Tools\build_anykyty_game.ps1                       # convert your dump -> Output\anykyty\AstroPlayroom.exe
Tools\play_anykyty.bat                                              # start the game (log: Logs\anykyty_run.log)
```

## Known issues

- **Freeze when a world loads.** On the first visit the Kyty core compiles the new world's graphics pipelines while
  the game waits; they are kept in `Output\anykyty\_PipelineCache` when the game is quit normally and prepared
  before the next start, which shortens later freezes. The rest is the game's own level loading (2–3 s for some
  levels in the log, e.g. `jetpack_mini_12_main`). Upstream: [simnJS/AnyPS5#33](https://github.com/simnJS/AnyPS5/issues/33).
- **World loading is disk-bound.** Profile of entering GPU Jungle (2026-11-29, `Tools/sample_load.ps1`): the game
  reads about 5.5 GiB in ~9 s through about 108,000 reads of ~53 KiB each, ~650 MB/s, while the CPU is mostly
  idle. An NVMe drive reaches several GB/s only with large or parallel reads. AnyKyty's Windows `pread`
  executes the game's batch reads (PS5 APR API) one at a time. A first patch (v0.1.2) cut the reads from 108,288 to
  24,235 but was withdrawn after crashes at start; a safer approach is being investigated.
- **Frame-rate drops.** The graphics core's execute stage is the limit in busy scenes (CPU Plaza drops to 45–50 fps).
  Upstream plan: [simnJS/AnyPS5#168](https://github.com/simnJS/AnyPS5/issues/168). A variable-refresh display (G-SYNC)
  hides most of these drops; `ANYPS5_VBLANK_HZ=30` locks the game to 30 fps if you prefer a steady rate.
- **Physics NaN asserts.** Some physics bodies in Cooling Springs report NaN positions every frame. The root cause
  is unknown; the `silence_asserts` patch lets the game continue as its own code does.
- Only game version `01.905.000` is supported by the patches.

## Roadmap

The goal is a complete, polished unofficial PC port, not only a technical demonstration. In order:

1. **Stability and native performance**: no crashes, shorter world-load freezes, fewer stutters at 4K / 60 fps.
2. **Graphical launcher**: resolution, frame rate, display mode, controller and keyboard settings.
3. **Upscaling and frame generation**: AMD FSR (MIT license) first, then NVIDIA DLSS and Reflex where their licenses
   allow it alongside GPL-2.0 code.

[AstroHybrid](https://github.com/imnotsharingmyname/pcportastrobot) (Astro Bot, built on the same AnyPS5 + Kyty
approach) shows what such a port can offer and is used as an architectural reference only: it has no license, so
none of its code is copied here.

## Repository layout

| Path | Content |
|---|---|
| `install.ps1`, `install.bat` | one-step install: tools, dump detection, AnyKyty build, fonts, conversion, launcher, shortcut |
| `Source/launcher/SelfUnwrap.cs`, `Source/launcher/Prepare.cs` | conversion without Python (C# port of AnyKyty's `unwrap_self.py` and of `prepare_eboot.py`); `Tools/check_unwrap_port.ps1` compares it byte for byte with the originals |
| `Source/package/`, `Tools/package_release.ps1` | `recomplauncher.json` and the Windows release package (prebuilt runtime, no game files) |
| `Source/launcher/PlayroomNative.cs`, `Tools/build_launcher.ps1` | `PlayroomNative.exe`: settings window, Play, conversion; `--play` / `--prepare` for scripts and launchers |
| `Tools/build_anykyty.ps1` | fetch (pinned) and build AnyKyty with WinLibs GCC + LLVM |
| `Tools/build_anykyty_game.ps1` | unwrap and prepare the dump's executables, relink with the game patches, assemble `Output\anykyty` |
| `Tools/play_anykyty.bat`, `Tools/play_anykyty_measure.bat` | start the game; the second one also records AnyKyty's stutter telemetry |
| `Tools/check_dump.py` | read-only check of a dump folder |
| `Tools/prepare_eboot.py` | makes the text-segment tail file-backed for the timestep code cave |
| `Tools/find_asserts.py`, `Tools/disasm.py` | find the game's assert sites; Capstone disassembly of address ranges |
| `Tools/sample_load.ps1` | read-only profile of a busy period (per-thread CPU, disk reads, stacks of the busiest threads) |
| `Tools/sample_stacks.ps1`, `Tools/aggregate_stacks.py` | read-only call-stack sampler for a thread of the running game, and its report |
| `Source/patches/PPSA01325.toml` | game patches |
| `Source/input/anyps5-input.PPSA01325.ini` | PC-style keyboard and mouse profile (see BUILD.md) |
| `Tools/bench_anykyty.ps1`, `Tools/bench_report.py` | benchmark without a controller (scripted pad, camera panning, flip telemetry) |
| `astro.paths.json` | default settings; put your dump location in `astro.paths.local.json` (git-ignored) |

## Credits and licenses

- [AnyKyty](https://github.com/simnJS/AnyPS5/tree/AnyKyty) by simnJS and contributors — GPL-2.0.
- [AnyPS5](https://github.com/boykopovar/AnyPS5) by boykopovar and contributors — GPL-2.0-only. Relinker and system libraries.
- [KytyPS5](https://github.com/KytyPS5/KytyPS5) / Kyty by InoriRus and contributors — graphics core.
- Timestep patch data: ported from [Kestrel](https://github.com/Yugendren/Kestrel) by yugendren (GPL-2.0).
- [Packwright](https://github.com/itsmemac/Packwright) — GPL-3.0, can be used to extract your own package (not distributed).
- Noto Sans — SIL Open Font License (not included).

Details: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). This project: GPL-2.0-only (see [LICENSE](LICENSE)).
