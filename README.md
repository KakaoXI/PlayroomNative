# PlayroomNative — native Windows port of Astro's Playroom (PPSA01325)

Experimental project to run **Astro's Playroom** (PS5, 2020, title ID `PPSA01325`, version `01.905.000`) as a
standalone Windows application (`AstroPlayroom.exe`) built from the user's **own decrypted dump**.

> **No game files are in this repository** — no executable, assets, shaders, keys, saves or firmware.
> You need your own legally obtained dump of the game. Everything here is tooling, patches, build scripts and notes.
> Not affiliated with Sony Interactive Entertainment or Team ASOBI.

## Status (2026-11-28)

| Milestone | Status | Evidence |
|---|---|---|
| M0 package identified | done | PS5 debug fPKG (`\x7FFIH`, byte 0x05 = 0x00), SHA-256 in PROGRESS.md |
| M1 files extracted | done | Packwright (built from source) → 34,384 files, 27.6 GiB |
| M2–M3 runtime selected and built | done | AnyPS5 relinker + HLE libraries, WinLibs GCC 15.2 |
| M4–M7 exe loads, boots, first graphics | done | relinked `AstroPlayroom.exe`, opening cinematic rendered via Vulkan |
| M8–M10 title, menus, CPU Plaza playable | done | DualSense (gyro, touchpad, LED, speaker, haptics) detected; Astro playable in CPU Plaza |
| M11 first level (Cooling Springs) | **done (Kestrel)** | completed end to end on 2026-11-28 with the int 0x41 skip + `astro_silence_asserts`; saved progress |
| Performance | **playable (AnyKyty)** | AnyKyty: CPU Plaza ~60 fps with drops to 45–50, GPU Jungle 60 in parts with microstutter; DualSense haptics work; no flicker or audio crackle (user run 2026-11-28). Earlier: AnyPS5 9.6 fps, Kestrel 30–50 fps |

## Current runtime: AnyKyty (2026-11-28)

