# PROGRESS

_Last update: 2026-11-28 (session 1, rev 4)_

## Milestones
| M | Status | Evidence |
|---|---|---|
| M0 FPKG identified | **DONE** | `\x7FFIH` debug fPKG (byte 0x05=0x00), PPSA01325 01.905.000, SHA-256 below |
| M1 usable files extracted | **DONE** | Packwright (built from source) -> `E:\AstroRecomp\Dumps\PPSA01325`: 34,384 files, 27.59 GiB; `Logs/inventory.csv`; no reparse points, nothing outside dest |
| M2 runtime selected | **DONE** | AnyPS5 relinker + AnyPS5 HLE libs (Kestrel = oracle) |
| M3 runtime compiled | **DONE** | AnyPS5 @045b7d7, WinLibs GCC 15.2.0: `relinker.exe` + 417 libs, 0 errors (`Logs/anyps5_build.log`) |
| M4 executable loaded | **DONE** | `Output/AstroPlayroom.exe` (76.7 MB PE, `--windows --registry --to-intel`), 2 guest modules (libc, libSceNpCppWebApi), 2790 external PRX refs (`Logs/relink.log`) |
| M5 entry point executed | **DONE** | window "ASTRO's PLAYROOM", threads, file I/O on /app0 (`Logs/run1.log`) |
| M6 startup functions | **DONE** | loads title_new / intro / opening levels, haptics, shaders compiled+cached (`Logs/run3.log`) |
| M7 first original graphics | **DONE** | `Logs/run2_60.png`: opening cinematic (Astro inside the console) rendered via Vulkan at 59.94 FPS |
| M8 title screen | **DONE** | user-driven run: intro -> DualSense tutorial (`Logs/manual1_180.png`); the earlier black screen was the game waiting for pad input |
| M9 interactive menu | **DONE** | pausemenu / timeattack_menu loaded and used by user |
| M10 CPU Plaza playable | **DONE** | `Logs/manual1_now.png` (Astro moving, coins), user confirmed |
| M11 first level playable | **PARTIAL** | Cooling Springs: entered, slide passed, beach reached (`Logs/perf2_now.png`); 10-15 fps |

