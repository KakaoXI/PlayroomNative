# KNOWN ISSUES
- Upstream (Kestrel): crash when entering the SSD Speedway portal; Cooling Springs crash fixed on Kestrel main.
- Upstream (Kestrel): game steps simulation by fixed 1/60 s per frame (SetFrameRate @0x1b4b8c0 in 01.905.000) -> needs patch for correct speed at other frame rates.
- AnyPS5 build on Windows: Smart App Control and some AV heuristics can block/quarantine relinked test executables (see AnyPS5 docs/dev/BUILD.md).
- RESOLVED 2026-11-28: OdxAsyncLoader crash (null read in guest libc.prx+0x13a6e) caused by missing system fonts -> Noto substitutes in Output\anyps5-fonts.
- RESOLVED 2026-11-28: GPU stall `WAIT_REG_MEM_64 ... still waiting` after ~80 s: host import budget (12158 MiB) refused ~11 GB -> run with APS5_HOST_IMPORT_MIB=15000.
- OPEN: black window after the `opening` level loads (~60 s with warm shader cache). No crash/stall in log.
- OPEN: CJK and Mono font sets still missing (file=(none)).
- FIXED 2026-11-28 (local AnyPS5 patch 0001): abort entering Cooling Springs (`spring_mini_05`): "stencil replacement 0x01 against test value 0x30 (masks 0xf0/0xf0) is unsupported". Replace by a value whose masked bits are zero is now VK_STENCIL_OP_ZERO. AnyPS5 agc_driver_graphics_tests pass.
- WORKS 2026-11-28: real-time timestep patch (no slow motion below 60 fps), verified by user in CPU Plaza.
- OPEN: ~10-18 fps in CPU Plaza; game renders 3840x2160; ANYPS5_VIDEO_OUT_MAX_WIDTH/HEIGHT=1920/1080 did not change the guest resolution.
- OPEN 2026-11-28: intermittent boot crash `FATAL ... 'OdxAsyncLoader'` (null read, guest libc.prx+0x13a6e). Seen with fonts missing (run1) AND with fonts present when Cross was pressed every 4 s during boot (b0_cur). Haptics data load (data/prein/haptics) takes 5-21 s from the USB HDD. Workaround: don't press buttons until the opening has loaded; bench.ps1 waits for `LoadLevelResources: opening`.
- BLOCKED 2026-11-28: Kestrel build needs the MSVC x64 toolset; VS 2022 Community here has only ARM/ARM64 MSVC libs and no vcvars64.bat. User is installing "Desktop development with C++" + "C++ Clang tools for Windows" via Visual Studio Installer.
- 2026-11-28: physics NaN assert (PhysicsRigidBody.cpp:95, guard 0x1909770) is NOT caused by the timestep patch (still crashes with it disabled in Kestrel). The game's own code continues after the assert's `int 0x41` debugger break; both runtimes treat int 0x41 as fatal. Patch `nan_assert_continue` (0x19097f0 cd41 -> 6690) added for AnyPS5 (TOML) and Kestrel (Source/kestrel/PPSA01325-assert.xml). Root cause of the NaN (entity position getter, vcall [rax+0x70] in 0x10d9c50) still unknown.
- 2026-11-28 correction: Kestrel CPU Plaza = 39-47 fps with 24-30 % frames > 20 ms (not a steady 60).

## 2026-11-28 Kestrel run (report-20261128-195742)
- `astro_nan_assert_continue` applied; `!pos.IsNan()` (PhysicsRigidBody.cpp:95) was continued, then `!rot.IsNan()`
  (PhysicsRigidBody.cpp:120, `int 0x41` at `0x19099b8`, caller again `0x10d9c50`) crashed. The whole transform of one
  entity is NaN (`0xffc00000` = x86 default NaN, i.e. computed by an invalid operation such as 0/0, not garbage memory).
  The crash point varies, which fits a load-timing race (data streamed from a slow HDD arriving later than on a PS5 SSD).
- Frame times: 57.6 fps average over 264 s, 0.5 % of frames > 33 ms; stalls at boot/intro (3.2 s), 118 s (0.4 s) and
  entering Cooling Springs (1.8 s + 1.7 s + several 70–170 ms): new shaders/pipelines (85 PS, 60 VS compiled this run)
  plus level streaming.
- Adaptive triggers / haptics: not implemented in Kestrel (planned via AnyPS5 in the hybrid).

## 2026-11-28 Kestrel run 2 (report-20261128-200954, int 0x41 skip)
- No crash: Cooling Springs loaded and playable (beach reached). 522,000 assert breaks skipped in ~5 min, mostly
  PhysicsRigidBody.cpp:95/102/109/120 (`!pos.IsNan()`, `!rot.IsNan()`): a set of bodies stays NaN every frame. Root cause
  of the NaN still unknown; it costs a formatted log write plus a host exception per assert (guest log 106 MB).
- `Vulkan pipeline cache: disabled (dirty build)`: the locally patched Kestrel source made the build "-dirty", so every
  pipeline was rebuilt → 7.4 s freeze right after the world loaded, 1–2 s stalls. Fixed by committing the patch locally.
