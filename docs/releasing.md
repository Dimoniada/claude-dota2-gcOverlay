# Releasing a new version

The only official download is **GitHub Releases of https://github.com/Dimoniada/claude-dota2-gcOverlay**. GitHub
Actions builds every installer from the public code (`.github/workflows/build.yml`). v1.0 is unsigned; code signing
with the Certum certificate comes in a 1.x update (see the end of this page).

## Once

1. Create the public repository `Dimoniada/claude-dota2-gcOverlay` and push the `main` branch.
2. In the repository: **Settings → General → Releases → Enable release immutability**. Published files and tags then
   cannot be changed, and GitHub signs a proof of each release.

## Each release

1. Set the version (two numbers) in `Directory.Build.props`, `<AppVersion>`, e.g. `1.1`. Commit and push to `main`.
   The **Build installer** workflow runs all tests and builds `gcOverlay-Setup-<version>.exe`; it is under the run's
   **Artifacts**, and the run's summary shows its SHA-256.
2. Tag that commit and push the tag:

   ```powershell
   git tag v1.1
   ```

   ```powershell
   git push origin v1.1
   ```

   The workflow builds again and creates a **draft** release with the installer and its SHA-256 in the notes. It stops
   if the tag doesn't match `<AppVersion>`.
3. On GitHub → **Releases**, open the draft, check it, and click **Publish release**.

Anyone can check a download with the GitHub CLI:

```powershell
gh release verify-asset v1.0 .\gcOverlay-Setup-1.0.exe --repo Dimoniada/claude-dota2-gcOverlay
```

## Building on this PC (testing)

```powershell
powershell -ExecutionPolicy Bypass -File build\build-release.ps1
```

It runs the tests and writes `artifacts\installer\gcOverlay-Setup-<version>.exe`, the same as the workflow.

## Code signing (planned for 1.x)

One Certum certificate signs every file: `gcOverlay.exe`, the installer and the uninstaller. `build-release.ps1`
already signs when given the certificate: connect SimplySign Desktop (code from the phone app), find the thumbprint
and pass it.

```powershell
Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Format-List Subject, Thumbprint
```

```powershell
powershell -ExecutionPolicy Bypass -File build\build-release.ps1 -CertThumbprint <thumbprint>
```

Decided (2026-12-21): signing happens on this PC, never on GitHub (option A). The steps come with the first signed release; see `docs/superpowers/plans/2026-12-21-plan-4-signed-releases.md`.
A signed file shows "Open Source Developer, …" under right-click → Properties → Digital Signatures.
