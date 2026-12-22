# Signed releases (option A) Implementation Plan


> **Superseded on 2026-12-22 (owner chose design A):** GitHub builds and tests the app folder; `build\sign-remote.ps1 -Tag v<version>` downloads it, signs it, builds and signs the installer on the owner's PC and uploads it to the draft. `build\sign-local.ps1` signs a local build. See docs/releasing.md. The tasks below are kept for history.
> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every release installer, app and uninstaller is signed with the owner's Certum certificate on the owner's PC, while GitHub keeps building, testing and drafting every release.

**Architecture:** GitHub Actions stays the gate: every push runs all tests; a pushed tag `v<version>` creates a draft release **without** an installer. On the owner's PC, one script verifies the working tree is the tagged commit, builds with `build-release.ps1 -CertThumbprint` (tests, sign `gcOverlay.exe`, Inno Setup signs installer and uninstaller), verifies every signature, uploads the installer to the draft and writes its SHA-256 into the notes. The owner reviews and publishes. The app itself starts requiring a valid signature from the same publisher before it installs an update, once it is signed itself.

**Tech Stack:** PowerShell 5.1, `signtool.exe` (Windows SDK), Inno Setup 7 `SignTool`, Certum SimplySign Desktop (cloud key, phone one-time codes), GitHub CLI `gh`, C# `WinVerifyTrust` P/Invoke in the App layer.