## How to run (current)
1. `powershell -File Tools\build.ps1 -SkipBuild` (unwrap fSELF + relink + app0 layout). Full build: omit `-SkipBuild`.
2. `Output\anyps5-fonts\` must hold Noto substitutes (NotoSans 8 weights, NotoSansThai/Arabic x4). Without them: crash in `OdxAsyncLoader` (null read in guest libc).
3. Launch with `APS5_HOST_IMPORT_MIB=15000`: `Tools\run.ps1 -Name runN -Shots 30,60 -Env @{APS5_HOST_IMPORT_MIB='15000'}`.
   Default budget (12158 MiB) refuses ~11 GB of guest-memory imports -> `WAIT_REG_MEM_64 ... still waiting` GPU stall.
Output layout: `Output\AstroPlayroom.exe`, `libs\` (AnyPS5 PRX + MinGW DLLs), `app0\` (eboot.bin, sce_sys, sce_module\*.guest.prx copied; `data`, `playgo-languages` = junctions to E:).

## Problems solved
- PS5 FPKG extraction: ps5-fpkg-converter rejected (bundles closed, IL-patched LibProsperoPkg.dll). Packwright 8f579ce built from source (.NET 10), CLI extract with path containment (`ResolveContained`).
- FFmpeg prebuilt for AnyPS5 pre-downloaded and hash-checked (release 9ac4cfd195f1, CI-built, sha256 e4be9938…).
- PS 5.1 treated git stderr as fatal -> `$ErrorActionPreference='Continue'` + exit-code checks.
- build.ps1 app0 path had a BEL control char (`\a`) -> fixed.
- Missing system fonts -> Noto substitutes (SIL OFL) fix the OdxAsyncLoader crash.
- GPU stall -> `APS5_HOST_IMPORT_MIB=15000`.

## Performance analysis (2026-11-28, overlay page 2, Cooling Springs beach)
FPS 14.7, frame 69 ms. `Q0 WAIT GPU 0.0` -> GPU not the bottleneck. `BUSY% Q0 98 Q3D 100`: packet workers saturated.
DRIVER.PACKET 135 ms/frame = MEMORY_WAIT (blocked.record) 62 ms + DRAW 48.6 ms. DRAW CACHE hit 1.3 %. COMMIT 39.5/42.7 GB, 1709 faults/s, host imports 12.0/14.6 GB.
-> CPU-side AGC translation is the bottleneck: label waits blocked on the recorder (CPU waits for recorded GPU work) and per-draw processing with almost no draw-cache reuse.
Options tested: APS5_DRAW_PIPELINE=1 + APS5_PIPELINED_DRAWS=32 + APS5_PIPELINE_DISPATCH=1 (no visual errors, no epoch-proof mismatches, ~15 fps).
The VideoOut path cannot lower the render resolution: the game keeps 3840x2160 buffers even when AnyPS5 reports a <4K display.

## Current issue / next
- Black window after `opening` level (from ~60 s). Next: check whether the game waits for pad input (DualSense not yet tested), compare with Kestrel notes, inspect present/flip path and last draws; try `APS5_TRACE_MARKERS`-style tracing.
- Missing font sets: CJK (`NotoSansCJK-*.ttc`) and Mono not provided yet (`file=(none)` for 0x1A0835D3/D7, 0x18082444, 0x180CAC44, 0x180CB0D4, 0x180804C7).
- Port Kestrel `patches/PPSA01325.xml` timestep fix to AnyPS5 patch format (for >60 fps).

## Package facts (M0)
- Input: the user's own debug fPKG `IP9100-PPSA01325_00-PREINMASTER00000.pkg` (11,656,866,976 B); location configured in `astro.paths.local.json` (not tracked).
- FIH: PFS @0x10000 size 0x2b0d20000 (AES-XTS, key from package metadata/default passcode, not retail keys); CNT @0x2b13a0000 (30 entries, `Logs/cnt_entries.txt`); plaintext sce_sys metadata also in `E:\AstroRecomp\Extracted\cnt_meta`.
- Dump: eboot.bin (fSELF, 73 MB), sce_module/{libc,libSceNpCppWebApi}.prx (fSELF), sce_sys/, data/{prein,common,bond_playground,multi_platformer,system,users,_work2}, playgo-languages/.

## Repositories / dependencies (pins)
| Repo | Pin | License | Use |
|---|---|---|---|
| boykopovar/AnyPS5 | 045b7d78131e1727c8f502fc0959b45d66154ca2 (+39 submodules) | GPL-2.0 | relinker, HLE libs, AGC->Vulkan |
| itsmemac/Packwright | 8f579ce811321e6e00323af1f1820e828f92eeb7 | GPL-3.0 | FPKG extraction (tool only, not shipped) |
| Yugendren/Kestrel | a46319947550d9351f992ab237f0254596753056 | GPL-2.0 | PPSA01325 patches/notes |
| Jetsku/KytyPS5 | dd9f9901dbafc5419a8f8e98b8bda0eb80492b2c | GPL-2.0 | PPSA01325 preset reference |
| imnotsharingmyname/pcportastrobot | 6da78ab4771ad949dcbed38bc46b90255ef813c7 | none | reference only |
| sub0x00001/ps5-fpkg-converter | 60859780a6bc96e5c1ce959df1801c45336a4007 | GPL-3.0 | rejected (closed DLL) |
| WinLibs GCC 15.2.0 UCRT r7 | sha256 cb2fbad6…b815 (matches GitHub digest) | GPL | compiler |
| CMake (pip --user), Ninja (pip), .NET SDK 10.0.301 (preinstalled) | | | build |
| Noto fonts (notofonts.github.io main) | | SIL OFL 1.1 | system font substitutes |

## Environment
i7-13700K (24 threads), RTX 5080 16 GB, 32 GB RAM. Kaspersky 21.x active (Defender passive). Smart App Control off (state 0, not changed by us).

## Storage (2026-11-28)
- SSD project ≈ 4.5 GB (References ≈ 2.2 GB incl. AnyPS5 submodules, Build 1.4 GB, Tools/toolchains ≈ 0.9 GB, Output ≈ 0.6 GB incl. shader cache).
- HDD `E:\AstroRecomp` ≈ 27.7 GB (Dumps 27.59 GB, Extracted 37 MB). E: free ≈ 29.7 GB.
- Total ≈ 32 GB (limit 60 GB).

## Perf result 2026-11-28 (Cooling Springs beach, perf3_overlay.png)
APS5_BATCH_CAP=32 (+ DRAW_PIPELINE/PIPELINED_DRAWS=32/PIPELINE_DISPATCH): CORRECTED - the 28.3 fps / 68.9 ms capture was taken looking at the sky (user report), so it is NOT comparable with perf2 (14.7 fps, ground view). Normal view with these settings: ~18 fps (window title). Real gain is small and unproven; a controlled A/B in the same spot and camera is still needed. CPU Plaza ~8 fps. Disk reads during gameplay 0.08 MB/s (HDD only affects loading, ~105 MB/s while loading). These are now run.ps1 defaults. Timestep max 1/30 s => slow-mo below 30 fps (trade-off vs physics NaN).

## Profiling 2026-11-28 (automated bench, CPU Plaza spawn, Tools/bench.ps1)
- Baseline b1_cur: avg 9.6 / min 8.7 fps. b3_prof (PROFILE_DRAW + trace): frame p50 127.6 ms.
- Queue 0x3d: Driver.Packet 126.6 ms/frame, of which memory_wait 94 ms (waits on GPU-produced labels). Draw committer 29 ms, finisher 15 ms.
- b4_gpu (PROFILE_GPU): "GPU busy 55 ms" is mostly idle span inside batches: 30 ms batches hold ~0.6 ms of measured work (staging/draw) -> cross-queue serialization, not GPU load.
- AnyPS5 discussion #3232 (Astro's Playroom, last comment 2026-11-23): others get 4.5-11.6 fps; ~9k draws/frame at ~21-22 us each (CPU-bound driver). Tried by others: APS5_FAST_F32=1 (+5%), APS5_OUTPUT_RESOLUTION=1920x1080 (no gain, game renders 3840x2160), APS5_PREBUILD_THREADS=4.
- Conclusion: AnyPS5's AGC driver cannot reach 30 fps here without a multi-week rewrite of draw recording + cross-queue sync.
- Candidate direction: hybrid = AnyPS5-relinked CPU code + Kyty/Kestrel GPU stack (Kestrel reports 25-60 fps for PPSA01325; AstroHybrid uses this architecture for Astro Bot). Implement ourselves (AnyPS5 + Kestrel are GPL; AstroHybrid unlicensed = ideas only). Step 1: build Kestrel from source and measure the same scene.

## Kestrel evaluation (2026-11-28, built from source a463199 with LLVM 23 clang-cl + MSVC 14.36 + glslang 16.6.0)
- CPU Plaza once warm: steady 60 fps (16.7 ms p50, max 17.5 ms) vs AnyPS5 9.6 fps. First-visit stalls 2-14 s (pipeline/shader prep + HDD loads); Kestrel keeps `_PipelineCache\PPSA01325.bin` (10.3 MB after 1st run).
- Crash entering Cooling Springs = game assert `PhysicsRigidBody.cpp:95 !pos.IsNan()` at guest 0x19097f0 (int 0x41) - SAME assert as AnyPS5 slide crash (AstroPlayroom.exe+0x19197f0 = guest 0x19097f0 + 64 KiB PE header).
  Common factor: variable-timestep patch (Kestrel max dt 1/10 s). Hypothesis: dt spike after multi-second load stall -> NaN. Test: Kestrel with game_speed_patch=off (Source/kestrel/kestrel.local.ini).
- User report on Kestrel: audio crackle, occasional stutter in plaza, no adaptive triggers (Kestrel libPad has partial trigger code; AnyPS5 implements trigger effects + HD haptics -> keep AnyPS5 for pad/audio in the hybrid).
