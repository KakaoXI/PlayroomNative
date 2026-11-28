<#
.SYNOPSIS
  Repeatable performance benchmark: boots the game, presses Cross (scripted pad) until a gameplay
  level loads, waits for the scene to settle, then samples the window-title FPS once per second.
.EXAMPLE
  .\Tools\bench.ps1 -Name base -Vars "APS5_BATCH_CAP=128"
  .\Tools\bench.ps1 -Name a1 -NoDefaults          # AnyPS5 defaults only (plus host import budget)
#>
param(
    [string]$Name = 'bench',
    [string]$Vars = '',
    [switch]$NoDefaults,
    [int]$SettleSec = 25,
    [int]$SampleSec = 30,
    [int]$BootTimeoutSec = 300,
    [string]$LevelPattern = 'LoadLevelResources: (cpuplaza|spring|jetpack|ballrolling)[a-z_0-9]*',
    [string[]]$Inputs = @()          # extra pad commands after the level settles, e.g. "cross", "release --left-stick 128 0 --hold-ms 2000"
)
$Root = Split-Path -Parent $PSScriptRoot
$Out = "$Root\Output"
$Log = "$Root\Logs\$Name.log"
$Pad = "$Root\Cache\pad-$Name.cmd"
$PadTool = "$Root\References\boykopovar_AnyPS5\tools\pad_input.py"
Remove-Item $Log, $Pad -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$Root\Cache" | Out-Null

$envs = @{ ANYPS5_LOG_FILE = $Log; APS5_PAD_INPUT_FILE = $Pad; APS5_HOST_IMPORT_MIB = '15000' }
if (-not $NoDefaults) {
    $envs += @{ APS5_DRAW_PIPELINE = '1'; APS5_PIPELINED_DRAWS = '32'; APS5_PIPELINE_DISPATCH = '1'; APS5_BATCH_CAP = '32' }
}
foreach ($pair in ($Vars -split ';' | Where-Object { $_ -match '=' })) { $k, $v = $pair -split '=', 2; $envs[$k.Trim()] = $v.Trim() }
$Trig = "$Root\Cache\trigger-$Name"
Remove-Item $Trig -ErrorAction SilentlyContinue
if ($envs.Keys -match '^APS5_TRACE_(FRAMES|SECONDS)$') {
    $envs['APS5_TRACE_TRIGGER_FILE'] = $Trig
    if (-not $envs.ContainsKey('APS5_TRACE_DIR')) { $envs['APS5_TRACE_DIR'] = "$Root\Logs\trace-$Name" }
    New-Item -ItemType Directory -Force $envs['APS5_TRACE_DIR'] | Out-Null
}
foreach ($k in $envs.Keys) { Set-Item "env:$k" $envs[$k] }
"env: " + (($envs.Keys | Where-Object { $_ -like 'APS5_*' } | Sort-Object | ForEach-Object { "$_=$($envs[$_])" }) -join ' ')

function Press([string]$cmd) { $a = @($PadTool, $Pad) + ($cmd -split ' '); & python -I @a | Out-Null }
function LogText { if (Test-Path $Log) { Get-Content $Log -Raw -ErrorAction SilentlyContinue } else { '' } }

if (Get-Process AstroPlayroom -ErrorAction SilentlyContinue) { throw 'AstroPlayroom is already running' }
$p = Start-Process -FilePath "$Out\AstroPlayroom.exe" -WorkingDirectory $Out -PassThru
$t0 = Get-Date
$level = $null
while (-not $level) {
    Start-Sleep -Seconds 4
    if ($p.HasExited) { throw "game exited during boot (code $($p.ExitCode))" }
    if (((Get-Date) - $t0).TotalSeconds -gt $BootTimeoutSec) { Stop-Process -Id $p.Id -Force; throw 'boot timeout: no gameplay level loaded' }
    $txt = LogText
    $m = [regex]::Matches($txt, $LevelPattern)
    if ($m.Count) { $level = $m[$m.Count - 1].Value }
    elseif ($txt -match 'LoadLevelResources: opening') { Press 'cross' }   # pressing earlier races the async haptics loader (OdxAsyncLoader crash)
}
"level loaded after {0:N0} s: {1}" -f ((Get-Date) - $t0).TotalSeconds, $level
# The plaza also loads behind the title menu: confirm CONTINUE (harmless jump if already in gameplay).
foreach ($i in 1..2) { Start-Sleep -Seconds 3; Press 'cross' }
Start-Sleep -Seconds $SettleSec
foreach ($cmd in $Inputs) { Press $cmd; Start-Sleep -Milliseconds 500 }
if ($envs.ContainsKey('APS5_TRACE_TRIGGER_FILE')) { New-Item -ItemType File -Force $Trig | Out-Null; 'trace trigger armed' }

$samples = @()
for ($i = 0; $i -lt $SampleSec; $i++) {
    Start-Sleep -Seconds 1
    $p.Refresh()
    if ($p.HasExited) { "game exited during sampling (code $($p.ExitCode))"; break }
    if ($p.MainWindowTitle -match 'FPS: ([0-9.]+)') { $samples += [double]$Matches[1] }
}
. "$PSScriptRoot\WindowShot.ps1"
if (-not $p.HasExited) {
    Save-WindowShot $p.MainWindowHandle "$Root\Logs\$Name.png" | Out-Null
    $p.CloseMainWindow() | Out-Null
    if (-not $p.WaitForExit(15000)) { Stop-Process -Id $p.Id -Force }
}
if ($samples.Count) {
    $s = $samples | Sort-Object
    $avg = ($samples | Measure-Object -Average).Average
    $p10 = $s[[math]::Floor(($s.Count - 1) * 0.1)]
    $line = "{0} | {1} | avg {2:N1} | min {3:N1} | p10 {4:N1} | max {5:N1} | n {6} | {7}" -f (Get-Date -Format 'yyyy-MM-dd HH:mm'), $Name, $avg, $s[0], $p10, $s[-1], $s.Count, $Vars
    $line
    Add-Content "$Root\Logs\bench_results.txt" $line
}
$txt = LogText
"FATAL=$(([regex]::Matches($txt, 'FATAL')).Count) stalls=$(([regex]::Matches($txt, 'still waiting')).Count)"