**Spec:** `docs/superpowers/specs/2026-12-20-dota-booster-overlay-design.md` (sections 6.8 updates, "Code signing"), owner decisions of 2026-12-21: Certum open-source cloud certificate, option A (sign on the owner's PC).

## Global Constraints

- The private key never leaves Certum's cloud. Never store, export or script the SimplySign login or the secret behind its phone codes; signing only happens while the owner is logged in to SimplySign Desktop.
- One certificate signs everything: `gcOverlay.exe`, `gcOverlay-Setup-<version>.exe` and the uninstaller.
- Every signature is SHA-256 and timestamped by `http://time.certum.pl`, so files stay valid after the certificate expires.
- Only free open-source software is signed with this certificate (Certum's condition).
- Releases stay immutable once published; until the signed installer is attached, the release stays a draft.
- The installer file name stays `gcOverlay-Setup-<version>.exe` (the app's update check looks for exactly that name and GitHub's SHA-256 digest of it).

## Review Focus

1. A draft published by mistake before the signed installer is attached must not break updates: the app must simply find no installer and keep the current version.
2. The script run on a commit other than the tag (dirty tree, other branch, local commits) must refuse to upload.
3. The installer is signed but `gcOverlay.exe` inside it is not (or the reverse): the script must catch it before upload.
4. An update installer signed by someone else, or unsigned, offered to a signed app must be refused even when its SHA-256 matches GitHub's digest.
5. The first signed version updating from unsigned 1.x versions must still work (they only check hash and immutability).

---

### Task 1: Tag builds a draft without an installer

**Files:**
- Modify: `.github/workflows/build.yml` (job `release`)

- [ ] Change the `release` job to create the draft with notes only: no installer file, title `gcOverlay v<version>`, notes saying "Signed installer: added on the owner's PC before publishing". The `build` job keeps uploading the unsigned installer as a run artifact (for testing only).
- [ ] Push to a test tag is NOT used for checking (tags are public). Check the YAML by reading it, and by the next real release.
- [ ] Commit: `ci: tag creates a draft release without an installer; the signed one is added on the owner's PC`

### Task 2: One script for the signed release

**Files:**
- Create: `build/release-signed.ps1`
- Modify: `build/build-release.ps1` only if a check below needs it

**Interface:** `release-signed.ps1 -Tag v<version> [-CertThumbprint <sha1>] [-DryRun] [-Publish]`

- [ ] Refuse unless: `git status --porcelain` is empty; `HEAD` equals the commit of `refs/tags/<Tag>`; the tag exists on `origin`; `<Tag>` is `v` + `<AppVersion>`.
- [ ] Find the certificate: `-CertThumbprint`, or the only code-signing certificate in `Cert:\CurrentUser\My` whose subject contains `Open Source Developer Vladyslav Dubov`. More than one or none: stop and say "log in to SimplySign Desktop" or "pass -CertThumbprint".
- [ ] Run `build-release.ps1 -CertThumbprint <sha1>` (all tests, sign the app, build and sign installer and uninstaller).
- [ ] Verify with `Get-AuthenticodeSignature`, for both the installer and `artifacts\app\gcOverlay.exe` (the exact file packed into it): `Status = Valid`, signer thumbprint = the certificate, timestamp present.
- [ ] `-DryRun`: stop here, print the SHA-256.
- [ ] Wait until the draft release `<Tag>` exists (`gh release view <Tag> --json isDraft`), refuse if it is already published.
- [ ] `gh release upload <Tag> <installer> --clobber`, then rewrite the notes' SHA-256 line and the SmartScreen line ("Signed by Vladyslav Dubov") with `gh release edit --notes-file`.
- [ ] `-Publish`: ask "Publish <Tag> now? (y/N)" and only then `gh release edit <Tag> --draft=false --latest`; afterwards `gh release verify <Tag>`.
- [ ] Commit: `build: release-signed.ps1 signs on this PC and attaches the installer to the draft`

### Task 3: Updates require the same publisher once the app is signed

**Files:**
- Create: `src/GcOverlay.Core/Updates/IInstallerTrust.cs` (`bool IsTrusted(string installerPath)`; `string? OwnPublisher { get; }`)
- Create: `src/GcOverlay.App/Updates/WinTrust.cs` (P/Invoke `WinVerifyTrust` + signer subject via `X509Certificate.CreateFromSignedFile`)
- Modify: `src/GcOverlay.Presentation/AutoUpdater.cs`, `src/GcOverlay.Presentation/Options/OptionsViewModel.cs` (Install button path), `src/GcOverlay.App/Composition.cs`
- Test: `tests/GcOverlay.Presentation.Tests/AutoUpdaterTests.cs`

- [ ] Tests first: (a) own app signed by "Open Source Developer Vladyslav Dubov", downloaded installer signed by the same subject and valid: installs; (b) same but installer unsigned: refused, file deleted, logged; (c) installer signed by another subject: refused; (d) own app unsigned (development or 1.0–1.4 behaviour): hash and immutability rules only, as today.
- [ ] Implement: the rule runs after the SHA-256 check, before the installer starts.
- [ ] Commit: `feat(update): a signed app installs only updates signed by the same publisher`

### Task 4: Rehearsal with a temporary test certificate

- [ ] Create a self-signed code-signing certificate in `Cert:\CurrentUser\My` (subject `CN=gcOverlay test signing`), run `release-signed.ps1 -Tag v<current> -CertThumbprint <test> -DryRun` on a clean checkout of the current tag: expect tests pass, three files signed and timestamped, status "UnknownError/NotTrusted" warned (test certificate), no upload.
- [ ] Silent install and uninstall of the signed test installer on this PC: all install checks pass (same checklist as the 1.0 install check), then restore the owner's game data feed file if the uninstall removed it.
- [ ] Delete the test certificate from the store.

### Task 5: Docs

- [ ] `docs/releasing.md`: replace "How signing joins the GitHub workflow … is decided in 1.x" with the option A steps: SimplySign login, push tag, run `release-signed.ps1 -Tag vX.Y -Publish`, what to check on the release page and under Properties → Digital Signatures.
- [ ] Design: record option A and the update rule of Task 3.
- [ ] README: once the first signed release is out, change the SmartScreen sentence to "The installer is signed by Vladyslav Dubov (Certum)".
- [ ] Commit: `docs: signed release steps`

### Task 6: First real signed release (when Certum issues the certificate)

- [ ] Owner: install SimplySign Desktop and the SimplySign phone app, activate, log in; confirm the certificate is listed: `Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert`.
- [ ] Bump `<AppVersion>`, push, wait for the green build, push the tag, run `release-signed.ps1 -Tag vX.Y -Publish`.
- [ ] Check: Properties → Digital Signatures on the downloaded installer shows "Open Source Developer Vladyslav Dubov" with a timestamp; SmartScreen shows the publisher; an installed older version updates itself.
