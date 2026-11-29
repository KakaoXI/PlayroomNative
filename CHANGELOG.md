# Changelog

## v0.1.3-preview — 2026-11-29

- **One-step installer**: `install.ps1` (or double-click `install.bat`) checks Git, Python, CMake and Ninja (offers to
  install only what is missing), finds and checks your dump, builds AnyKyty, downloads the Noto Sans font substitutes
  (pinned commit, SHA-256 checked), backs up the saves, converts the game and creates a desktop shortcut.
- `Tools/build_anykyty.ps1 -DownloadToolchain` no longer downloads a toolchain that is already extracted.
- README: roadmap (stability and native performance first, then a graphical launcher, then FSR / frame generation and
  DLSS / Reflex as licenses allow); stale mentions of the withdrawn read patch removed.
- AnyKyty is still unmodified; game patches unchanged.

## 2026-11-29 — v0.1.2 withdrawn

- The AnyKyty read patch of v0.1.2 was withdrawn after crashes at start (heap corruption). The project is back
  to the v0.1.1 state: AnyKyty unmodified. `v0.1.1-preview` is the recommended release.

## v0.1.2-preview — 2026-11-29

- **Faster world loading (first step)**: AnyKyty patch `Source/anykyty-patches/0001-apr-reuse-host-handles-positional-reads.patch`
  (Windows only). The game loads worlds through the PS5 APR batch-read API; AnyKyty opened and closed the file for
  every read command and read it in 64 KiB pieces. The patch keeps one host handle per file and reads at an explicit
  offset in pieces of up to 1 MiB. `Tools/build_anykyty.ps1` applies project patches to the pinned AnyKyty checkout.
- Measured entering GPU Jungle (same machine, `Tools/sample_load.ps1`): reads 108,288 → 24,235 for the same 5.5 GiB,
  busy disk time 10 s → 8 s, peak 784 → 878 MB/s. Tester: the freeze is a little lighter but still there.
  Reads still run one at a time; parallel reads are the next step.
- Analysis tools: `Tools/sample_load.ps1`, `Tools/play_anykyty_overlay.bat` (performance overlay for videos).

## v0.1.1-preview — 2026-11-29

- **PC-style keyboard and mouse controls**: `Source/input/anyps5-input.PPSA01325.ini` is copied beside the
  executable (WASD to move, mouse camera after pressing the middle mouse button or F7, Space to jump, left mouse
  to punch; table in BUILD.md). Checked that the game starts with the profile; the in-game button meanings still
  need a tester's confirmation.
- **Benchmark without a controller**: `Tools/bench_anykyty.ps1` boots the game with a scripted pad, picks CONTINUE,
  pans the camera in CPU Plaza and reports fps, slow chunks, long frames and every world load time
  (`Tools/bench_report.py`). Baseline measurements are still to be made.
- Tester report (keyboard and mouse): mostly 55–60 fps with occasional microstutter.

## v0.1.0-preview — 2026-11-28 — AnyKyty

- **Runtime is now [AnyKyty](https://github.com/simnJS/AnyPS5/tree/AnyKyty)** (commit `978fc506c8`): the AnyPS5
  relinker and system libraries with the Kyty graphics core in pipelined threads. Built on Windows with
  WinLibs GCC 15.2.0 r7 and LLVM 23.1.6 (`Tools/build_anykyty.ps1`).
- New `Tools/build_anykyty_game.ps1`: unwraps and prepares the dump's executables, relinks with the game patches and
  assembles `Output\anykyty`. New launchers `Tools/play_anykyty.bat` and `Tools/play_anykyty_measure.bat`.
- New game patch `silence_asserts` (assert reporter returns 0), replacing per-site workarounds for the physics
  NaN asserts.
- Preliminary results: CPU Plaza about 45–60 fps, GPU Jungle 60 fps in several sections with some drops,
  DualSense haptics working, no black flashes or audio distortion observed; freezes of a few seconds when worlds load.
- Removed the earlier runtimes and their scripts, configuration and source patches (AnyPS5's own Vulkan driver path and
  the Kestrel emulator), and the development logs that described them.

## 2026-11-28 — earlier work (summary)

- Dump extracted from the owner's debug package with Packwright (built from source).
- First runtime: AnyPS5 relinker with its own AGC → Vulkan driver. The game booted and was playable in CPU Plaza
  but ran at about 10 fps (CPU-bound graphics translation).
- Game patches written: real-time timestep (ported from Kestrel's patch data), physics assert continue.
- Evaluation runtime: the Kestrel emulator (KytyPS5 fork) reached 30–50 fps; Cooling Springs was completed there,
  but its single graphics thread, missing DualSense features and black flashes led to the move to AnyKyty.
