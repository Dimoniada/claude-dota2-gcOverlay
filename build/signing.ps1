# Signing helpers shared by build-release.ps1, sign-local.ps1 and sign-remote.ps1 (dot-source this file).

$DefaultSigningSubject = 'Open Source Developer Vladyslav Dubov'
$DefaultTimestampUrl = 'http://time.certum.pl'

function Find-SignTool {
    $kits = 'C:\Program Files (x86)\Windows Kits\10\bin'
    $found = Get-ChildItem $kits -Filter signtool.exe -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.Directory.Name -eq 'x64' } | Sort-Object FullName | Select-Object -Last 1
    if (-not $found) { throw "signtool.exe not found under $kits. Install the Windows SDK signing tools." }
    $found.FullName
}

# The one valid code-signing certificate with this name in the personal store (SimplySign Desktop puts it there).
function Find-SigningCertificate([string]$subject = $DefaultSigningSubject) {
    $found = @(Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object { $_.GetNameInfo('SimpleName', $false) -eq $subject -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) })
    if ($found.Count -eq 0) {
        $hint = if (Get-Process SimplySignDesktop -ErrorAction SilentlyContinue) { 'SimplySign Desktop is running, but not logged in or not connected.' } else { 'Start SimplySign Desktop and log in.' }
        throw "No valid code-signing certificate named '$subject' in your personal store. $hint"
    }
    if ($found.Count -gt 1) { throw "More than one certificate named '$subject'; pass the right one with -CertThumbprint." }
    $cert = $found[0]
    $daysLeft = [int]($cert.NotAfter - (Get-Date)).TotalDays
    if ($daysLeft -lt 30) { Write-Warning "The certificate expires in $daysLeft days: renew it at Certum." }
    $cert
}

function Invoke-Sign([string]$signTool, [string]$thumbprint, [string]$file, [string]$description, [string]$timestampUrl = $DefaultTimestampUrl) {
    & $signTool sign /sha1 $thumbprint /fd sha256 /tr $timestampUrl /td sha256 /d $description $file
    if ($LASTEXITCODE -ne 0) { throw "Signing $file failed." }
    Assert-SignedBy $file $thumbprint
}

# The Inno Setup /S option that signs the installer and the uninstaller; $q is a quote, $f the file.
function Get-InnoSignTool([string]$signTool, [string]$thumbprint, [string]$description, [string]$timestampUrl = $DefaultTimestampUrl) {
    "/Scertum=`$q$signTool`$q sign /sha1 $thumbprint /fd sha256 /tr $timestampUrl /td sha256 /d `$q$description`$q `$f"
}

# Fails unless the file carries a timestamped signature made with the given certificate; warns if Windows does not trust it.
function Assert-SignedBy([string]$file, [string]$thumbprint) {
    $signature = Get-AuthenticodeSignature $file
    if ($signature.SignerCertificate.Thumbprint -ne $thumbprint) { throw "$file is not signed with certificate $thumbprint." }
    if (-not $signature.TimeStamperCertificate) { throw "$file has no timestamp." }
    if ($signature.Status -ne 'Valid') { Write-Warning "$file is signed, but Windows reports '$($signature.Status)' (expected only with a test certificate)." }
    Write-Host "  signed: $(Split-Path $file -Leaf) by $($signature.SignerCertificate.GetNameInfo('SimpleName', $false)), timestamped by $($signature.TimeStamperCertificate.GetNameInfo('SimpleName', $false))"
}
