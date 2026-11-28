<#
.SYNOPSIS
  Launch Kestrel through its own launcher (References\Yugendren_Kestrel\kestrel.ps1 + kestrel.local.ini),
  sample the window-title FPS once per second, take screenshots, then close it.
.EXAMPLE
  .\Tools\bench_kestrel.ps1 -Name k1 -Seconds 150 -Shots 60,120,150
#>
param([string]$Name = 'kestrel', [int]$Seconds = 150, [int[]]$Shots = @(60, 120, 150), [switch]$KeepRunning)
$Root = Split-Path -Parent $PSScriptRoot
$Kes = "$Root\References\Yugendren_Kestrel"
if (Get-Process kyty_emulator -ErrorAction SilentlyContinue) { throw 'kyty_emulator already running' }
Start-Process -FilePath powershell.exe -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "$Kes\kestrel.ps1" -WorkingDirectory $Kes -WindowStyle Minimized | Out-Null
$p = $null
for ($i = 0; $i -lt 60 -and -not $p; $i++) { Start-Sleep -Seconds 1; $p = Get-Process kyty_emulator -ErrorAction SilentlyContinue | Select-Object -First 1 }
if (-not $p) { throw 'kyty_emulator did not start' }
. "$PSScriptRoot\WindowShot.ps1"
$rows = @()
for ($t = 1; $t -le $Seconds; $t++) {
    Start-Sleep -Seconds 1
    $p.Refresh()
    if ($p.HasExited) { "t=$t EXITED code=$($p.ExitCode)"; break }
    $title = $p.MainWindowTitle
    $fps = if ($title -match '([0-9]+(\.[0-9]+)?)\s*fps' -or $title -match 'FPS[: ]+([0-9]+(\.[0-9]+)?)') { [double]$Matches[1] } else { $null }
    $rows += [pscustomobject]@{ t = $t; fps = $fps; title = $title }
    if ($Shots -contains $t -and $p.MainWindowHandle -ne 0) {
        Save-WindowShot $p.MainWindowHandle "$Root\Logs\${Name}_$t.png" | Out-Null
        "t=$t title='$title'"
    }
}
$rows | Export-Csv "$Root\Logs\$Name-fps.csv" -NoTypeInformation
if (-not $KeepRunning -and -not $p.HasExited) { $p.CloseMainWindow() | Out-Null; if (-not $p.WaitForExit(15000)) { Stop-Process -Id $p.Id -Force } }
"last titles: " + (($rows | Select-Object -Last 3 | ForEach-Object title) -join ' | ')
