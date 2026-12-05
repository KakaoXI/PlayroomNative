# Game patches — Astro's Playroom (PPSA01325) 01.905.000

`Source/patches/PPSA01325.toml` is applied by the AnyKyty relinker (`relinker --patches`) when the game is converted:
by `Tools/build_anykyty_game.ps1` from source, or by `PlayroomNative.exe` (Convert / `--prepare`) from the release
package, which carries the same file in `runtime\patches\`. Each entry names an address (guest VA in `eboot.elf`), the
expected original bytes and the new bytes. The relinker checks the original bytes first; a mismatch stops the
conversion, so the patches only apply to version `01.905.000`. They contain no game code beyond the bytes they
replace, and the dump itself is never modified.

| Name | Address | Change | Purpose | Status |
|---|---|---|---|---|
| `timestep_call` | `0x1842e83` | `e8 28 00 00 00` → `e8 78 3c 6f 00` | `Application::Run` calls the timestep code cave instead of the one-frame function | tested |
| `timestep_cave` | `0x1f36b00` | zero tail → 96-byte cave | `dt = clamp(now − last, 1/120 s, 1/30 s)` from `sceKernelGetProcessTime` | tested |
| `timestep_getter` | `0x1b4b930` | `c5 fb 10 05 …` → `c5 fa 5a 05 …` | the 1/fps getter returns `(double)dt` | tested |
| `nan_assert_continue` | `0x19097f0` | `cd 41` → `66 90` | continue after the `!pos.IsNan()` assert's debugger break at this one site | tested; superseded by `silence_asserts` |
| `silence_asserts` | `0x1b3dd20` | `55 48 89 e5` → `31 c0 c3 90` | the assert reporter returns 0: no assert output and no debugger break at any of the 11,056 assert sites | tested |
| `vipbot_release_status` | `0xa79ba0` | `55 48 89 e5` → `b0 01 c3 90` | the special bots' release check (2024 update) always answers "released"; offline only Sony's online lookup could set it. The bots still need the PS5 artifact | tested 2026-12-05 (bots, portal, trophies) |

"Tested" means used in the preliminary play sessions of 2026-11-28 (CPU Plaza, GPU Jungle, a Cooling Springs save);
it is not a full-game verification.

## Timestep (game speed)

The game advances a fixed 1/60 s per frame, so it runs in slow motion below 60 fps. The three `timestep_*` entries
make it advance by the real elapsed time. They are ported from the patch "Astro's Playroom - correct speed at any frame
rate" by yugendren ([Kestrel](https://github.com/Yugendren/Kestrel/blob/a46319947550d9351f992ab237f0254596753056/patches/PPSA01325.xml),
GPL-2.0); the upper bound of a step was lowered from 1/10 s to 1/30 s. Below 30 fps the game slows down slightly
instead of taking very large physics steps.

Some physics depends on the step size, not only on the elapsed time: players reported the frog suit dropped by the leaf
streams, rolling-ball jumps going too far, falls through the floor in the first dinosaur fight and through the raised
floor of CPU Plaza, changing with the frame rate. The launcher's **Game timing → Like PS5** relinks a variant without
the three `timestep_*` entries (`AstroPlayroom-…fixed60.exe`) and holds the frame rate at 60, so every step is 1/60 s
as on the console.

`timestep_cave` lives in the zero tail of the text segment (`0x1f36b00`–`0x1f38000`), which
`Tools/prepare_eboot.py` (or its C# port in the launcher) makes file-backed in the build copy of `eboot.elf` before
relinking.

## Physics asserts

In Cooling Springs some physics bodies report NaN positions and rotations every frame
(`PhysicsRigidBody.cpp:95/102/109/120`, about 1,700 asserts per second). The game's assert macro reports through
`0x1b3dd20` and, when the reporter returns non-zero, executes `int 0x41` (a debugger break) and then continues by
itself. On the PC runtime that break is fatal. `silence_asserts` makes the reporter return 0 immediately, so every
assert site continues as the game's own code intends, without the cost of formatting and logging each report.
The NaN itself comes from an entity position getter (virtual call `[rax+0x70]` in `0x10d9c50`); its root cause is
still unknown.

`Tools/find_asserts.py <eboot.elf>` lists the assert sites with their source file and line.

## Aspect ratio

The launcher's **Aspect ratio** (16:9, 16:10, 21:9, 21:10) relinks the game with one more patch file,
`Source/patches/PPSA01325-aspect-<ratio>.toml`, on top of `PPSA01325.toml` (and the DLSS mode file, when DLSS is on).
The variant executable is cached as `AstroPlayroom-aspect-<ratio>.exe` (`AstroPlayroom-dlss-<mode>-aspect-<ratio>.exe`
with DLSS), built by `DlssProfiles.Executable`. At 16:9 nothing changes.

| Name | Address | Change | Purpose | Status |
|---|---|---|---|---|
| `camera_aspect_ctor` | `0x161970d` | `398ee33f` (16/9) → the new aspect as a float | the camera constructor's default aspect (field `+0x1ac`) | 21:9 tested |
| `camera_aspect_clone` | `0x16198c8` | same | the camera clone constructor's default aspect | 21:9 tested |
| `camera_fov_jump` | `0x1619bcf` | `c4e3794ac310` → `e9 accf9100 90` | 16:10 only: the projection builder jumps to the cave in place of the `vblendvps` that selects P11 | start-up only |
| `camera_fov_cave` | `0x1f36b80` | zero tail → 48-byte cave | 16:10 only: the displaced `vblendvps`, then `P11 *= 0.9` (4 x `0.9f` at `+0x20`), then the jump back to `0x1619bd5` | start-up only |

The camera's vertical FOV is fixed and its projection is `P11 = cot(fov/2)`, `P00 = P11 / aspect`. A larger aspect
therefore widens the view at the same vertical FOV (21:9 and 21:10). 16:10 is narrower than 16:9, so the aspect alone
would crop the sides: the cave multiplies P11 by `1.6 / (16/9) = 0.9`, which keeps `P00` (the horizontal view) as at
16:9 and shows more above and below instead. The cave follows `timestep_cave` in the zero tail of the text segment.

The render target stays 16:9 (3840 x 2160, or 1920 x 1080 and the DLSS sizes), and the window is stretched to the
display (`KYTY_STRETCH=1`, set by the launcher): the 3D picture, drawn with the new aspect in the 16:9 picture, comes
out undistorted. The HUD would be stretched with it, so AnyKyty patch `0016` (`PLAYROOM_HUD_ASPECT`, also set by the
launcher) composes the final picture from a HUD image whose content sits in the central part that the stretch turns
back into a 16:9 region (`1/aspect * 16/9` of the width for wide ratios, `aspect / (16/9)` of the height at 16:10); the
rest of that image is the HUD's own edge column (row), so an empty HUD stays empty. The projection patches were found
by tracing the camera class (`0x16196c0` constructor, `0x1619850` clone constructor, `0x1619a90` projection builder).

Not covered: shadow and culling bounds were not traced (they follow the projection; check pop-in at the screen edges),
full-screen 2D screens such as the title screen stay a centered 16:9 picture, and the orthographic UI cameras are
unchanged. 16:10 was checked to start and run; its picture is untested.
