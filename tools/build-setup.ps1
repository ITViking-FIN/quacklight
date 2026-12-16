# Builds dist\QuackLightSetup.exe: one self-contained file that is both the installer wizard and the tray tool.
# It needs no .NET on the target PC. The firmware image in build\ is embedded, so build that first
# (tools/wsl-build-qmk.sh nordic, inside WSL).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$firmware = Join-Path $root 'build\ducky_one3_rgb_nordic.bin'
if (-not (Test-Path $firmware)) { throw "Firmware image not found: $firmware" }

$stage = Join-Path $root 'app\QuackLight\bin\setup'
dotnet publish (Join-Path $root 'app\QuackLight\QuackLight.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -o $stage -v q
if ($LASTEXITCODE -ne 0) { throw 'publish failed' }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$setup = Join-Path $dist 'QuackLightSetup.exe'
Copy-Item (Join-Path $stage 'QuackLight.exe') $setup -Force

$exe = Get-Item $setup
"{0}  {1:N1} MB" -f $exe.FullName, ($exe.Length / 1MB)
"SHA-256  " + (Get-FileHash $setup -Algorithm SHA256).Hash.ToLower()
"firmware " + (Get-FileHash $firmware -Algorithm SHA256).Hash.ToLower()
