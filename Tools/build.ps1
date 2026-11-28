<#
.SYNOPSIS
  Build AnyPS5 (pinned) and relink the user's decrypted PPSA01325 dump into Output\AstroPlayroom.exe.
.DESCRIPTION
  Steps: toolchain check -> AnyPS5 checkout (pinned) -> configure/build -> unwrap fSELF -> relink -> runtime layout.
  The dump folder is only read. No decryption is performed: encrypted inputs are rejected by unwrap_self.py.
  Toolchain download happens only with -DownloadToolchain (requires user approval).
#>
param(
    [string]$Dump,
    [switch]$DownloadToolchain,
    [switch]$SkipBuild,
    [switch]$NoToIntel  # i7-13700K lacks AMD-only ops (e.g. SSE4a); --to-intel is on by default
)
# 'Continue': in Windows PowerShell 5.1 native stderr (git progress, compiler notes) would otherwise be fatal.
# Failures are detected through exit codes (Check) and explicit throws.
$ErrorActionPreference = 'Continue'
$Root = Split-Path -Parent $PSScriptRoot
$Cfg = Get-Content "$Root\astro.paths.json" -Raw | ConvertFrom-Json
if (Test-Path "$Root\astro.paths.local.json") {
    $local = Get-Content "$Root\astro.paths.local.json" -Raw | ConvertFrom-Json
    foreach ($prop in $local.PSObject.Properties) { $Cfg | Add-Member -NotePropertyName $prop.Name -NotePropertyValue $prop.Value -Force }
}
if (-not $Dump) { $Dump = $Cfg.dumpDir }

$AnyPS5Commit = '045b7d78131e1727c8f502fc0959b45d66154ca2'
$AnyPS5Src = "$Root\References\boykopovar_AnyPS5"
$TC = "$Root\Tools\toolchains"
$WinLibsUrl = 'https://github.com/brechtsanders/winlibs_mingw/releases/download/15.2.0posix-14.0.0-ucrt-r7/winlibs-x86_64-posix-seh-gcc-15.2.0-mingw-w64ucrt-14.0.0-r7.zip'
$B = "$Root\Build\anyps5"
$Out = "$Root\Output"

function Step($m) { Write-Host "== $m" -ForegroundColor Cyan }
function Check { if ($LASTEXITCODE -ne 0) { throw "failed with exit code $LASTEXITCODE" } }

# --- toolchain ---
$Gxx = "$TC\winlibs\mingw64\bin\g++.exe"
if (-not (Test-Path $Gxx)) {
    if (-not $DownloadToolchain) { throw "WinLibs GCC missing at $Gxx. Re-run with -DownloadToolchain after approval." }
    Step 'Downloading WinLibs GCC 15.2.0 UCRT'
    New-Item -ItemType Directory -Force "$TC\dl" | Out-Null
    curl.exe -sSfL -o "$TC\dl\winlibs.zip" $WinLibsUrl; Check
    (Get-FileHash "$TC\dl\winlibs.zip" -Algorithm SHA256).Hash | Out-File "$Root\Logs\winlibs_sha256.txt"
    Expand-Archive "$TC\dl\winlibs.zip" "$TC\winlibs" -Force
}
$CMakeBin = (& python -c "import cmake;print(cmake.CMAKE_BIN_DIR)" 2>$null)
if ($CMakeBin) { $env:PATH = "$CMakeBin;$env:PATH" }
if (-not (Get-Command cmake -ErrorAction SilentlyContinue)) { throw 'CMake >= 3.22 not found (pip install --user cmake).' }
$env:PATH = "$TC\winlibs\mingw64\bin;$env:PATH"
$env:SSL_CERT_FILE = (Join-Path (Split-Path (Split-Path (Get-Command git).Source)) 'mingw64\etc\ssl\certs\ca-bundle.crt')

