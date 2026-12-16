# Builds dist\QuackLightSetup.exe: one small file that is both the installer wizard and the tray tool.
# It runs on the .NET Framework 4.8 that is part of Windows 10 (1903 and later) and Windows 11.
# The firmware image in build\ is embedded, so build that first (tools/wsl-build-qmk.sh nordic, inside WSL).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$firmware = Join-Path $root 'build\ducky_one3_rgb_nordic.bin'
if (-not (Test-Path $firmware)) { throw "Firmware image not found: $firmware" }

$stage = Join-Path $root 'app\QuackLight\bin\Release\net48'
dotnet build (Join-Path $root 'app\QuackLight\QuackLight.csproj') -c Release -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'build failed' }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$setup = Join-Path $dist 'QuackLightSetup.exe'
Copy-Item (Join-Path $stage 'QuackLight.exe') $setup -Force

$exe = Get-Item $setup
"{0}  {1:N0} KB" -f $exe.FullName, ($exe.Length / 1KB)
"SHA-256  " + (Get-FileHash $setup -Algorithm SHA256).Hash.ToLower()
"firmware " + (Get-FileHash $firmware -Algorithm SHA256).Hash.ToLower()
