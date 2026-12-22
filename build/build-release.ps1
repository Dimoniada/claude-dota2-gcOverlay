# Builds the release installer: tests, self-contained single-file publish, code signing, then Inno Setup.
# Usage (from any folder):
#   powershell -ExecutionPolicy Bypass -File build\build-release.ps1 -CertThumbprint <SHA-1 of the Certum certificate>
# Log in to SimplySign Desktop first, so the certificate shows up in Windows' personal certificate store.
# Without -CertThumbprint the build is UNSIGNED (v1.0 ships unsigned; signing comes in a 1.x update).
param(
    [string]$CertThumbprint,
    [string]$Iscc = "C:\Program Files\Inno Setup 7\ISCC.exe",
    [string]$TimestampUrl = 'http://time.certum.pl'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$product = 'Dota2 gcOverlay'

. (Join-Path $PSScriptRoot 'signing.ps1')

Push-Location $root
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $sign = [bool]$CertThumbprint
    if ($sign) {
        $CertThumbprint = $CertThumbprint.Replace(' ', '').ToUpperInvariant()
        if (-not (Test-Path "Cert:\CurrentUser\My\$CertThumbprint")) {
            throw "Certificate $CertThumbprint is not in your personal certificate store. Is SimplySign Desktop connected?"
        }
        $signTool = Find-SignTool
    }
    else {
        Write-Warning 'No -CertThumbprint given: building an UNSIGNED installer, for testing only.'
    }

    Write-Host '1/5 Running tests...'
    dotnet test
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed; no installer was built.' }

    Write-Host '2/5 Publishing the app (win-x64, self-contained, single file)...'
    $app = Join-Path $root 'artifacts\app'
    if (Test-Path $app) { Remove-Item $app -Recurse -Force }
    dotnet publish src\GcOverlay.App -c Release -r win-x64 --self-contained `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $app
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

    # The copy-to-output files must sit next to the exe.
    foreach ($file in 'gcOverlay.exe', 'score-weights.json', 'Strings\en.json', 'support\support-link-ing.txt', 'support\support-link-wise.txt', 'support\support-qr-ing.jpg') {
        if (-not (Test-Path (Join-Path $app $file))) { throw "Published app is missing $file." }
    }

    $exe = Join-Path $app 'gcOverlay.exe'
    if ($sign) {
        Write-Host '3/5 Signing the app...'
        Invoke-Sign $signTool $CertThumbprint $exe $product $TimestampUrl
    }
    else {
        Write-Host '3/5 Signing skipped (unsigned test build).'
    }

    Write-Host '4/5 Reading the version...'
    $version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.AppVersion | Where-Object { $_ } | Select-Object -First 1
    if ($version -notmatch '^\d+\.\d+$') { throw "AppVersion '$version' must have two numbers, e.g. 1.0." }

    Write-Host "5/5 Building the installer for $version..."
    if (-not (Test-Path $Iscc)) { throw "Inno Setup compiler not found at $Iscc." }
    $isccArgs = @("/DAppVersion=$version")
    if ($sign) {
        # Inno Setup signs the installer and the uninstaller with this command; $q is a quote, $f the file.
        $isccArgs += '/DSIGN'
        $isccArgs += Get-InnoSignTool $signTool $CertThumbprint $product $TimestampUrl
    }
    & $Iscc @isccArgs (Join-Path $root 'installer\gcOverlay.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed.' }

    $setup = Join-Path $root "artifacts\installer\gcOverlay-Setup-$version.exe"
    if ($sign) { Assert-SignedBy $setup $CertThumbprint }
    Write-Host "Done: $setup"
    Write-Host "SHA-256: $((Get-FileHash $setup -Algorithm SHA256).Hash)"
    if (-not $sign) { Write-Warning 'This installer is UNSIGNED: Windows SmartScreen may warn when it runs.' }
}
finally {
    Pop-Location
}
