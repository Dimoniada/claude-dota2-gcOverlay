# Signs a release built by GitHub: downloads the tested app folder of tag v<version>, signs gcOverlay.exe, builds the
# installer from it here (Inno Setup signs the installer and the uninstaller), uploads it to the tag's draft release
# and fills in its SHA-256. The signing key never leaves Certum's cloud.
# Usage (with SimplySign Desktop logged in and the GitHub CLI signed in):
#   powershell -ExecutionPolicy Bypass -File build\sign-remote.ps1 -Tag v1.5
#   powershell -ExecutionPolicy Bypass -File build\sign-remote.ps1 -Tag v1.5 -Publish     # asks, then publishes
#   powershell -ExecutionPolicy Bypass -File build\sign-remote.ps1 -Tag v1.5 -AppFolder artifacts\app -NoUpload
#     (signs and packs a local app folder, uploads nothing: for checking this script)
param(
    [Parameter(Mandatory)][string]$Tag,
    [string]$Repo = 'Dimoniada/claude-dota2-gcOverlay',
    [string]$Subject,
    [string]$AppFolder,
    [switch]$NoUpload,
    [switch]$Publish,
    [string]$Iscc = 'C:\Program Files\Inno Setup 7\ISCC.exe'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'signing.ps1')
if (-not $Subject) { $Subject = $DefaultSigningSubject }
$product = 'Dota2 gcOverlay'
$placeholder = 'SHA-256: (filled in when the signed installer is uploaded)'

function Invoke-Gh {
    $output = & gh @args 2>&1
    if ($LASTEXITCODE -ne 0) { throw "gh $($args -join ' ') failed: $output" }
    $output
}

if ($Tag -notmatch '^v(\d+\.\d+)$') { throw "Tag must look like v1.5, got '$Tag'." }
$version = $Matches[1]
$installerName = "gcOverlay-Setup-$version.exe"

Write-Host '1/6 Checking the certificate and tools...'
$cert = Find-SigningCertificate $Subject
$signTool = Find-SignTool
if (-not (Test-Path $Iscc)) { throw "Inno Setup compiler not found at $Iscc." }
$needsGitHub = -not $NoUpload -or -not $AppFolder
if ($needsGitHub) { $null = Invoke-Gh auth status }

$work = Join-Path $root "artifacts\remote\$Tag"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force $work | Out-Null
$app = Join-Path $work 'app'

if ($AppFolder) {
    Write-Host "2/6 Using the local app folder $AppFolder..."
    Copy-Item (Resolve-Path $AppFolder) $app -Recurse
}
else {
    Write-Host "2/6 Finding GitHub's build of $Tag..."
    $commit = (Invoke-Gh api "repos/$Repo/commits/$Tag" --jq .sha | Select-Object -First 1).Trim()
    $runs = Invoke-Gh run list --repo $Repo --workflow build.yml --commit $commit --limit 20 --json 'databaseId,status,conclusion,headBranch' | ConvertFrom-Json
    $run = $runs | Where-Object { $_.headBranch -eq $Tag } | Select-Object -First 1
    if (-not $run) { throw "No GitHub build for $Tag (commit $commit) yet: push the tag and wait for the 'Build installer' run." }
    if ($run.status -ne 'completed') { throw "GitHub's build of $Tag is still $($run.status): wait for it to finish, then run this again." }
    if ($run.conclusion -ne 'success') { throw "GitHub's build of $Tag ended with '$($run.conclusion)': fix that first." }
    Write-Host "  downloading the app folder from build $($run.databaseId)..."
    $null = Invoke-Gh run download $run.databaseId --repo $Repo --name "gcOverlay-app-$version" --dir $app
}

$exe = Join-Path $app 'gcOverlay.exe'
foreach ($file in 'gcOverlay.exe', 'score-weights.json', 'Strings\en.json') {
    if (-not (Test-Path (Join-Path $app $file))) { throw "The app folder is missing $file." }
}
$exeVersion = (Get-Item $exe).VersionInfo.ProductVersion
if ($exeVersion -notmatch "^$([regex]::Escape($version))(\.|\+|$)") { throw "gcOverlay.exe is version '$exeVersion', not $version." }
if ((Get-AuthenticodeSignature $exe).Status -ne 'NotSigned') { throw 'gcOverlay.exe in that folder is already signed; expected an unsigned build.' }

Write-Host '3/6 Signing the app...'
Invoke-Sign $signTool $cert.Thumbprint $exe $product

Write-Host "4/6 Building and signing the installer for $version..."
$out = Join-Path $work 'installer'
& $Iscc "/DAppVersion=$version" "/DSOURCE_DIR=$app" '/DSIGN' (Get-InnoSignTool $signTool $cert.Thumbprint $product) "/O$out" (Join-Path $root 'installer\gcOverlay.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed.' }
$setup = Join-Path $out $installerName
Assert-SignedBy $setup $cert.Thumbprint
$hash = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "  $setup"
Write-Host "  SHA-256 $hash"

if ($NoUpload) {
    Write-Host '5/6 Upload skipped (-NoUpload). 6/6 Nothing published.'
    return
}

Write-Host "5/6 Uploading to the draft release $Tag..."
$release = Invoke-Gh release view $Tag --repo $Repo --json 'isDraft,body,assets' | ConvertFrom-Json
if (-not $release.isDraft) { throw "Release $Tag is already published (and locked): make a new version instead." }
$null = Invoke-Gh release upload $Tag $setup --repo $Repo --clobber
$digest = $null
foreach ($attempt in 1..10) {
    $asset = (Invoke-Gh release view $Tag --repo $Repo --json assets | ConvertFrom-Json).assets | Where-Object { $_.name -eq $installerName }
    $digest = $asset.digest
    if ($digest) { break }
    Start-Sleep -Seconds 2
}
if ($digest -ne "sha256:$hash") { throw "GitHub reports $digest for the uploaded installer, expected sha256:$hash." }
Write-Host "  GitHub's SHA-256 matches."
$notes = Join-Path $work 'notes.md'
$body = [string]$release.body
$body = if ($body.Contains($placeholder)) { $body.Replace($placeholder, "SHA-256: ``$hash``") } else { [regex]::Replace($body, 'SHA-256: `[0-9a-f]{64}`', "SHA-256: ``$hash``") }
[IO.File]::WriteAllText($notes, $body, (New-Object Text.UTF8Encoding $false))
$null = Invoke-Gh release edit $Tag --repo $Repo --notes-file $notes

if (-not $Publish) {
    Write-Host "6/6 The draft is ready: check it on GitHub, then publish it there (or run again with -Publish)."
    return
}
$answer = Read-Host "6/6 Publish $Tag now? It can't be changed afterwards (y/N)"
if ($answer -notmatch '^(y|yes)$') { Write-Host 'Not published; the draft stays as it is.'; return }
$null = Invoke-Gh release edit $Tag --repo $Repo --draft=false
Write-Host "Published: https://github.com/$Repo/releases/tag/$Tag"
