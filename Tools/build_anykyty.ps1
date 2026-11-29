<#
.SYNOPSIS
  Fetch (optionally) and build AnyKyty: the AnyPS5 relinker and system libraries with the Kyty GPU core
  (https://github.com/simnJS/AnyPS5, branch AnyKyty, GPL-2.0), pinned to the commit below.

.DESCRIPTION
  -Setup              clone the pinned AnyKyty commit with its submodules into References\simnJS_AnyKyty
  -DownloadToolchain  download WinLibs GCC 15.2.0 UCRT r7 and LLVM 21.1.8 (the versions AnyKyty's CI uses)
                      into Tools\toolchains, verifying the SHA-256 digests below
  The FFmpeg static libraries that AnyKyty's build expects (KytyPS5/ext-ffmpeg-core release 9ac4cfd195f1,
  built by its GitHub Actions) are downloaded once and verified before configuring.
  Output: Build\anykyty\core\relinker\relinker.exe and Build\anykyty\core\libs\libs\*.prx
#>
param([int]$Jobs = [Environment]::ProcessorCount, [switch]$Setup, [switch]$DownloadToolchain, [switch]$Clean)
$ErrorActionPreference = 'Continue'
$Root = Split-Path -Parent $PSScriptRoot

$AnyKytyUrl = 'https://github.com/simnJS/AnyPS5.git'
$AnyKytyCommit = '2b1505e40844cffa9227dfed2f42317069fa1ee6'   # branch AnyKyty, 2026-11-29
$WinLibsUrl = 'https://github.com/brechtsanders/winlibs_mingw/releases/download/15.2.0posix-14.0.0-ucrt-r7/winlibs-x86_64-posix-seh-gcc-15.2.0-mingw-w64ucrt-14.0.0-r7.zip'
$WinLibsSha = 'cb2fbad6162540cdf5e1facdce08d4dac359e8cf64f7f696a99274291763b815'
$LlvmUrl = 'https://github.com/llvm/llvm-project/releases/download/llvmorg-21.1.8/clang+llvm-21.1.8-x86_64-pc-windows-msvc.tar.xz'
$LlvmSha = '749d22f565fcd5718dbed06512572d0e5353b502c03fe1f7f17ee8b8aca21a47'
$FfmpegUrl = 'https://github.com/KytyPS5/ext-ffmpeg-core/releases/download/9ac4cfd195f1/ffmpeg-mingw-x64.zip'
$FfmpegSha = 'e4be9938b321da5f53e248d8ae947c984390e09d0f59fb6855644a972126e26b'

$Src = "$Root\References\simnJS_AnyKyty"
$B = "$Root\Build\anykyty"
$TC = "$Root\Tools\toolchains"

function Get-Verified([string]$Url, [string]$Path, [string]$Sha) {
    if (-not (Test-Path $Path)) {
        New-Item -ItemType Directory -Force (Split-Path $Path) | Out-Null
        & curl.exe -sSfL --retry 3 -o $Path $Url
        if ($LASTEXITCODE -ne 0) { throw "download failed: $Url" }
    }
    $h = (Get-FileHash $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($h -ne $Sha) { Remove-Item $Path -Force; throw "SHA-256 mismatch for $Path (got $h)" }
    "verified: $(Split-Path $Path -Leaf)"
}

if ($Setup -and -not (Test-Path "$Src\.git")) {
    & git init -q $Src
    & git -C $Src remote add origin $AnyKytyUrl
    & git -C $Src fetch -q --depth 1 origin $AnyKytyCommit
    & git -C $Src checkout -q FETCH_HEAD
    & git -C $Src submodule update --init --recursive --depth 1 --jobs 8
}
if (-not (Test-Path "$Src\CMakeLists.txt")) { throw "AnyKyty source missing: run with -Setup" }
$head = (& git -C $Src rev-parse HEAD)
if ($head -ne $AnyKytyCommit) { Write-Warning "AnyKyty checkout is $head, the tested commit is $AnyKytyCommit" }

# Project changes to AnyKyty (Source\anykyty-patches\*.patch). The files they touch are reset to the pinned commit and
# the whole series is applied again in order, so later patches may build on earlier ones. Files no patch touches are
# left alone; an unchanged series rewrites identical content, which only rebuilds those files.
$patches = @(Get-ChildItem "$Root\Source\anykyty-patches\*.patch" -ErrorAction SilentlyContinue | Sort-Object Name)
if ($patches.Count) {
    # @(): with a single file the result must stay an array, or splatting it passes one argument per character.
    $touched = @($patches | ForEach-Object { Select-String -Path $_.FullName -Pattern '^\+\+\+ b/(.+)$' | ForEach-Object { $_.Matches[0].Groups[1].Value.Trim() } } | Sort-Object -Unique)
    $before = @{}; foreach ($t in $touched) { if (Test-Path "$Src\$t") { $before[$t] = (Get-FileHash "$Src\$t").Hash } }
    & git -C $Src checkout -q HEAD @touched   # no '--': PowerShell 5.1 drops it when calling native programs
    if ($LASTEXITCODE -ne 0) { throw 'cannot reset the files touched by the AnyKyty patches' }
    foreach ($patch in $patches) {
        & git -C $Src apply --ignore-whitespace $patch.FullName
        if ($LASTEXITCODE -ne 0) { throw "AnyKyty patch failed: $($patch.Name)" }
        "patch applied: $($patch.Name)"
    }
    # Keep the timestamps of files whose content did not change, so an unchanged series does not trigger a rebuild.
    foreach ($t in $touched) { if ($before[$t] -and (Get-FileHash "$Src\$t").Hash -ne $before[$t]) { "changed: $t" } }
}

if ($DownloadToolchain) {
    $dl = "$TC\dl"
    # Toolchains that are already extracted are kept: nothing is downloaded again.
    if (-not (Test-Path "$TC\winlibs\mingw64\bin\gcc.exe")) {
        Get-Verified $WinLibsUrl "$dl\winlibs-15.2.0-r7.zip" $WinLibsSha
        Expand-Archive "$dl\winlibs-15.2.0-r7.zip" "$TC\winlibs" -Force
    }
    if (-not (Get-ChildItem "$TC\llvm" -Directory -ErrorAction SilentlyContinue)) {
        Get-Verified $LlvmUrl "$dl\clang+llvm-21.1.8.tar.xz" $LlvmSha
        New-Item -ItemType Directory -Force "$TC\llvm" | Out-Null
        & tar.exe -xf "$dl\clang+llvm-21.1.8.tar.xz" -C "$TC\llvm"
    }
}
$WinLibs = "$TC\winlibs\mingw64\bin"
$LlvmDir = Get-ChildItem "$TC\llvm" -Directory -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -First 1
if (-not (Test-Path "$WinLibs\gcc.exe") -or -not $LlvmDir) { throw "toolchain missing in Tools\toolchains: run with -DownloadToolchain" }

$CMakeBin = (& python -c "import cmake;print(cmake.CMAKE_BIN_DIR)")
$NinjaBin = (& python -c "import ninja,os;print(os.path.join(os.path.dirname(ninja.__file__),'data','bin'))")
if (-not $CMakeBin -or -not $NinjaBin) { throw 'CMake/Ninja missing: python -m pip install cmake ninja' }
$Python = (& python -c "import sys;print(sys.executable)") -replace '\\', '/'
$env:PATH = "$WinLibs;$($LlvmDir.FullName)\bin;$CMakeBin;$NinjaBin;$env:PATH"
"gcc:   " + ((& gcc --version) | Select-Object -First 1)
"clang: " + ((& clang --version) | Select-Object -First 1)

if ($Clean -and (Test-Path $B)) { Remove-Item -Recurse -Force $B }
Get-Verified $FfmpegUrl "$B\externals\9ac4cfd195f1-ffmpeg-mingw-x64.zip" $FfmpegSha

New-Item -ItemType Directory -Force "$Root\Logs" | Out-Null
$log = "$Root\Logs\anykyty_build.log"
& cmd.exe /d /c "cmake -S `"$Src`" -B `"$B`" -G Ninja -DCMAKE_BUILD_TYPE=Release -DBUILD_TESTING=OFF -DCMAKE_C_COMPILER=gcc -DCMAKE_CXX_COMPILER=g++ -DANYPS5_KYTY_JOBS=$Jobs -DPython3_EXECUTABLE=`"$Python`" > `"$log`" 2>&1"
"configure exit=$LASTEXITCODE"
if ($LASTEXITCODE -ne 0) { Get-Content $log | Select-String -Pattern 'error|Error' | Select-Object -Last 15 | ForEach-Object Line; exit 1 }
& cmd.exe /d /c "cmake --build `"$B`" --target kyty_gpu libs relinker --parallel $Jobs >> `"$log`" 2>&1"
"build exit=$LASTEXITCODE"
if ($LASTEXITCODE -ne 0) { Get-Content $log | Select-String -Pattern 'error:|FAILED' | Select-Object -First 15 | ForEach-Object Line; exit 1 }
"relinker: $B\core\relinker\relinker.exe"
