# Builds and signs the installer and the app on this PC with the owner's Certum certificate, then verifies both.
# Usage (from any folder, with SimplySign Desktop logged in):
#   powershell -ExecutionPolicy Bypass -File build\sign-local.ps1
#   powershell -ExecutionPolicy Bypass -File build\sign-local.ps1 -DryRun   # checks everything, builds nothing
# The certificate is found by its name, so no thumbprint has to be typed or stored in the repository.
param(
    [string]$Subject = 'Open Source Developer Vladyslav Dubov',
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

function Find-Certificate([string]$name) {
    $found = @(Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object { $_.GetNameInfo('SimpleName', $false) -eq $name -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) })
    if ($found.Count -eq 0) {
        $simplySign = [bool](Get-Process SimplySignDesktop -ErrorAction SilentlyContinue)
        $hint = if ($simplySign) { 'SimplySign Desktop is running, but not logged in or not connected.' } else { 'Start SimplySign Desktop and log in.' }
        throw "No valid code-signing certificate named '$name' in your personal store. $hint"
    }
    if ($found.Count -gt 1) { throw "More than one certificate named '$name'; pass the right one to build-release.ps1 -CertThumbprint." }
    $found[0]
}

$cert = Find-Certificate $Subject
Write-Host "Certificate: $($cert.GetNameInfo('SimpleName', $false)), valid until $($cert.NotAfter.ToString('yyyy-MM-dd'))"
$daysLeft = [int]($cert.NotAfter - (Get-Date)).TotalDays
if ($daysLeft -lt 30) { Write-Warning "The certificate expires in $daysLeft days: renew it at Certum." }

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
$files = @((Join-Path $root "artifacts\installer\gcOverlay-Setup-$version.exe"), (Join-Path $root 'artifacts\app\gcOverlay.exe'))
foreach ($file in $files) {
    $signature = Get-AuthenticodeSignature $file
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $cert.Thumbprint -or -not $signature.TimeStamperCertificate) {
        throw "$file is not correctly signed: $($signature.Status) $($signature.StatusMessage)"
    }
    Write-Host ("OK  {0}  timestamped by {1}  SHA-256 {2}" -f (Split-Path $file -Leaf), $signature.TimeStamperCertificate.GetNameInfo('SimpleName', $false), (Get-FileHash $file -Algorithm SHA256).Hash)
}
Write-Host "Signed installer: $($files[0])"
