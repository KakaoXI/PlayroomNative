# ROADMAP
1. M1 — receive decrypted dump, validate (check_dump.py), inventory on HDD.
2. M3 — build AnyPS5 relinker + Windows libs at a pinned commit (WinLibs GCC 15.2.0, CMake, Ninja).
3. M4/M5 — relink eboot -> AstroPlayroom.exe, reach entry point; log missing NIDs (IMPORTS.md).
4. M6–M8 — fix startup HLE gaps, first frame, title screen. Cross-check with Kestrel as oracle.
5. M9–M12 — menus, CPU Plaza, the four worlds (Cooling Springs, GPU Jungle, SSD Speedway, Memory Meadow).
6. M13 — DualSense (haptics, adaptive triggers, gyro, touchpad, mic, speaker), audio, saves.
7. M14–M15 — full completion, timestep patch for >60 fps, resolution/upscalers, Reflex, stutter.