- Frame times: 55.1 fps average over 296 s; 30–110 s after loading many frames are exactly 33 ms (the game drops to
  the next vblank when it misses 16.7 ms = camera microstutter); steady 60 fps from 165 s on.
- Still open: black flashes (no log evidence yet), audio crackle (no underrun messages logged), no adaptive triggers.

## 2026-11-28 Kestrel run 3 (report-20261128-202027, + astro_silence_asserts) — Cooling Springs completed
- 0 asserts and 0 int 0x41 breaks logged; level finished and saved.
- Still built "-dirty" (pipeline cache off) in this run: 56.5 fps average over 599 s, 51 frames > 100 ms, 12 > 500 ms
  (worst 3.4 s); stalls cluster where new effects appear (ice breaking, water, glass) = first-time pipeline creation.
  The rebuild after this run is clean (`e098ed9`), so the cache is used from the next launch.
- Long black screen after finishing the level: loading back to CPU Plaza from the HDD plus pipeline creation.
- CPU Plaza: 45–50 fps with audio crackle. Many frames are exactly 33 ms (missed vblank → microstutter).
- `Unresolved import stub called: X+4jdIS75P0[AudioIn_v1]` repeats (microphone input not implemented).
- Report mode always writes the guest log (~100 MB / 10 min); for normal play run without `-Report`.
- Haptics / adaptive triggers: Kestrel only drives the legacy large/small rumble motors (logged as 0).

## 2026-11-28 Kestrel profile (GPU Jungle / CPU Plaza, speed patch on, pipeline cache on)
- No more slow motion with `game_speed_patch = on` (real-time timestep).
- 30–50 fps in GPU Jungle, ~40–50 in CPU Plaza; "explosion" when entering a world drops to ~0 fps for seconds.
- Bottleneck is **one Kestrel host thread at ~98 % of a core** (graphics command processing); RTX 5080 only ~56 %
  busy at 157 W of 360 W; guest threads ~20–30 % each.
- `Tools/sample_thread.ps1` (RIP sampler) + llvm-symbolizer on that thread: flat per-draw cost —
  kyty 57 % (CompiledSrtPlan::Run 5.4 %, TrackingLock lock/unlock 6.3 %, MaterializeResources 3.2 %,
  per-draw `std::vector` free 3 %, BufferCache Find/Obtain/HasGpuDirtyBytes 6 %, VertexProgramMemo::Prepare 2.2 %),
  VCRUNTIME memcpy/memset 15.5 %, NVIDIA driver 11 %, ntdll (heap/locks) 10 %, win32u 6 %.
- Experiment `vertex_fetch = gpu`: WORSE (2026-11-28) — vertex glitches (trees bouncing), texture flicker, heavier stutter in CPU Plaza and GPU Jungle. Reverted to `cpu`.
- Call-stack profile (`Tools/sample_stacks.ps1` + `Tools/aggregate_stacks.py`) of the hot thread:
  `PipelineCache::GetGraphicsPrograms` 31.5 % inclusive (shader resource materialization `MaterializeResources`
  26.5 %, SRT walking), NVIDIA driver 24 %, `CpOpReleaseMem → BeginNext → DrainOcclusionBeforeReuse →
  MasterSemaphore::Wait` 7 % (CPU waits for the GPU to read occlusion query results → CPU and GPU take turns),
  texture-cache image destruction 4 %.
- Experiment: `Tools/play_kestrel.bat` sets `KYTY_OCCLUSION_QUERIES=0` (no GPU queries; every query reports visible).
- Occlusion queries off (`Tools/play_kestrel.bat`): the GPU wait disappears from the profile, but the user sees
  no clear difference in game; GPU load stays ~45–50 %.
- `KYTY_MATERIALIZE_STATS=1` (patch 0002), CPU Plaza + GPU Jungle: ~2.4 M resource materializations per 5 s
  (~8,000 per frame at 60 fps); only 0.6–1.5 % repeat the same program's previous user data, and 1–15 % repeat its
  previous descriptors. A "same as last draw" memo would save almost nothing: the cost must come from making
  each materialization cheaper or from recording draws on more than one thread.

## 2026-11-28 AnyKyty first run (Outputnykyty, all 5 game patches)
- "Very playable": CPU Plaza ~60 fps with drops to 45–50 and some stutter; GPU Jungle 60 fps in parts, microstutter in
  others. DualSense haptics work (`AudioOut2: controller speaker and vibration ports play on ... DualSense`).
  No black flashes and no audio crackle.
- Freeze of a few seconds when a world loads (CPU Plaza → GPU Jungle): `Pipeline notice: shown, state waiting
  (... 1 game threads waiting)` for up to 20 s = pipelines compiled on first visit. They are stored in
  `Outputnykyty\_PipelineCache` when the game is quit normally and precompiled at the next start
  (`KYTY_STARTUP_WAIT_SECONDS`). Upstream issue simnJS/AnyPS5#33.
- Remaining drops: AnyKyty's execute stage is its limit on GPU-driven games (upstream "architecture v2", #168).
