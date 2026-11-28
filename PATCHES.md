# Preliminary patches — Astro's Playroom (PPSA01325) 01.905.000

All patches target **game version 01.905.000** only and are verified against the original bytes before they are
applied (a mismatch stops the build). They contain no game code beyond the few bytes they replace.
Status legend: **tested** = verified in game by a user run; **untested** = applied but not yet verified in game.

## Game patches

### AnyPS5 relinker — `Source/patches/PPSA01325.toml`
Applied by `Tools/build.ps1` during relinking (`relinker --patches`). Requires `Tools/prepare_eboot.py`.

| Name | Address | Change | Purpose | Status |
|---|---|---|---|---|
| `timestep_call` | `0x1842e83` | `e828000000` → `e8783c6f00` | `Application::Run` calls the timestep code cave instead of the one-frame function | tested (no slow motion below 60 fps) |
| `timestep_cave` | `0x1f36b00` | zero tail → cave (96 bytes) | `dt = clamp(now - last, 1/120 s, 1/30 s)` from `sceKernelGetProcessTime` | tested |
| `timestep_getter` | `0x1b4b930` | `c5fb1005…` → `c5fa5a05…` | 1/fps getter returns `(double)dt` | tested |
| `silence_asserts` | `0x1b3dd20` | `55 48 89 e5` → `31 c0 c3 90` | assert reporter returns 0: no assert output, no debugger break at any of the 11,056 sites | tested with AnyKyty 2026-11-28 (Cooling Springs save, CPU Plaza, GPU Jungle) |
| `nan_assert_continue` | `0x19097f0` | `cd 41` → `66 90` | continue after the physics NaN assert's debugger break, as the game's own code does | works for this one site (see Kestrel result); the game has 11,056 assert sites, so a runtime-wide fix is preferred |

Timestep patch: ported from [Kestrel](https://github.com/Yugendren/Kestrel) `patches/PPSA01325.xml`
("correct speed at any frame rate", author yugendren, GPL-2.0); maximum step lowered from 1/10 s to 1/30 s.
Below 30 fps the game slows down slightly instead of taking very large physics steps.

### Kestrel — `Source/kestrel/PPSA01325-assert.xml`
Installed into Kestrel's `patches/PPSA01325.xml` by `Tools/build_kestrel.ps1` and enabled with
`--patch astro_nan_assert_continue` (Kestrel's `--game-patch` expects JSON cheats, not XML).

| Name | Address | Change | Status |
|---|---|---|---|
| `astro_silence_asserts` | `0x1b3dd20` | `55 48 89 e5` → `31 c0 c3 90` | assert reporter returns 0 at once: no formatting/log output, no break (Cooling Springs reports ~1,700 NaN asserts/s) | **tested 2026-11-28**: 0 asserts / 0 breaks in a 600 s run; Cooling Springs completed |
| `astro_nan_assert_continue` | `0x19097f0` | `cd 41` → `66 90` | tested 2026-11-28: applied, `!pos.IsNan()` (line 95) passed, but the next guard `!rot.IsNan()` (line 120, `int 0x41` at `0x19099b8`) crashed ~60 s after entering Cooling Springs → superseded by the Kestrel runtime patch below |

Background: the SetPosition guard at `0x1909770` checks the position for NaN, reports
`PhysicsRigidBody.cpp:95 !pos.IsNan()` through `0x1b3dd20`, then executes `int 0x41` (debugger break) and jumps back
to continue. Both runtimes treat `int 0x41` as fatal. The NaN itself comes from an entity position getter
(virtual call `[rax+0x70]` in `0x10d9c50`); its root cause is still unknown, so this patch is a workaround.

## Runtime patches

### Kestrel — `Source/kestrel-patches/`
Applied to the Kestrel checkout by `Tools/build_kestrel.ps1` (idempotent `git apply`).

| Patch | Change | Status |
|---|---|---|
| `0001-skip-guest-int41-debug-break.patch` | the host exception handler skips a guest `int 0x41` (the debugger break the game's assert macro runs after reporting; Windows raises it as an access violation at address `-1`) and logs `[int41] ... skipped` — covers all 11,056 assert sites (`Tools/find_asserts.py`) instead of patching them one by one | **tested 2026-11-28**: no crash, Cooling Springs playable to the beach (522,000 breaks skipped in ~5 min). `build_kestrel.ps1` commits it locally because Kestrel disables its pipeline cache for `-dirty` builds |
| `0002-materialize-stats.patch` | optional per-draw materialization repeat statistics (`KYTY_MATERIALIZE_STATS=1`) | tested (diagnostic only) |
| `0003-gpu-thread-performance-core.patch` | GPU command-processor thread: named, priority highest, no power throttling, restricted to performance-core CPU sets (`KYTY_GPU_THREAD_BOOST=0` disables) | built, untested in game |


### AnyPS5 — `Source/anyps5-patches/`
Applied to the pinned AnyPS5 checkout by `Tools/build.ps1` (idempotent `git apply`).

| Patch | Change | Status |
|---|---|---|
| `0001-agc-stencil-replace-with-zero-masked-value.patch` | AGC stencil "replace" by a value whose masked bits are all zero becomes `VK_STENCIL_OP_ZERO` (was: abort `stencil replacement 0x01 against test value 0x30 (masks 0xf0/0xf0) is unsupported` entering Cooling Springs) | tested (AnyPS5 `agc_driver_graphics_tests` pass; Cooling Springs reached) |

## Runtime settings (not patches)

| Setting | Why | Status |
|---|---|---|
| `APS5_HOST_IMPORT_MIB=15000` | default 12 GB host-import budget refuses ~11 GB of guest memory → GPU queue stall | tested |
| Noto fonts in `Output\anyps5-fonts\` | game needs PS5 system font sets; without them it crashes at boot | tested |
| `APS5_DRAW_PIPELINE=1`, `APS5_PIPELINED_DRAWS=32`, `APS5_PIPELINE_DISPATCH=1`, `APS5_BATCH_CAP=32` | AnyPS5 performance options | small, unproven gain |

This file is updated after every test run.
