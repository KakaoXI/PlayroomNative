@echo off
rem PlayroomNative: start the AnyKyty build with AnyKyty's performance overlay visible from the first frame
rem (FPS, frame time graph, min/avg/max, draws and dispatches per frame, pipelines created, VRAM).
rem Pass 1 for the compact page or 2 (default) for the detailed page; F10 cycles the pages in game.
rem To record a video of only the game window: Xbox Game Bar, Win+Alt+R (start/stop), with the game focused.
setlocal
set "ANYPS5_OVERLAY=2"
if not "%~1"=="" set "ANYPS5_OVERLAY=%~1"
set "ANYPS5_OVERLAY_POS=tr"
call "%~dp0play_anykyty.bat"
