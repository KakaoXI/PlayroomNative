<#
.SYNOPSIS
  Build Kestrel (Kyty fork, GPL-2.0) from References\Yugendren_Kestrel with portable LLVM clang-cl.
  Used to measure Kestrel on the same CPU Plaza scene before committing to the hybrid architecture.
#>
$ErrorActionPreference = 'Continue'
$Root = Split-Path -Parent $PSScriptRoot
$Src = "$Root\References\Yugendren_Kestrel"
$B = "$Root\Build\kestrel"
$Llvm = Get-ChildItem "$Root\Tools\toolchains\llvm" -Directory | Select-Object -First 1
# Official Khronos glslang 16.6.0 (sha256 82bf434e...8d9b); AnyPS5's own glslangValidator lacks the optimizer (-Os).
$Glslang = "$Root\Tools\toolchains\glslang\bin\glslang.exe"
$Vcvars = "$(& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -property installationPath)\VC\Auxiliary\Build\vcvars64.bat"
if (-not (Test-Path $Vcvars)) { throw "vcvars64.bat missing: install the VS workload 'Desktop development with C++' (+ 'C++ Clang tools for Windows')" }

# Import the MSVC x64 environment (headers, libs, Windows SDK) into this PowerShell session.
$envCmd = "$Root\Cache\vcvars-env.cmd"
New-Item -ItemType Directory -Force "$Root\Cache" | Out-Null
Set-Content -Path $envCmd -Encoding ASCII -Value "@call `"$Vcvars`" >nul 2>&1`r`n@set"
& cmd.exe /d /c $envCmd | ForEach-Object { if ($_ -match '^([^=]+)=(.*)$') { Set-Item "env:$($Matches[1])" $Matches[2] } }
if (-not $env:VCToolsInstallDir) { throw 'MSVC environment (vcvars64) did not load' }
"MSVC: $env:VCToolsInstallDir"
$CMakeBin = (& python -c "import cmake;print(cmake.CMAKE_BIN_DIR)")
$VsClang = "$env:VCINSTALLDIR\Tools\Llvm\x64\bin"
# Prefer the portable LLVM: VS 17.6 ships clang 15, which lacks C++20 parenthesized aggregate init (Kestrel common/file.cpp).
$ClangBin = if ($Llvm) { "$($Llvm.FullName)\bin" } elseif ($env:VCINSTALLDIR -and (Test-Path "$VsClang\clang-cl.exe")) { $VsClang } else { throw 'no clang-cl found' }
$env:PATH = "$ClangBin;$CMakeBin;$env:PATH"
"clang-cl: " + ((& clang-cl --version) | Select-Object -First 1)

# Apply the project's Kestrel source patches (idempotent: skipped when already applied).
foreach ($p in Get-ChildItem "$Root\Source\kestrel-patches\*.patch" -ErrorAction SilentlyContinue | Sort-Object Name) {
    & git -C $Src apply --reverse --check --ignore-whitespace $p.FullName 2>$null
    if ($LASTEXITCODE -eq 0) { "patch already applied: $($p.Name)"; continue }
    & git -C $Src apply --ignore-whitespace $p.FullName
    if ($LASTEXITCODE -ne 0) { throw "Kestrel patch failed: $($p.Name)" }
    # Commit locally: Kestrel disables its Vulkan pipeline cache for "-dirty" builds, which causes long
    # shader/pipeline stalls on every launch. The commit stays in the local clone (never pushed).
    & git -C $Src -c user.name=PlayroomNative -c user.email=build@localhost commit -qam "PlayroomNative: $($p.BaseName)"
    "patch applied and committed locally: $($p.Name)"
}

$log = "$Root\Logs\kestrel_build.log"
"== configure $(Get-Date)" | Out-File $log -Encoding utf8
cmake -S $Src -B $B -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=clang-cl -DCMAKE_CXX_COMPILER=clang-cl `
    -DKYTY_BUILD_LAUNCHER=OFF -DKYTY_TRACY=OFF "-DKYTY_GLSLANG_VALIDATOR=$Glslang" *>> $log
"configure exit=$LASTEXITCODE"
if ($LASTEXITCODE -ne 0) { Get-Content $log | Select-String -Pattern 'error|Error' | Select-Object -First 10; return }
"== build $(Get-Date)" | Out-File $log -Append -Encoding utf8
cmake --build $B --target kyty_emulator --parallel 20 *>> $log
"build exit=$LASTEXITCODE"
if ($LASTEXITCODE -ne 0) { Get-Content $log | Select-String -Pattern 'error' | Select-Object -First 10; return }
cmake --install $B --prefix "$B\install" *>> $log
"install exit=$LASTEXITCODE"
# Add the project's PPSA01325 patches to Kestrel's installed patch file (Kestrel's --game-patch expects JSON cheats).
$pf = "$B\install\patches\PPSA01325.xml"
$own = Get-Content "$Root\Source\kestrel\PPSA01325-assert.xml" -Raw
$cur = Get-Content $pf -Raw
foreach ($m in [regex]::Matches($own, '(?s)<Metadata .*?</Metadata>')) {
    $name = [regex]::Match($m.Value, 'Name="([^"]+)"').Groups[1].Value
    if ($cur -notmatch [regex]::Escape("Name=`"$name`"")) { $cur = $cur -replace '</Patch>', "  $($m.Value)`n</Patch>"; "project patch added to Kestrel patches: $name" }
}
Set-Content $pf $cur -Encoding UTF8
$Cfg = Get-Content "$Root\astro.paths.json" -Raw | ConvertFrom-Json
if (Test-Path "$Root\astro.paths.local.json") {
    $local = Get-Content "$Root\astro.paths.local.json" -Raw | ConvertFrom-Json
    foreach ($prop in $local.PSObject.Properties) { $Cfg | Add-Member -NotePropertyName $prop.Name -NotePropertyValue $prop.Value -Force }
}
$ini = (Get-Content "$Root\Source\kestrel\kestrel.local.ini.template" -Raw).Replace('{ROOT}', $Root).Replace('{DUMP}', ($Cfg.dumpDir -replace '/', '\'))
Set-Content "$Src\kestrel.local.ini" $ini -Encoding UTF8
'kestrel.local.ini rendered from template'
Get-ChildItem "$B\install" -Recurse -Filter '*.exe' | Select-Object -First 5 | ForEach-Object FullName
