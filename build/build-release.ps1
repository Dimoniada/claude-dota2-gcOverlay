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

function Find-SignTool {
    $kits = 'C:\Program Files (x86)\Windows Kits\10\bin'
    $found = Get-ChildItem $kits -Filter signtool.exe -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.Directory.Name -eq 'x64' } | Sort-Object FullName | Select-Object -Last 1
    if (-not $found) { throw "signtool.exe not found under $kits. Install the Windows SDK signing tools." }
    $found.FullName
}

# Fails unless the file carries a signature made with the given certificate; warns if Windows does not trust it.
function Assert-SignedBy([string]$file, [string]$thumbprint) {
    $signature = Get-AuthenticodeSignature $file
    if ($signature.SignerCertificate.Thumbprint -ne $thumbprint) { throw "$file is not signed with certificate $thumbprint." }
    if (-not $signature.TimeStamperCertificate) { throw "$file has no timestamp." }
    if ($signature.Status -ne 'Valid') { Write-Warning "$file is signed, but Windows reports '$($signature.Status)' (expected only with a test certificate)." }
    Write-Host "  signed: $(Split-Path $file -Leaf) by $($signature.SignerCertificate.Subject)"
}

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
        & $signTool sign /sha1 $CertThumbprint /fd sha256 /tr $TimestampUrl /td sha256 /d $product $exe
        if ($LASTEXITCODE -ne 0) { throw 'Signing gcOverlay.exe failed.' }
        Assert-SignedBy $exe $CertThumbprint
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
        $isccArgs += "/Scertum=`$q$signTool`$q sign /sha1 $CertThumbprint /fd sha256 /tr $TimestampUrl /td sha256 /d `$q$product`$q `$f"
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