[AnyKyty](https://github.com/simnJS/AnyPS5) (branch `AnyKyty`, GPL-2.0) is the AnyPS5 relinker and system libraries
with the Kyty graphics core, split into pipelined threads (command processor, resolve, execute, record). It is the
hybrid this project planned to build. Pinned at `978fc506c8`; builds on Windows with WinLibs GCC 15.2.0 r7 and LLVM 23.

```
powershell -File Toolsuild_anykyty.ps1          # AnyKyty relinker, libraries, Kyty GPU core
powershell -File Toolsuild_anykyty_game.ps1     # Outputnykyty\AstroPlayroom.exe with Source\patches\PPSA01325.toml
Tools\play_anykyty.bat                            # start (log: Logsnykyty_run.log)
```
`Toolsuild_anykyty_game.ps1` reuses the unwrapped/prepared ELF made once by `Toolsuild.ps1`.
Kestrel was removed locally after AnyKyty was measured better; its scripts and patches stay in the repository for reference.

## Architecture (history)

Two runtimes were built and measured on the same machine (i7-13700K, RTX 5080, 32 GB, Windows 11):

1. **AnyPS5 path (current `AstroPlayroom.exe`)** — [AnyPS5](https://github.com/boykopovar/AnyPS5) relinks the game's
   original x86-64 code (`eboot.bin` + bundled modules) into a native Windows PE and runs it against reimplemented PS5
   system libraries (kernel, libc, pad, audio, save data, AGC graphics → Vulkan). No emulation of the CPU.
   - Works: boot, menus, CPU Plaza, DualSense features, saves, audio.
   - Problem: the AGC → Vulkan translator is CPU-bound for this title (~9,000 draws/frame at ~21 µs each, plus
     cross-queue label waits serialized through the CPU): **~9.6 fps** in CPU Plaza.
2. **Kestrel (evaluation)** — [Kestrel](https://github.com/Yugendren/Kestrel), a fork of KytyPS5 with Astro's Playroom
   fixes. Same scene: **39–47 fps** with 24–30 % of frames above 20 ms (first-visit stalls of 2–14 s for
   pipeline/shader preparation and HDD loads). Kestrel's audio crackles and adaptive triggers do not work.

**Planned direction — hybrid:** keep AnyPS5 for the CPU side (relinked native code, pad/haptics/adaptive triggers,
audio, saves) and replace only the graphics translation with the Kyty/Kestrel GPU stack — the same architecture
AstroHybrid uses for Astro Bot (same studio, same engine). Implemented from GPL sources only.

## Known crashes and analysis

| Crash | Cause | Status |
|---|---|---|
| Boot: `FATAL ... 'OdxAsyncLoader'` (null read in guest libc) | missing PS5 system fonts; also pressing buttons before the opening while haptics data still loads from a slow HDD | fixed with Noto substitute fonts; don't press buttons before the opening |
| GPU queue stall `WAIT_REG_MEM_64 ... still waiting` | AnyPS5 host-import budget (12 GB) too small, ~11 GB of guest memory refused | fixed: `APS5_HOST_IMPORT_MIB=15000` |
| `abort()` entering Cooling Springs: `stencil replacement 0x01 against test value 0x30 (masks 0xf0/0xf0) is unsupported` | AnyPS5 AGC driver gap | fixed: `Source/anyps5-patches/0001` (replace with a value whose masked bits are zero = `VK_STENCIL_OP_ZERO`); AnyPS5 graphics tests pass |
| Slow motion below 60 fps | game advances a fixed 1/60 s per frame | real-time timestep patch (ported from Kestrel, max dt clamped to 1/30 s) |
| **`Assertion failed: !pos.IsNan()` (PhysicsRigidBody.cpp:95)** — Cooling Springs entry (Kestrel) / slide (AnyPS5) | Same game code in both runtimes: entity position getter (vcall `[rax+0x70]` in `0x10d9c50`) returns NaN; guard `0x1909770` reports the assert and executes `int 0x41` (debugger break), which both runtimes treat as fatal. The game's own code continues after the break. **Not** caused by the timestep patch (reproduced with it disabled). | **worked around** (Kestrel: runtime int 0x41 skip + silenced assert reporter; level completed). Root cause of the NaN still unknown. History: patch `nan_assert_continue` (`0x19097f0`: `cd 41` → `66 90`) prepared for both runtimes; first Kestrel test was invalid (patch not loaded), retest pending. Root cause of the NaN unknown. |

## Repository layout

| Path | Content |
|---|---|
| `Tools/build.ps1` | builds AnyPS5 (pinned), unwraps fSELF, prepares the ELF, applies game patches, relinks to `Output\AstroPlayroom.exe`, assembles `app0` (junctions to the dump) |
| `Tools/build_anykyty.ps1`, `Tools/build_anykyty_game.ps1`, `Tools/play_anykyty.bat` | build AnyKyty, convert the game with it, start it |
| `Tools/build_kestrel.ps1` | builds Kestrel with LLVM clang-cl + MSVC, installs the project's Kestrel patches |
| `Tools/run.ps1`, `Tools/bench.ps1`, `Tools/bench_kestrel.ps1` | test launches, automated benchmark (scripted pad input to reach CPU Plaza, FPS sampling, optional AnyPS5 trace) |
| `Tools/check_dump.py`, `Tools/pkgscan.py`, `Tools/cnt_meta.py` | read-only dump validator, PKG scanner, plaintext CNT metadata exporter |
| `Tools/prepare_eboot.py` | makes the text-segment zero tail file-backed (code cave for the timestep patch) |
| `Tools/disasm.py` | Capstone disassembly of eboot VA ranges |
| `Tools/find_asserts.py` | lists every assert site (`call reporter; test; je; int 0x41`) with source file/line |
| `Tools/WindowShot.ps1` | captures only the game window (PrintWindow) |
| `Source/patches/PPSA01325.toml` | AnyPS5 relinker game patches (timestep, NaN-assert continue) |
| `Source/anyps5-patches/` | patches to AnyPS5 source |
| `Source/kestrel/` | Kestrel local config and project patch |
| `Source/kestrel-patches/` | patches to Kestrel source (int 0x41 skip) |
| `PATCHES.md` | list of preliminary game/runtime patches with test status |
| `MULTICORE_PLAN.md` | measured Kestrel bottleneck and the multi-core plan |
| `PROGRESS.md`, `KNOWN_ISSUES.md`, `ROADMAP.md`, `DEPENDENCIES.md`, `STORAGE.md` | detailed progress log, measurements and decisions |

## Building (summary)

Requirements: Windows 11 x64, Git, Python 3.11, CMake + Ninja (pip), WinLibs GCC 15.2.0 UCRT (AnyPS5),
Visual Studio 2022 "Desktop development with C++" + LLVM 23 clang-cl and glslang 16.6.0 (Kestrel).

1. Extract your own fPKG/dump to a folder (e.g. with [Packwright](https://github.com/itsmemac/Packwright)) and set
   `dumpDir` in `astro.paths.local.json`.
2. `powershell -File Tools\build.ps1 -DownloadToolchain` (first time), then `Tools\build.ps1 -SkipBuild` to relink.
3. Put the Noto substitute fonts (see AnyPS5 USAGE) in `Output\anyps5-fonts\`.
4. `powershell -File Tools\run.ps1 -Name test -KeepRunning`

All downloaded toolchains/binaries were checked against the SHA-256 digests published on GitHub (see PROGRESS.md).

## Credits and licenses

- [AnyPS5](https://github.com/boykopovar/AnyPS5) — GPL-2.0-only. Relinker, HLE libraries, AGC driver.
- [Kestrel](https://github.com/Yugendren/Kestrel) (fork of [KytyPS5](https://github.com/KytyPS5/KytyPS5), based on Kyty, MIT) — GPL-2.0. Timestep patch idea and data for 01.905.000.
- [Packwright](https://github.com/itsmemac/Packwright) — GPL-3.0, used as an external extraction tool (not distributed).
- AstroHybrid (Astro Bot port) has no license: consulted for ideas only, no code copied.
- Noto fonts — SIL Open Font License (not included).

This project: GPL-2.0-only (see `LICENSE`).
