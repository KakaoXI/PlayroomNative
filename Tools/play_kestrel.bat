@echo off
rem PlayroomNative launcher for Kestrel: sets the project's runtime settings, then runs Kestrel's own
rem launcher (kestrel.local.ini is rendered by Tools\build_kestrel.ps1). Arguments are passed through,
rem e.g.  Tools\play_kestrel.bat -Report -Seconds 3600

rem Occlusion queries off: Kestrel otherwise waits for the GPU on every release-mem packet to read query
rem results back (CPU and GPU take turns). Fallback reports every query as visible (no wrong culling).
if not defined KYTY_OCCLUSION_QUERIES set KYTY_OCCLUSION_QUERIES=0

call "%~dp0..\References\Yugendren_Kestrel\kestrel.bat" %*
exit /b %ERRORLEVEL%
