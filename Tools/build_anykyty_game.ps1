<#
.SYNOPSIS
  Convert Astro's Playroom with AnyKyty (Build\anykyty from Tools\build_anykyty.ps1) into
  Output\anykyty\AstroPlayroom.exe, applying Source\patches\PPSA01325.toml.
  Reuses the unwrapped and prepared ELF files in Build\elf-input made by Tools\build.ps1
  (eboot.elf with the file-backed text tail, sce_module\*.prx). The dump is only read.
#>
param([switch]$NoToIntel)
$ErrorActionPreference = 'Continue'
$Root = Split-Path -Parent $PSScriptRoot
$B = "$Root\Build\anykyty"
$In = "$Root\Build\elf-input"
$Out = "$Root\Output\anykyty"
$Cfg = Get-Content "$Root\astro.paths.json" -Raw | ConvertFrom-Json
if (Test-Path "$Root\astro.paths.local.json") {
    $local = Get-Content "$Root\astro.paths.local.json" -Raw | ConvertFrom-Json
    foreach ($prop in $local.PSObject.Properties) { $Cfg | Add-Member -NotePropertyName $prop.Name -NotePropertyValue $prop.Value -Force }
}
$Dump = $Cfg.dumpDir -replace '/', '\'
if (-not (Test-Path "$In\eboot.elf")) { throw "Build\elf-input\eboot.elf missing: run Tools\build.ps1 once (it unwraps and prepares the ELF)." }
$env:PATH = "$Root\Tools\toolchains\winlibs\mingw64\bin;$env:PATH"
New-Item -ItemType Directory -Force "$Out\libs" | Out-Null

$rl = @('--windows', '--registry', '--patches', "$Root\Source\patches\PPSA01325.toml")
if (-not $NoToIntel) { $rl += '--to-intel' }
& "$B\core\relinker\relinker.exe" @rl "$In\eboot.elf" "$Out\AstroPlayroom.exe" *>&1 | Tee-Object "$Root\Logs\relink_anykyty.log" | Select-Object -Last 15
"relink exit=$LASTEXITCODE"
if ($LASTEXITCODE -ne 0) { return }

Copy-Item "$B\core\libs\libs\*.prx" "$Out\libs\" -Force
Get-ChildItem "$B\core\libs\libs\*.dll" -ErrorAction SilentlyContinue | Copy-Item -Destination "$Out\libs\" -Force
foreach ($d in 'libgcc_s_seh-1.dll', 'libstdc++-6.dll', 'libwinpthread-1.dll') { Copy-Item "$Root\Tools\toolchains\winlibs\mingw64\bin\$d" "$Out\libs\" -Force }

# app0: small files copied, large data directories as junctions to the read-only dump.
$App0 = "$Out\app0"
New-Item -ItemType Directory -Force $App0 | Out-Null
Copy-Item "$Dump\eboot.bin" "$App0\" -Force
Copy-Item "$Dump\sce_sys" "$App0\" -Recurse -Force
Get-ChildItem $Dump -Directory | Where-Object { $_.Name -notin 'sce_sys', 'sce_module' } | ForEach-Object {
    if (-not (Test-Path "$App0\$($_.Name)")) { New-Item -ItemType Junction -Path "$App0\$($_.Name)" -Target $_.FullName | Out-Null }
}
Get-ChildItem $Dump -File | Where-Object { $_.Name -ne 'eboot.bin' -and $_.Length -lt 64MB } | ForEach-Object { Copy-Item $_.FullName "$App0\" -Force }
# System-font substitutes (Noto, SIL OFL) prepared for the AnyPS5 build.
if ((Test-Path "$Root\Output\anyps5-fonts") -and -not (Test-Path "$Out\anyps5-fonts")) { Copy-Item "$Root\Output\anyps5-fonts" "$Out\" -Recurse }
"Done: $Out\AstroPlayroom.exe"
