# Third-party notices

This repository contains only original scripts, documentation and game patch data. Third-party projects are
downloaded from their official sources by the build scripts and are not redistributed here.

| Project | Use | License |
|---|---|---|
| [AnyKyty](https://github.com/simnJS/AnyPS5/tree/AnyKyty) (simnJS/AnyPS5, branch `AnyKyty`) | runtime: relinker, system libraries, Kyty graphics core; built from source | GPL-2.0 |
| [AnyPS5](https://github.com/boykopovar/AnyPS5) by boykopovar and contributors | upstream of AnyKyty's relinker and system libraries | GPL-2.0-only |
| [KytyPS5](https://github.com/KytyPS5/KytyPS5) / Kyty by InoriRus and contributors | upstream of AnyKyty's graphics core | see the project |
| [Kestrel](https://github.com/Yugendren/Kestrel) by yugendren | source of the timestep patch data ported to `Source/patches/PPSA01325.toml` | GPL-2.0 |
| [KytyPS5/ext-ffmpeg-core](https://github.com/KytyPS5/ext-ffmpeg-core) | FFmpeg static libraries required by AnyKyty's build (downloaded, SHA-256 verified) | FFmpeg: LGPL/GPL, see the release |
| [WinLibs](https://winlibs.com/) GCC, [LLVM](https://llvm.org/) | toolchain (downloaded, SHA-256 verified) | GPL with runtime exception; Apache-2.0 with LLVM exception |
| [Packwright](https://github.com/itsmemac/Packwright) | optional tool to extract your own package (not used by the scripts) | GPL-3.0 |
| [Noto Sans](https://github.com/notofonts/latin-greek-cyrillic) | system-font substitutes, placed by the user | SIL Open Font License 1.1 |
| [Capstone](https://www.capstone-engine.org/) (Python) | optional, used by `Tools/disasm.py` | BSD-3-Clause |

Astro's Playroom is © Sony Interactive Entertainment. This project is not affiliated with or endorsed by Sony
Interactive Entertainment or Team ASOBI.
