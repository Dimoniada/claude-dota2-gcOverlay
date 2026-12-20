# Builds the release installer: tests, self-contained single-file publish, then Inno Setup.
# Usage (from any folder):  powershell -ExecutionPolicy Bypass -File build\build-release.ps1
param(
    [string]$Iscc = "C:\Program Files\Inno Setup 7\ISCC.exe"
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

    Write-Host '1/4 Running tests...'
    dotnet test
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed; no installer was built.' }

    Write-Host '2/4 Publishing the app (win-x64, self-contained, single file)...'
    $app = Join-Path $root 'artifacts\app'
    if (Test-Path $app) { Remove-Item $app -Recurse -Force }
    dotnet publish src\GcOverlay.App -c Release -r win-x64 --self-contained `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $app
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

    # The copy-to-output files must sit next to the exe.
    foreach ($file in 'GcOverlay.exe', 'score-weights.json', 'Strings\en.json', 'support\support-link-ing.txt', 'support\support-link-wise.txt', 'support\support-qr-ing.jpg') {
        if (-not (Test-Path (Join-Path $app $file))) { throw "Published app is missing $file." }
    }

    Write-Host '3/4 Reading the version...'
    $version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.AppVersion | Where-Object { $_ } | Select-Object -First 1
    if ($version -notmatch '^\d+\.\d+$') { throw "AppVersion '$version' must have two numbers, e.g. 1.0." }

    Write-Host "4/4 Building the installer for $version..."
    if (-not (Test-Path $Iscc)) { throw "Inno Setup compiler not found at $Iscc." }
    & $Iscc "/DAppVersion=$version" (Join-Path $root 'installer\gcOverlay.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed.' }

    $setup = Join-Path $root "artifacts\installer\gcOverlay-Setup-$version.exe"
    Write-Host "Done: $setup"
}
finally {
    Pop-Location
}
