# Releasing a new version

The only official download is **GitHub Releases of https://github.com/Dimoniada/claude-dota2-gcOverlay**. GitHub
Actions builds and tests every version from the public code (`.github/workflows/build.yml`). From 1.5 the installer,
the app and the uninstaller are signed with the owner's Certum certificate, on the owner's PC (see the end of this page).

## Once

1. Create the public repository `Dimoniada/claude-dota2-gcOverlay` and push the `main` branch.
2. In the repository: **Settings → General → Releases → Enable release immutability**. Published files and tags then
   cannot be changed, and GitHub signs a proof of each release.

## Each release

1. Set the version (two numbers) in `Directory.Build.props`, `<AppVersion>`, e.g. `1.6`. Commit and push to `main`.
   The **Build installer** workflow runs all tests and keeps the app folder (`gcOverlay-app-<version>`) and an
   UNSIGNED test installer under the run's **Artifacts**.
2. Tag that commit and push the tag:

   ```powershell
   git tag v1.1
   ```

   ```powershell
   git push origin v1.1
   ```

   The workflow builds again and creates a **draft** release **without an installer**. It stops if the tag doesn't
   match `<AppVersion>`.
3. On this PC, log in to SimplySign Desktop, wait for that workflow run to finish, then sign and upload:

   ```powershell
   powershell -ExecutionPolicy Bypass -File build\sign-remote.ps1 -Tag v1.6
   ```

   It downloads GitHub's tested app folder for that tag, signs `gcOverlay.exe`, builds the installer from it here
   (Inno Setup signs the installer and the uninstaller), uploads it to the draft, checks that GitHub's SHA-256 matches
   and writes it into the notes.
4. On GitHub → **Releases**, open the draft, add the notes in the format below, check it, and click **Publish release**
   (or run the script again with `-Publish`, which asks before publishing). A published release is locked.

## Release notes format (owner, 2026-12-21)

Every release opens with the changes, section by section, in this order, with a line between sections
(each section heading starts with its icon: ✨ New Features, 🐛 Bug Fixes, 🔧 Other Improvements; owner, 2026-12-22)
(like flameshot's releases). Leave out a section that has nothing in it. Each item is one bullet: a short bold
summary in plain words, then one sentence on what the user notices. The workflow's download block (installer
name, SHA-256, SmartScreen note) stays at the end, after the last line.

```markdown
## What's Changed

### ✨ New Features
- **Short summary.** What the user notices.

---

### 🐛 Bug Fixes
- **Short summary.** What was wrong and how it behaves now.

---

### 🔧 Other Improvements
- **Short summary.** Layout, wording, speed, translations.

---

**Updating:** with Autoupdate on, earlier versions install this one by themselves when you're not in a match.

<download block written by the workflow>
```


Anyone can check a download with the GitHub CLI:

```powershell
gh release verify-asset v1.0 .\gcOverlay-Setup-1.0.exe --repo Dimoniada/claude-dota2-gcOverlay
```

## Building on this PC (testing)

```powershell
powershell -ExecutionPolicy Bypass -File build\build-release.ps1
```

It runs the tests and writes `artifacts\installer\gcOverlay-Setup-<version>.exe`, the same as the workflow.

## Code signing

One Certum certificate ("Open Source Developer Vladyslav Dubov", valid until 2027-12-22) signs every file:
`gcOverlay.exe`, the installer and the uninstaller. The key stays in Certum's cloud; it is reachable only while
SimplySign Desktop is logged in (code from the phone app). Signing happens on this PC, never on GitHub
(decided 2026-12-21). The scripts find the certificate by its name and check every signature and timestamp:

- `build\sign-remote.ps1 -Tag v<version>`: signs GitHub's build of a tag and uploads it to the draft (step 3 above).
  `-AppFolder <folder> -NoUpload` signs and packs a local app folder and uploads nothing, to check the script.
- `build\sign-local.ps1`: builds, tests and signs everything from this PC's code, for testing a signed build.
  `-DryRun` only checks that the certificate and tools are ready.

A signed file shows "Open Source Developer Vladyslav Dubov" under right-click → Properties → Digital Signatures.
Renew the certificate at Certum before it expires; the scripts warn 30 days ahead.
