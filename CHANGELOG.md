# Changelog

## 2026-11-28 — AnyKyty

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
