<#
.SYNOPSIS
  Build AnyKyty (simnJS/AnyPS5, branch AnyKyty: AnyPS5 relinker + system libraries + Kyty GPU core, GPL-2.0)
  from References\simnJS_AnyKyty with the project's WinLibs GCC 15.2.0 UCRT r7 and portable LLVM.
  Produces Build\anykyty\core\relinker\relinker.exe, the HLE libraries and kyty_gpu.
#>
param([int]$Jobs = 20, [switch]$Clean)
$ErrorActionPreference = 'Continue'
$Root = Split-Path -Parent $PSScriptRoot
$Src = "$Root\References\simnJS_AnyKyty"
$B = "$Root\Build\anykyty"
$WinLibs = "$Root\Tools\toolchains\winlibs\mingw64\bin"
$Llvm = (Get-ChildItem "$Root\Tools\toolchains\llvm" -Directory | Select-Object -First 1).FullName + '\bin'
$CMakeBin = (& python -c "import cmake;print(cmake.CMAKE_BIN_DIR)")
$NinjaBin = (& python -c "import ninja,os;print(os.path.dirname(ninja.__file__)+'\\data\\bin')")
$Python = (& python -c "import sys;print(sys.executable)")
$GitBin = "${env:ProgramFiles}\Git\cmd;${env:ProgramFiles}\Git\usr\bin"
$env:PATH = "$WinLibs;$Llvm;$CMakeBin;$NinjaBin;$GitBin;$env:PATH"
"gcc:   " + ((& gcc --version) | Select-Object -First 1)
"clang: " + ((& clang --version) | Select-Object -First 1)
if ($Clean -and (Test-Path $B)) { Remove-Item -Recurse -Force $B }
New-Item -ItemType Directory -Force "$Root\Logs" | Out-Null
$log = "$Root\Logs\anykyty_build.log"
$py = $Python -replace '\\', '/'
& cmd.exe /d /c "cmake -S `"$Src`" -B `"$B`" -G Ninja -DCMAKE_BUILD_TYPE=Release -DBUILD_TESTING=OFF -DCMAKE_C_COMPILER=gcc -DCMAKE_CXX_COMPILER=g++ -DANYPS5_KYTY_JOBS=$Jobs -DPython3_EXECUTABLE=`"$py`" > `"$log`" 2>&1"
"configure exit=$LASTEXITCODE"
if ($LASTEXITCODE -ne 0) { Get-Content $log | Select-String -Pattern 'error|Error' | Select-Object -Last 15 | ForEach-Object Line; return }
& cmd.exe /d /c "cmake --build `"$B`" --target kyty_gpu libs relinker --parallel $Jobs >> `"$log`" 2>&1"
"build exit=$LASTEXITCODE"
if ($LASTEXITCODE -ne 0) { Get-Content $log | Select-String -Pattern 'error:|FAILED' | Select-Object -First 15 | ForEach-Object Line; return }
Get-ChildItem $B -Recurse -Include relinker.exe, kyty_gpu*.prx, kyty_gpu*.dll -ErrorAction SilentlyContinue | Select-Object -First 5 | ForEach-Object FullName
