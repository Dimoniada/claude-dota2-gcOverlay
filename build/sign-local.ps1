# Builds and signs the installer and the app on this PC with the owner's Certum certificate, then verifies both.
# Usage (from any folder, with SimplySign Desktop logged in):
#   powershell -ExecutionPolicy Bypass -File build\sign-local.ps1
#   powershell -ExecutionPolicy Bypass -File build\sign-local.ps1 -DryRun   # checks everything, builds nothing
# The certificate is found by its name, so no thumbprint has to be typed or stored in the repository.
param(
    [string]$Subject,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'signing.ps1')
if (-not $Subject) { $Subject = $DefaultSigningSubject }

$cert = Find-SigningCertificate $Subject
Write-Host "Certificate: $($cert.GetNameInfo('SimpleName', $false)), valid until $($cert.NotAfter.ToString('yyyy-MM-dd'))"
$dirty = @(git -C $root status --porcelain)
if ($dirty.Count -gt 0) { Write-Warning "There are $($dirty.Count) uncommitted changes; the signed build will include them." }
Write-Host "Commit: $(git -C $root log --oneline -1)"

if ($DryRun) {
    Write-Host 'Dry run: certificate and tools are ready; nothing was built or signed.'
    return
}

& powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build-release.ps1') -CertThumbprint $cert.Thumbprint
if ($LASTEXITCODE -ne 0) { throw 'The signed build failed; see the output above.' }

$version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.AppVersion | Where-Object { $_ } | Select-Object -First 1
foreach ($file in (Join-Path $root "artifacts\installer\gcOverlay-Setup-$version.exe"), (Join-Path $root 'artifacts\app\gcOverlay.exe')) {
    Assert-SignedBy $file $cert.Thumbprint
    Write-Host "  SHA-256 $((Get-FileHash $file -Algorithm SHA256).Hash)  $(Split-Path $file -Leaf)"
}
Write-Host "Signed installer: $(Join-Path $root "artifacts\installer\gcOverlay-Setup-$version.exe")"
