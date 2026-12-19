# Build the x64 MSI installer.
# Requires: .NET 8 SDK and WiX 7 (dotnet tool install --global wix).
# Usage (repository root):
#   powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -Version 1.0.0
param(
    [Parameter(Mandatory = $true)][string]$Version
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'build\publish-x64\LiquidWidget.exe'
$icon = Join-Path $root 'src\LiquidWidget\Assets\app.ico'
$output = Join-Path $root "build\Liquid Widget-$Version-windows-x64-installer.msi"

if (-not (Test-Path $exe)) { throw "Missing publish output: $exe" }
if (-not (Test-Path $icon)) { throw "Missing icon: $icon" }

$wix = Join-Path $env:USERPROFILE '.dotnet\tools\wix.exe'
if (-not (Test-Path $wix)) { $wix = 'wix' }

& $wix build (Join-Path $PSScriptRoot 'Package.wxs') `
    -d "ProductVersion=$Version" `
    -d "SourceExe=$exe" `
    -d "IconPath=$icon" `
    -o $output

if ($LASTEXITCODE -ne 0) { throw "WiX build failed with exit code $LASTEXITCODE" }
Write-Host "Installer: $output"