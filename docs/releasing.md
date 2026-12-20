# Releasing a new version

The only official download is **GitHub Releases of https://github.com/Dimoniada/gcOverlay**. Every published installer
is signed with the Certum certificate; an unsigned build is for testing only.

## Once

1. Create the public repository `Dimoniada/gcOverlay` and push the `main` branch.
2. In the repository: **Settings → General → Releases → Enable release immutability**. Published files and tags then
   cannot be changed, and GitHub signs a proof of each release.
3. Get the Certum Open Source Code Signing certificate in the cloud (SimplySign), install the SimplySign phone app and
   SimplySign Desktop on this PC.

## Each release

1. Set the version (two numbers) in `Directory.Build.props`, `<AppVersion>`, e.g. `1.1`. Commit.
2. Connect SimplySign Desktop (code from the phone app) and find the certificate's thumbprint:

   ```powershell
   Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Format-List Subject, Thumbprint
   ```

3. Build, sign and package:

   ```powershell
   powershell -ExecutionPolicy Bypass -File build\build-release.ps1 -CertThumbprint <thumbprint>
   ```

   The script stops if a test fails or a file is not signed. It prints the installer's SHA-256 at the end.
4. Tag the commit `v<version>` (e.g. `v1.1`) and push the tag.
5. On GitHub, draft a release for the tag, attach `artifacts\installer\gcOverlay-Setup-<version>.exe`, paste the
   SHA-256 into the notes, and publish. GitHub shows the same SHA-256 next to the file.

Anyone can check a download with the GitHub CLI:

```powershell
gh release verify-asset v1.0 .\gcOverlay-Setup-1.0.exe --repo Dimoniada/gcOverlay
```

or in File Explorer: right-click the installer → Properties → Digital Signatures shows "Open Source Developer, …".