# --- AnyPS5 source (pinned) ---
if (-not (Test-Path "$AnyPS5Src\.git")) {
    Step 'Cloning AnyPS5'
    git clone --no-checkout --filter=blob:none https://github.com/boykopovar/AnyPS5.git $AnyPS5Src; Check
}
if ((git -C $AnyPS5Src rev-parse HEAD) -ne $AnyPS5Commit) {
    git -C $AnyPS5Src fetch --depth 1 origin $AnyPS5Commit; Check
    git -C $AnyPS5Src checkout -B astroplayroom $AnyPS5Commit; Check
}
Get-ChildItem "$Root\Source\anyps5-patches" -Filter '*.patch' -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object {
    git -C $AnyPS5Src apply --reverse --check $_.FullName 2>$null
    if ($LASTEXITCODE -ne 0) { Step "Applying $($_.Name)"; git -C $AnyPS5Src apply $_.FullName; Check }
}
git -C $AnyPS5Src submodule update --init --recursive --depth 1 -j 8; Check

if (-not $SkipBuild) {
    Step 'Configuring AnyPS5'
    $py = (Get-Command python).Source -replace '\\', '/'
    cmake -S $AnyPS5Src -B $B -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=gcc -DCMAKE_CXX_COMPILER=g++ "-DPython3_EXECUTABLE=$py"; Check
    Step 'Building relinker, runtime and system libraries'
    cmake --build $B --parallel; Check
    cmake --build $B --target libs --parallel; Check
}

# --- relink ---
if (-not (Test-Path "$Dump\eboot.bin")) { throw "No eboot.bin in $Dump (decrypted dump required)." }
Step 'Validating dump'
python -I "$Root\Tools\check_dump.py" $Dump --inventory "$Root\Logs\inventory.csv"
$In = "$Root\Build\elf-input"
New-Item -ItemType Directory -Force "$In\sce_module", "$Out\libs" | Out-Null
Step 'Unwrapping fSELF containers (refuses encrypted inputs)'
python -I "$AnyPS5Src\tools\unwrap_self.py" "$Dump\eboot.bin" "$In\eboot.elf"; Check
Get-ChildItem "$Dump\sce_module" -Filter '*.prx' -ErrorAction SilentlyContinue | ForEach-Object {
    python -I "$AnyPS5Src\tools\unwrap_self.py" $_.FullName "$In\sce_module\$($_.Name)"; Check
}
Step 'Preparing eboot.elf for game patches (text tail made file-backed)'
python -I "$Root\Tools\prepare_eboot.py" "$In\eboot.elf"; Check
Step 'Relinking to Windows PE'
$rl = @('--windows', '--registry', '--patches', "$Root\Source\patches\PPSA01325.toml")
if (-not $NoToIntel) { $rl += '--to-intel' }
& "$B\core\relinker\relinker.exe" @rl "$In\eboot.elf" "$Out\AstroPlayroom.exe" *>&1 | Tee-Object "$Root\Logs\relink.log"; Check
Copy-Item "$B\core\libs\libs\*.prx", "$B\core\libs\libs\*.dll" "$Out\libs\" -Force
foreach ($d in 'libgcc_s_seh-1.dll', 'libstdc++-6.dll', 'libwinpthread-1.dll') { Copy-Item "$TC\winlibs\mingw64\bin\$d" "$Out\libs\" -Force }
Step 'Assembling app0 (small files copied, large data dirs as junctions to the read-only dump)'
$App0 = "$Out\app0"
New-Item -ItemType Directory -Force $App0 | Out-Null
Copy-Item "$Dump\eboot.bin" "$App0\" -Force
Copy-Item "$Dump\sce_sys" "$App0\" -Recurse -Force
Get-ChildItem $Dump -Directory | Where-Object { $_.Name -notin 'sce_sys', 'sce_module' } | ForEach-Object {
    if (-not (Test-Path "$App0\$($_.Name)")) { New-Item -ItemType Junction -Path "$App0\$($_.Name)" -Target $_.FullName | Out-Null }
}
Get-ChildItem $Dump -File | Where-Object { $_.Name -ne 'eboot.bin' -and $_.Length -lt 64MB } | ForEach-Object { Copy-Item $_.FullName "$App0\" -Force }
# AnyPS5 needs system-font substitutes (Noto, SIL OFL) in Output\anyps5-fonts; see PROGRESS.md.
# Launch with APS5_HOST_IMPORT_MIB=15000 (the default 12 GB budget stalls the GPU queue): see Tools\run.ps1.
un.ps1.
Step "Done: $Out\AstroPlayroom.exe"
