# Manual checks before v1.0

These are the checks only a person at the PC can do: real keys and mouse, a real Dota window, and how things look on screen.
Everything else is covered by the automated tests (`dotnet test`) and by the silent install/uninstall check.

Build the installer first (or use the one already in `artifacts\installer`):

```powershell
powershell -ExecutionPolicy Bypass -File D:\Data\Work\Vlad\Claude-Dota2-gcOverlay\build\build-release.ps1
```

Tick each box. If something is off, note what you saw.

## 1. Install

- [ ] Run `artifacts\installer\gcOverlay-Setup-1.0.exe`. SmartScreen warns once (unsigned): **More info → Run anyway**.
- [ ] No admin (UAC) prompt appears.
- [ ] The wizard is dark and matches the app's colors.
- [ ] "Start Dota2 gcOverlay with Windows" is ticked; "Create a desktop shortcut" is not.
- [ ] After Finish, the app starts: the tray icon appears and the first-run window opens.
- [ ] Change an option, then run the same installer again over the installed app: your settings are kept.

## 2. First run and options

- [ ] First-run window: "Dota 2 game data feed" shows **Installed** in green.
- [ ] Get a **new** Steam Web API key (revoke the one from the probe test first) and paste it in Options → Data sources. Press **Check**: "✓ Works" in green. Change one character and press Check again: "✗ Steam rejected this key" in red. Do the same for your STRATZ token.
- [ ] Options: the section buttons, the title and the × line up as in the screenshots; the window keeps its height in every section.
- [ ] Drag the Size and Transparency sliders: the overlay next to Options changes at once. Transparency 0% is fully solid, 80% the most see-through.
- [ ] **Cancel** puts the overlay back as it was; open Options again and the old values are there.
- [ ] Change something and **Save**; close and reopen Options: the new values are kept.
- [ ] Untick "Start with Windows", then Cancel: Windows still starts the app (Settings → Apps → Startup lists it).
- [ ] Start the app again from the Start menu while it runs: Options opens, no second tray icon.

## 3. Overlay in Dota

Set Dota to **Borderless window** (Settings → Video → Display mode). Restart Dota once after installing.

- [ ] Spectate a live game (Watch → Live) in the draft: the overlay opens with **Shift+Tab** and shows all 10 players; heroes fill in as they are picked.
- [ ] **Shift+Tab** again, **Esc**, and the **×** each close it.
- [ ] Under "Show or hide overlay" Options says "Works in game or while Options is open". With Options open, Shift+Tab hides and shows the overlay preview, and keyboard focus in Options does not jump. While Options waits for a new key ("Change..."), Shift+Tab is recorded as the key and does not toggle the overlay. Closing Options puts the overlay back as it was.
- [ ] Shift+Tab does **not** open it while another app (not Dota) is in front.
- [ ] While it is open with Shift+Tab, drag it by any empty spot; it stays where you drop it next time.
- [ ] Hold **Ctrl** over a player: the games list opens; release Ctrl and it closes.
- [ ] Keep holding Ctrl and move the mouse into the list, across other players: the list stays on the first player. Click a match link in it: it opens in your browser.
- [ ] With **Games to analyze** at 20, the games list scrolls with a thin dark scroll bar to the right of the Match column; no Dotabuff link is covered.
- [ ] Open the overlay with Shift+Tab and click a player: their list opens. Click the same player: it closes. Click one player, then another: the list switches. With a list open, click an empty part of the overlay, then (with a list open again) click in Dota: each closes it. Clicking a link inside the list keeps it open.
- [ ] With the list open, click the overlay itself: the list stays in front, and Dota stays the active window.
- [ ] While holding Ctrl, click a match link and a Steam / Dotabuff / OpenDota icon: each opens in your browser.
- [ ] "Show automatically in loaded match" is off after a fresh install. Turn it on: in your own match the overlay opens by itself as soon as the match is loaded (hero selection) and says "Players appear right after picks"; after picks it shows each player loading. Clicks pass through to the game, and Dota never loses focus.
- [ ] The overlay is as wide as the Options window and has the same rounded corners.

## 4. Your own match

- [ ] With `-condebug` in Dota's launch options: the overlay shows all 10 players about 7 s into strategy time; other players' heroes show at about 0:30.
- [ ] **Without** `-condebug` (remove it, restart Dota): the same happens. This confirms the reconnect-file route.
- [ ] With "Show automatically in loaded match" on, the overlay stays open after 0:00; it hides when you leave the match. Spectating a game already past 0:00 also opens it, and it stays.

## 5. STRATZ (optional)

- [ ] Paste a STRATZ token in Options → Data sources and pick **STRATZ** as the game history data source.
- [ ] Spectate a game: no "STRATZ unavailable, using OpenDota" notice, and the performance column says "vs same hero and rank".

## 6. Tray

- [ ] The tray icon is the brown GraphCapture-style icon.
- [ ] Its menu has **Show or hide overlay**, **Options**, **Check for updates...** and **Quit**, in that order, and each works.
- [ ] **Check for updates...** opens Options on the Update section and starts the check at once; with Options already open, it switches to Update and checks.

## 7. Uninstall

- [ ] Settings → Apps → **Dota2 gcOverlay 1.1** → Uninstall. The app closes by itself.
- [ ] It asks whether to delete your settings and logs. **No** keeps `%AppData%\gcOverlay`; **Yes** removes it.
- [ ] The game data feed file is gone from Dota's `game\dota\cfg\gamestate_integration` folder.

## 8. Version 1.1: upgrade, languages and updates

- [ ] With 1.0 installed and running, run `gcOverlay-Setup-1.1.exe`. It closes 1.0, installs over it, and keeps your keys, options and window positions. **Installed apps** shows **Dota2 gcOverlay 1.1**; there is still only one entry.
- [ ] "Start with Windows" is as you had it before the upgrade.
- [ ] Options → General → **Language**: the list reads English, Español (Latinoamérica), Português (Brasil), Русский, Українська, 简体中文. Pick Русский: Options, the overlay and the tray menu switch at once. **Cancel** brings English back everywhere; **Save** keeps Russian after a restart.
- [ ] In Russian, nothing is cut off in any Options section, the overlay or the games list (hold Ctrl over a player).
- [ ] Options → Update → **Check for updates...** says "You have the latest version" while 1.1 is the newest release.
- [ ] The installer wizard is in your Windows language (if it's one of the six).
