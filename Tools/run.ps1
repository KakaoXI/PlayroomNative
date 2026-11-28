<#
.SYNOPSIS
  Test launch of Output\AstroPlayroom.exe: log to Logs\<Name>.log, window screenshots at given seconds, then stop.
.EXAMPLE
  .\Tools\run.ps1 -Name run3 -Shots 60,90,120 -Env @{ APS5_HOST_IMPORT_MIB = '15000' }
#>
param(
    [string]$Name = 'run',
    [string[]]$Shots = @('30', '60', '90'),   # also accepts "30,60,90" (powershell -File passes text)
    [hashtable]$Env = @{},
    [int]$HostImportMiB = 15000,               # default 12 GB budget stalls the GPU queue (see PROGRESS.md)
    [string]$Vars = '',                        # "KEY=VALUE;KEY=VALUE" (works with powershell -File)
    [switch]$KeepRunning
)
foreach ($pair in ($Vars -split ';' | Where-Object { $_ -match '=' })) {
    $k, $v = $pair -split '=', 2; $Env[$k.Trim()] = $v.Trim()
}
$Shots = @($Shots -join ',' -split ',' | Where-Object { $_ -match '^\s*\d+\s*$' } | ForEach-Object { [int]$_ })
if (-not $Env.ContainsKey('APS5_HOST_IMPORT_MIB')) { $Env['APS5_HOST_IMPORT_MIB'] = "$HostImportMiB" }
# Perf options under evaluation (PROGRESS.md): gain vs AnyPS5 defaults not yet proven by a same-view A/B test.
$Defaults = @{ APS5_DRAW_PIPELINE = '1'; APS5_PIPELINED_DRAWS = '32'; APS5_PIPELINE_DISPATCH = '1'; APS5_BATCH_CAP = '32' }
foreach ($k in $Defaults.Keys) { if (-not $Env.ContainsKey($k)) { $Env[$k] = $Defaults[$k] } }
$Root = Split-Path -Parent $PSScriptRoot
$Out = "$Root\Output"
$Log = "$Root\Logs\$Name.log"
Remove-Item $Log -ErrorAction SilentlyContinue
$env:ANYPS5_LOG_FILE = $Log
foreach ($k in $Env.Keys) { Set-Item "env:$k" $Env[$k] }
. "$PSScriptRoot\WindowShot.ps1"
$p = Start-Process -FilePath "$Out\AstroPlayroom.exe" -WorkingDirectory $Out -PassThru
$t0 = 0
foreach ($t in $Shots) {
    Start-Sleep -Seconds ($t - $t0); $t0 = $t
    $p.Refresh()
    if ($p.HasExited) { "t=$t EXITED code=$($p.ExitCode)"; break }
    "t=$t title='$($p.MainWindowTitle)' ws=$([int]($p.WorkingSet64 / 1MB))MB"
    $h = $p.MainWindowHandle
    if ($h -ne 0) {
        Save-WindowShot $h "$Root\Logs\${Name}_$t.png" | Out-Null
    }
}
if (-not $KeepRunning -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force }
Start-Sleep -Milliseconds 500
$txt = Get-Content $Log -Raw -ErrorAction SilentlyContinue
"FATAL=$(([regex]::Matches($txt, 'FATAL')).Count) stalls=$(([regex]::Matches($txt, 'still waiting')).Count) importRefused=$(([regex]::Matches($txt, 'imports \(\d+ MiB\) refused')).Count)"
([regex]::Matches($txt, 'LoadLevelResources: [^\r\n]+') | ForEach-Object { $_.Value }) -join ' | '
