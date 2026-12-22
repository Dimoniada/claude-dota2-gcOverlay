# Dota 2 booster overlay: design

Date: 2026-12-20
Name: Dota2 gcOverlay. Wherever the name appears on its own (exe, folders, registry, installer, uninstaller, web requests) it is written **gcOverlay**, with a small "g" (owner, 2026-12-20). Only C# code names (`GcOverlay.Core` …) keep the capital, per .NET naming rules.
Release repository (to be created by the owner after testing, for v1.0): https://github.com/Dimoniada/claude-dota2-gcOverlay
Status: approved by the owner on 2026-12-20, with their changes included

Marks used below:
- **(owner)**: the project owner decided this.
- **(Claude's call)**: Claude proposed this. The owner can still change it.

## 1. Intent

The owner wants to know, in each Dota 2 match, whether **boosters** are playing against them, and whether someone is **being carried by a booster**. Overwolf used to do things like this, but it is big, and Valve has blocked much of it. This app does one thing only: a small overlay listing the 10 players in the match with their recent results and a booster suspicion score.

## 2. Goals

1. **Timing (owner).**
   - In the owner's own matches, the overlay opens automatically after picks end (strategy time).
   - It can be opened and closed at any time with the show hotkey. The default is **Shift+Tab**, the same keys as the Steam overlay, so both open together. It can be reassigned.
   - When spectating a live game it works the same way. Spectating is how the owner will test it on real games.
2. **One row per player** (owner, matches the approved mockups):
   - Full hero name. It is never cut off or shortened.
   - Nickname.
   - Three small round icons: Steam, Dotabuff and OpenDota. Each opens that player's profile on that site in the default browser.
   - If the profile is hidden on a site, a small lock sits in the bottom-right corner of that site's icon. The link still opens.
   - Recent results, over the number of games set in options (default **10**, range **1–50**, owner):
     - win/loss squares for up to the 10 most recent games (Claude's call: more would not fit in a row),
     - the record over all analyzed games (e.g. 31-19).
   - **Rank medal (owner, 2026-12-21):** between the links and the badges, the player's official Dota rank medal with its stars, and under it the MMR estimated from the rank as "~3620 mmr" (middle of the rank's range: 154 MMR per star up to Ancient, 200 per star in Divine; Valve publishes no MMR, so it is approximate). Hovering shows the rank and range ("Legend 4 · about 3542–3695 MMR"). Immortals show their leaderboard place as "№1240" when OpenDota has it, with the top-100 and top-10 medals, otherwise "5620+ mmr". No rank known: the uncalibrated medal and "unknown". The medal images are Valve's artwork, so they are not in the repository or installer: the app downloads them once from OpenDota (`opendota.com/assets/images/dota2/rank_icons/`), only names matching the medal pattern, only real PNG files up to 512 KB, into `%LocalAppData%\gcOverlay\ranks`, removed on uninstall. Without them the row still shows the mmr text. Card layout (owner, 2026-12-21): the hero name is centered at the top of the card, raised 3 px with 4 px of space below it so it stays clear of the medal; below it, the player lines (nickname with links, then the win/loss squares) on the left, the medal with its mmr in the middle, and the booster and carried badges on the right, booster level with the nickname line and carried level with the squares. The player lines take a fixed 132 px, so nothing moves with the content: a long nickname is cut with "…" (74 px, or 45 px when the "party" tag follows it) and the full name shows in the dark tooltip on hover; "No recent normal games" is cut the same way and error lines wrap at 132 px. The "party" tag is not counted in that width. The medal is centered in the free space between the player lines and the badges, so medals and mmr lines line up in every row. The overlay keeps its width.
   - **From STRATZ only (owner, 2026-12-21):** with a STRATZ token the app also reads each player's Dota account level (`dotaAccountLevel`), STRATZ's smurf flag (`smurfFlag`) and the leaderboard place (`seasonLeaderboardRank`); the field names were checked against STRATZ's schema with the owner's token. The Ctrl list shows nothing the row already shows (owner, 2026-12-21): no hero, nickname, site icons, badges, record ("13-7 lately") or rank medal line; its top line holds "Last N games" on the left, N being the games that list actually shows (owner, 2026-12-21: moved there from the overlay header, which now shows only "Loading players 3 of 9" while loading), and "Trophy level 173+" centered, with no hover text (owner, 2026-12-21: STRATZ keeps an old copy of the level, e.g. 119 when Dota showed 154 for a player with hidden match data, and a trophy level only goes up, so the number is shown as a minimum; Dota's live level is only in the game client and isn't used), each only when known. The reasons line keeps every other reason. A smurf flag above 0 adds the booster reason "STRATZ flags this account as a likely smurf" (weight 0.40). The Dota trophy level itself is not available: neither the Steam Web API, Steam achievements (Dota 2 has none) nor OpenDota provide it.
   - **Booster, carried and Trophy level ovals (owner, 2026-12-21):** 15 px tall, 10 pt numbers, at least 38 px wide, so they match the height of the text beside them; 6 px apart, so "booster" stays level with the nickname line and "carried" with the squares.
   - **Readability (owner, 2026-12-21):** white numbers on colored fills (badges, Trophy level, the "vs same hero" bars) get a thin dark outline so they read on amber and light green; losses are outlined red squares and wins filled green ones, so the result shows without color; the small texts (mmr, party tag, badge numbers, Trophy level) are 11 px; the record has a tooltip "13-7 in the last 20 games, newest on the left"; "booster" and "carried" are written once per column next to "Radiant"/"Dire", each over a 56 px slot, and on every card the two ovals sit side by side in the same 52 px slots, vertically centered in the card, so each oval is right under its label; the hero name is left-aligned with the "party" tag right after it; the medal and mmr are centered, top to bottom and left to right, in the free space between the player lines and the ovals (owner's reference screenshot, 2026-12-21); × sits in the panel's top-right corner; the header line shows only while loading, with a notice or with sample players. A notice with nothing loading starts on the same left edge as "Radiant".
   - **Cut text (owner, 2026-12-21):** every text that can be cut with "…" (nickname, record or "No recent normal games", header notice, Check results in Options) shows its full text in the dark tooltip on hover, but only when it really is cut: a hint that would only repeat a fully shown text stays hidden (owner, 2026-12-21); hints that add something, like the record's "13-7 in the last 20 games", always show; a test checks every window layout for this.
   - **Win/loss squares (owner, 2026-12-21):** 8 px with 2 px gaps, so a record like "33-17" (up to 50 games) fits beside them within the fixed player-line width.
   - A **booster %** badge and a **carried %** badge.
   - **Names (owner, 2026-12-21):** a card shows the player's current Steam name (`personaname` from Steam's player summaries, which the app already fetches for every player when a Steam key is set), so it matches the Dota scoreboard and the Steam profile. Dota's game feed sometimes carries an older stored name (seen: "Diego" for a player whose Steam name and scoreboard name were "Давиче"); that name shows only until Steam answers, or always when no Steam key is set. While spectating without a Steam key, the header says "Without a Steam key, some names may differ from Dota's scoreboard"; the welcome window's key explanation and the README's key table mention current Steam names too (owner, 2026-12-21).
   - A "party" tag when the player has recently queued with another player in this match. **Numbered and colored (owner, 2026-12-21):** "party 1" to "party 4" (a team of 5 holds at most two parties, so a game at most four), each number with its own color: 1 blue, 2 purple, 3 teal, 4 pink. Partners chained through each other (A with B, B with C) are one party; only partners on the same team in this match count; numbers go top to bottom, left column first. Checked: the longest hero name (Legion Commander) with the widest tag ("grupo 4") doesn't reach the biggest medal (Immortal).
   - **The owner's own row (owner, 2026-12-21)** is scored and shown exactly like every other row (badges, Steam facts, loading count), inside a 1.5 px yellow frame (#f2c230).
   - **Row columns (owner, 2026-12-21):** name and site icons 140 px (fits a 74 px nickname plus three icons), each badge slot 44 px with the column title centered over it, and the medal centered in the space between. Portuguese "carried" is "upado" so the two titles don't touch.
   - **Columns (Claude's call):** "Your team" / "Enemies" in own matches; "Radiant" / "Dire" when spectating, where there is no "you" row.
   - **Which games count (Claude's call):** normal matches, ranked and unranked. Turbo and custom/arcade games are excluded because they don't show skill the same way. Ranked games are marked in the details list.
   - **Badge colors** (from the mockup): grey under 30%, amber 30–59%, red 60% and above.
3. **Details list (owner).** Hold the details key (default **Ctrl**, Claude's call) with the cursor over a row, and a list opens under it:
   - Header: hero, nickname, the three icons, both badges, and a short "why" text for the scores.
   - For a public profile, one line per analyzed game: when (ranked games marked with a trophy), hero, result, K/D/A, GPM, performance compared with players on the same hero at the same rank, party (solo / with whom), and a match link. More than 10 lines scroll inside the list.
     - **Performance column (owner):** the percentage first, then its bar ("19% ▬▬"), with no "better than" text. The column header ("vs same hero and rank") explains the number.
     - **Bar colors (owner, 2026-12-20):** one solid color per bar, blended evenly by its value between these anchors: 0% deep red #B02A20, 30% red #E05252, 50% amber #D4931F, 70% green #6FBF4A, 100% vivid green #1FAE4B (`PerformanceScale`).
     - **Match link (owner):** it opens the match on the site chosen in options under "Game history data source" (Dotabuff, OpenDota or STRATZ; default Dotabuff). The link text is that site's name.
   - For a hidden profile, an "investigation" table instead of games (see 6.3).
   - The list stays open while the key is held, also while the mouse moves into it. Releasing the key closes it.
4. **Options window (owner)**, opened from the tray icon. Sections:
   - **General:** "Start with Windows" checkbox; **Language** drop-down showing only **"en"** in v1.0.
   - **Overlay:** show hotkey (default Shift+Tab), details key (default Ctrl), "Show automatically in loaded match" (off by default; when on, the overlay opens as soon as a match is loaded and stays open until closed or the match ends; owner, 2026-12-20), **games to analyze** (default 10, 1–50), size (70–150%), transparency (0–80%), both in 1% steps (owner, 2026-12-20).
     - **Transparency (owner, 2026-12-20; called Opacity until v1.1, "Transparency" is the common word in other languages)** fades the whole overlay panel and the details list, text, badges and icons included. Range 0–80%, default 8%. The settings file keeps the opposite, opacity (100% − transparency, so 20–100%, default 92%), so settings carry over unchanged.
       - At 100% the whole overlay is solid and the game doesn't show through it.
       - At 20% the overlay, text included, is faint, so the game shows clearly through it.
       - Transparency never changes whether clicks pass through to the game. That depends only on the show hotkey and the details key (6.4).
     - **Live changes, Save and Cancel, for every option (owner):**
       - Every option takes effect as soon as it is changed, not on Save:
         - Size and Transparency change the overlay while you drag.
         - A new show hotkey or details key works right away.
         - Checkboxes act at once. "Start with Windows" adds or removes the startup entry.
         - A new "Games to analyze" value or data source reloads the overlay's stats.
         - A different source for game history switches the match links.
         - A new API key is used for the next requests.
       - **Save** writes all current values to the settings file and closes the window.
       - **Cancel** puts every option back to its value from when the window opened, including the startup entry. So does closing the window with × or Esc, and nothing is written.
       - **So the change can be seen:** Options opens without the overlay; the overlay stays as it was (hidden, or showing a real match). The show hotkey (Shift+Tab) shows it while Options is open, with the last match's players or sample players if there was no match (owner, 2026-12-22; before, the overlay always showed next to Options). The first time it appears during an Options session, both windows are arranged as below, unless the user already moved the options window. When the window closes, the overlay goes back to hidden or shown, as it was before. With sample players the overlay header shows a big red "EXAMPLE ONLY: sample players, not a real match" (owner, 2026-12-20), and no notices (they are about real data and would overlap the title). **Save also keeps where both windows are** (the options window in screen pixels, the overlay as fractions of its monitor); Cancel puts both back. A drag of the overlay with Options closed is kept at once. A saved spot that is off screen (e.g. a monitor was unplugged) is moved the least needed to be fully visible (owner, 2026-12-20). **First open with nothing saved:** the overlay above the options window, 16 px apart, the pair centered on the screen as one group; if the pair is too tall for the screen, Options goes next to the overlay (owner, 2026-12-20).
       - **Details (Claude's call):**
         - **"Games to analyze" and the data source reload stats only once the value has stopped changing for about 1 second.** Clicking the arrows from 10 to 20 then makes one reload, not ten.
         - **On Cancel, the stats from before come back from memory,** with no new calls.
         - **API key fields take effect when you leave the field or press Enter,** not on every keystroke, so a half-typed key is never used.
         - **Buttons are actions, not settings, so Cancel doesn't undo them.** Reinstall rewrites the feed file, and "Check for updates..." checks once.
       - **Plan 2 tests these in the options view-model:**
         - each kind of option takes effect at once;
         - Cancel restores every option, the startup entry included, and writes nothing;
         - Save writes everything;
         - fast changes to "Games to analyze" cause only one reload.
   - **Data sources**, in this order (owner):
     - **Check buttons (owner, 2026-12-20):** each key row has a standard 84 x 30 Check button left of its key box (176 wide, right edge on Save's). It checks the key as typed, also before Save, with one small request to that service only: Steam GetPlayerSummaries for a public profile, STRATZ a tiny GraphQL query, OpenDota /heroes. Steam and STRATZ answer a wrong key with 403, OpenDota with 400 (checked live). The result shows on a third line under the label, always reserved so nothing moves: green "✓ Works", red "✗ {service} rejected this key/token", amber "! Limit reached, try again later" or "! Couldn't reach {service}", gray "Enter a key first" or "Checking...". Editing the key clears it; a result for a key edited meanwhile is dropped. The key is never logged.
       - Label and link sit centered opposite the Check button and key box; the Check result has its own line below them (owner, 2026-12-20).
     1. Steam Web API key. It is used for:
        - finding the players in the owner's own matches (6.1, both Steam calls need it);
        - the hidden-profile check: account age, level, games, Dota hours, friends;
        - the lock on the Steam icon.

        Without it, spectating and the OpenDota/STRATZ stats still work. Own matches probably won't, and hidden profiles get only the rank medal. The first-run screen explains this.
     2. STRATZ token (optional).
     3. OpenDota key (optional).
     4. **"Game history data source"** drop-down: Dotabuff / OpenDota / STRATZ, default Dotabuff.
     5. "Dota 2 game data feed": the Game State Integration status, with a Reinstall button.
     - **What the "Dota 2 game data feed" row means:**
       - It is the small GSI config file the app puts in Dota's folder (6.1), which makes Dota send live match info to the app.
       - "Installed" means the file is in place. If Dota or the file is missing, the row says so.
       - Reinstall rewrites the file, e.g. after Dota is moved or reinstalled. Dota has to be restarted before it reads the file.
     - The drop-down is the size of a standard button (84 × 30 px).
     - **What each choice does (owner: "keep Dotabuff for links"):**

       | Choice | Games and numbers come from | Match links open on |
       |---|---|---|
       | Dotabuff (default) | STRATZ if a token is set, otherwise OpenDota | Dotabuff |
       | OpenDota | OpenDota | OpenDota |
       | STRATZ | STRATZ (needs a token) | STRATZ |

     - **STRATZ without a token (Claude's call):** the row shows "Needs a STRATZ token" under its label, in the warning color. Until a token is entered, the app gets games from OpenDota and still opens links on STRATZ.
     - With OpenDota supplying the numbers, the performance column compares only against the same hero, so its header reads "vs same hero" (6.2).
   - **Update:** **"Autoupdate"** checkbox and a separate **"Check for updates..."** button, plus the current version.
     - **"Support the project" row (owner)**, the last row of the Update section:
       - A small QR code on the right, on a white square as wide as a standard button (84 × 84 px in the mockup) and lined up with Save. It encodes the ING link.
       - Under the label: "Scan the QR code (NL, ING) with your banking app, or open:" followed by two links:
         1. "Payment page (NL, ING) ↗". The ING payment request works only with ING Netherlands and related Dutch banks, so it is marked "(NL, ING)".
         2. "Wise (any bank, any country) ↗": the universal option.
       - Clicking the QR code or either link opens that payment page in the default browser.
     - **Where the links and QR code live (owner):** separate files in git, so each can be replaced without touching code:
       - `assets/support/support-link-ing.txt` holds the ING payment request URL, one line.
       - `assets/support/support-qr-ing.jpg` holds the ING QR image the owner supplied.
       - `assets/support/support-link-wise.txt` holds the Wise URL, one line (`https://wise.com/pay/me/vladyslavd28`).
     - **How the app gets them (Claude's call):**
       - Both files ship inside the app.
       - Each time the app starts, it also tries the current copies on GitHub (`raw.githubusercontent.com/Dimoniada/claude-dota2-gcOverlay/main/assets/support/...`), so a changed link reaches users without a new release. The copies are kept in memory only (stateless).
       - If GitHub can't be reached, or the repository doesn't exist yet, the bundled copies are used.
     - **Plan 2 adds a test** that decodes the QR image and checks that it holds exactly the URL in `support-link-ing.txt`, so the two can't drift apart.
     - If a link file is missing or empty, its line is hidden. If the ING files are missing, the QR square is hidden too.
   - **Look (owner, from the options mockup):**
     - The section buttons on the left all have the same size, with each label on one line ("Data sources" must not wrap), so the left panel is a little wider.
     - Text sits in the exact middle, both vertically and horizontally, of buttons (e.g. Cancel, Save), drop-downs (e.g. the "en" language box) and other text boxes.
     - The "Games to analyze" box has the same width and height as a standard button such as Cancel or Save (84 × 30 px in the mockup). Since v1.1 the Language drop-down is as wide as Cancel + gap + Save (176 px), so native names such as "Español (Latinoamérica)" fit (Claude's call, 2026-12-20; it was 84 px while English was the only language). Neither stretches across the row. Every other size follows the options mockup.
     - **Button sizes (owner):**
       - Change... and Reinstall are exactly the same size as Save and Cancel (84 × 30 px in the mockup).
       - "Check for updates..." is as wide as Cancel + gap + Save together (176 × 30 px in the mockup), so its left edge lines up with Cancel's.
     - The "Show or hide overlay" row has no hint line (owner).
     - **Checkboxes (owner)** are slightly bigger than the Windows default: 18 × 18 px in the mockup. Their right edge still lines up with Save.
     - **Minimum row height (owner).** A row is never shorter than a row holding a standard 30 px control (44 px in the mockup: 30 px plus 7 px above and below). Rows with only a checkbox or a slider get that height too, and the rows below move down. Rows with a hint or link line under the label may be taller.
     - **Fixed window height (owner).** The window keeps one height, set by the tallest section (Overlay). Switching sections never resizes it.
     - **Exact centering (owner).** The value inside these two boxes is centered on the box's full width and full height. The drop-down arrow and the up/down arrows sit on top of the right edge and don't push the text sideways.
     - **Open drop-down lists (owner):** all items share one left edge, lined up exactly with where the selected text starts in the closed box. This applies to Language and Game history data source. The closed box itself stays centered, so the left edge follows the selected item. In WPF this means custom templates for the ComboBox (closed box and items) and for the number box.
     - **One right edge (owner).** In every section, the last control of each row ends exactly where the Save button ends. That includes checkboxes, buttons, boxes and the slider values (right-aligned), and the window's × as well. Use one shared right margin for the header, the section area and the footer, and give checkboxes no extra outer margin.
     - **"Games to analyze" row (owner):**
       - The row has no hint line, so it is the same height as the other one-line rows.
       - The up and down arrows sit inside the count box, stacked in its right edge, each taking half the box height.
       - The 1–50 range shows as a tooltip.
       - While a typed value is outside 1–50 the box border turns red. On leaving the box, the value is corrected to the nearest allowed number, or to 10 if it isn't a number.
     - In the Update section, "Check for updates..." sits on the right like every other control. Its result ("No releases yet", etc.) shows as the hint under the row's label, "Updates".
5. **Installer (owner).** Built with Inno Setup. The owner has Inno Setup 7 installed. Their example script is in `CoW-Wizard-installer-InnoSetup-example/`.
6. **Tests and clean code (owner).** The code is covered with tests and follows clean patterns (section 8).

## 3. Non-goals

- No pick or ban advice, timers, item builds or any other Overwolf feature.
- No player data **before picks end** in the owner's own matches. Valve blocks this on purpose: player IDs were removed from `server_log.txt` in June 2022, and profiles are hidden during the pick phase since February 2023. The owner accepted showing data after picks.
- No server, backend or database of our own. **The app is stateless (owner):** the only files it writes are the settings file and a log file. Each PC calls the public services directly with the user's own keys.
- **Other UI languages come in v1.1 (owner).** v1.0 prepares the language system but ships English only (section 6.6).
- **Full auto-update comes later (owner).** v1.0 prepares the update system and implements only the version check (section 6.7).
- **Code signing (owner, 2026-12-20): Certum Open Source Code Signing, cloud version (SimplySign), added in a 1.x update; v1.0 ships unsigned, built by GitHub Actions (`.github/workflows/build.yml`) from the public code.** One certificate signs every file. The owner can reuse it for other Windows apps. Signing happens on the owner's PC in `build/build-release.ps1`: it signs `gcOverlay.exe`, and Inno Setup signs the installer and uninstaller (`SignTool`), with a Certum timestamp. Without a certificate the script still builds, unsigned, for testing only.
- **Proving a download is genuine:** the only official download is GitHub Releases of `Dimoniada/claude-dota2-gcOverlay`, with immutable releases on (GitHub shows each file's SHA-256 and signs a proof). Options → Data sources and the first-run window say to paste keys only into gcOverlay from that page; the Steam key link also leads to the page where the key can be revoked.
- **v1.1 auto-update must check the downloaded installer's signature (same publisher as the running app) and SHA-256 before running it.**
- The % numbers are **not true probabilities**. Nobody has a list of confirmed boosters to calibrate against. They are suspicion scores that come with their reasons.

## 4. Anti-goals (would make it a failure even if it "works")

- **Anything that can get the user VAC-banned.** That means reading Dota's memory, injecting DLLs, hooking DirectX, or capturing Dota's network traffic. Only official or public sources are allowed: Game State Integration, the Dota console log file, the Steam Web API, OpenDota, STRATZ and GitHub (for updates).
- **Getting in the way of the game:**
  - The overlay must never take keyboard focus from Dota.
  - It must never swallow keys. Dota and Steam must still receive Shift+Tab, Ctrl and Esc.
  - It catches mouse clicks only when it was opened with the show hotkey (the Steam overlay is open then, so the game isn't taking input anyway), or while the details key is held over it.
  - It must not noticeably cost FPS.
- **Scraping Dotabuff.** It has no public API, sits behind Cloudflare, and its terms forbid scraping. The app only links to it.
- **Shipping anyone's API key inside the installer.**

## 5. Constraints

- **OS: Windows 10/11, 64-bit only (Claude's call).** The owner first asked for Windows 7–11, 32/64-bit. Claude pointed out that Steam stopped running on Windows 7/8 on 2024-01-01 and on 32-bit Windows on 2026-01-01, so Dota cannot run there. The owner did not object.
- **Language: C# (owner). UI: WPF on .NET 10 LTS (Claude's call).**
- **Dota must run in Borderless Window mode.** Exclusive fullscreen hides normal windows drawn on top of it. The first-run screen tells the user this. Confirmed by the owner on 2026-12-22: in Exclusive Fullscreen the overlay doesn't show. gcOverlay reads Dota2's display mode from `<Steam>\userdata\<account>\570\local\cfg\video.txt` (Exclusive: `setting.fullscreen` 1 with `setting.coop_fullscreen` 0; Borderless: `fullscreen` 0, `nowindowborder` 1; Windowed: both 0; anything else counts as unknown). While Dota2 is set to Exclusive Fullscreen, Options → Overlay shows "Dota2 is in Exclusive Fullscreen: the overlay can't show" in amber under the show hotkey (checked when Options opens and each time the Overlay section is chosen). A tray notification was built and removed the same day (owner, 2026-12-22): in Exclusive Fullscreen Windows can't draw it over the game, and "Do not disturb while gaming" may hold it back. The welcome window shows "✓ Dota2 is in Borderless Window" in green when it is, the instruction in amber in Exclusive Fullscreen, and the plain instruction otherwise.
- **Not a Windows service (owner agreed).** Services run in a hidden session ("session 0") and cannot show windows on the user's desktop. The app is a normal per-user tray app.
- **Start with Windows:** a per-user `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` entry. The installer task and the options checkbox control the same entry.
- **No admin rights** are needed to install or run the app.
- **No paid subscription (owner):** the app must not need Dota Plus or any other paid service. Every source it uses is free:
  - Game State Integration and Dota's reconnect file work for every player;
  - `GetRealtimeStats` and the other Steam Web API calls need only a free key (Steam gives keys to accounts that have spent at least $5 in the store);
  - OpenDota needs no account;
  - the STRATZ token is free and optional;
  - spectating live games is free in Dota.
- **Free-tier rate limits:**
  - OpenDota has per-minute and per-day limits on free use.
  - STRATZ's default token was 2,000 calls per hour and 10,000 per day when last published.
  - The Steam Web API allows 100,000 calls per day.
  - Budget: at most about 40 calls per match to OpenDota and STRATZ, even with 50 games analyzed. That means bulk queries (one call per player for all their games, or one STRATZ query for all 10 players), not one call per game.
    - OpenDota's free tier allows 60 calls a minute and 3,000 a day, read from its response headers on 2026-12-20.
    - Hero benchmark tables add one call per hero not yet cached. On a cold cache the first match can go over 60 a minute; the app retries those players after the wait OpenDota asks for.
  - **Steam calls are not counted (Claude's call, Plan 2 review).** Steam allows 100,000 a day. So the app checks Steam level, games and friends for every player, which the booster signals for public profiles need (6.3).
- **Build tools on the owner's PC:** .NET 8 runtime only, so the .NET 10 SDK must be installed. Also present: Visual Studio Build Tools 2022 and Inno Setup 7 (`C:\Program Files\Inno Setup 7`).

## 6. How it works

### 6.1 Finding the 10 players (biggest risk: test it first)

- **When spectating:** Dota's **Game State Integration (GSI)** is Valve's official way to feed game data to local apps. A config file in `<Dota>\game\dota\cfg\gamestate_integration\` makes Dota send JSON to a local address. As a spectator, GSI is expected to include all 10 players (Steam ID, name, hero).
- **In the owner's own match:** GSI only reports the owner. Candidate ways to get the other 9, tried in this order:
  1. Steam Web API `ISteamUser/GetPlayerSummaries` for the owner's own Steam ID gives the game server's ID (`gameserversteamid`) while in a match. Then `IDOTA2MatchStats_570/GetRealtimeStats?server_steam_id=…` lists both teams with account IDs and heroes.
  2. If step 1 gives no server ID: Dota's console log (launch option `-condebug`, file `console.log`) may print the server ID when connecting. Then make the same `GetRealtimeStats` call.
  3. If neither works: the app works only while spectating. **Stop and bring this back to the owner**; don't invent another method.
- **First build step: a "probe" tool.** It logs, with timestamps:
  - every GSI message (game state, players),
  - the `GetPlayerSummaries` fields,
  - the `GetRealtimeStats` responses,
  - new `console.log` lines.

  The owner runs it in one spectated game and one own match, then sends the log. The results decide which source the app uses, and from which game state the players become available.
- GSI also gives the match ID, the owner's Steam ID and the game state (hero selection, strategy time, pre-game, in progress, post-game). These drive the automatic show and hide.
- **Probe results (2026-12-20, spectating a live game and a replay from the draft):**
  - **Spectating, via GSI: confirmed.** All 10 players arrive from the first hero-selection payload, before any pick. Each has a 17-digit `steamid`, `accountid` and `name` under `player.team2.player0..4` / `player.team3.player5..9`. Heroes fill in under `hero.teamN.playerK` (`id`, `name`) as they are picked. `GsiParser` reads this real data correctly. A spectator payload is about 28 KB, because it carries many stat fields.
  - **Console log → realtime stats: works while spectating.** With `-condebug`, `console.log` prints `StartWatchingGame request SteamID: [A:1:<account>:<instance>]`. That ID, converted by `SteamIds`, is accepted by `IDOTA2MatchStats_570/GetRealtimeStats`. The answer has `match` (`server_steam_id`, `match_id`, `game_state` as a number, `lobby_type`, …) and `teams[]` (`team_number` 2/3, `players[]` with `accountid`, `name`, `heroid`, `team_slot`, `net_worth`, …).
    - All 10 account IDs were present already at game state 8 (team showcase), with `heroid` 0 at that point.
    - 3 of 43 calls failed with HTTP 400, so the app must retry.
- **Probe result for the owner's own match (2026-12-20, ranked All Pick). DECIDED: own matches use console.log → GetRealtimeStats.**
  - **Steam summary route: dead.** `GetPlayerSummaries` never contained `gameserversteamid`, in 0 of 68 calls during the match. That call stays only for the hidden-profile check (6.3).
  - **Console route: works.** On connect, before hero selection, `console.log` prints `LOBBY STATE RUN: lobby …: Player AccountID … connecting to MatchID … at ServerID [A:1:<account>:<instance>]`. This needs the `-condebug` launch option.
  - **What `GetRealtimeStats` returns for that server:**
    - **During hero selection** it returns no `teams`, only `match`, because Valve hides the players during picks, as expected. 8 answers came back this way.
    - **About 7 seconds after strategy time began** it listed **all 10 players**: `accountid`, `name`, `team_number`, `team_slot`, with `heroid` 0. Its `match_id` equals GSI's `matchid`, and the owner's own account is in the list, so "your team" is known.
    - **The other players' heroes** arrived only about 30 seconds after the horn. Steam's live data runs about 2 minutes behind the game; only the player list comes right away.
  - **Better source found, no launch option needed (2026-12-20):**
    - At the same moment it joins the match, Dota writes its reconnect file: `<Steam>\userdata\<own account ID>\570\remote\scripts\dota_local_disk_lobby_data.txt`.
    - The file is small KeyValues: `"lobby" { "version" "1" "timestamp" "<unix>" "connect" "=[A:1:<account>:<instance>]" }`.
    - In the test it held exactly the server ID the console log printed, written at the same second, 06:27:40.
    - It is Dota's own lobby logic (`WriteSteamRemoteStorageFileAsync`), not console logging, so it shouldn't need `-condebug`. **To confirm,** check the file's time after one match played without `-condebug`.
    - The own account ID comes from GSI (`player.accountid`). `HKCU\Software\Valve\Steam\ActiveProcess\ActiveUser` matched it in the test, as a fallback.
  - **Rejected source: Steam's "recently played with" file** (`<Steam>\config\coplay_<steamid64>.vdf`, binary). Steam updated it during hero selection (06:28:42) with the players of the match. Reading it would reveal the players *during picks*, which Valve hides on purpose and the owner agreed not to do. It's also an undocumented binary format. Not used.
  - **Consequences for Plan 2:**
    - **Main route:** watch the reconnect file; when its `connect` value changes, poll `GetRealtimeStats` for that server.
    - **Backup route:** `console.log` when `-condebug` happens to be on. The app doesn't require the launch option; it only shows "Dota launch option -condebug: active / not needed" for information.
    - **Polling plan:**
      - every 3 s from connect until the player list appears, normally at the start of strategy time;
      - then every 10 s until the heroes appear;
      - then stop.
      - HTTP 400 (5 of 36 calls failed this way) is retried on the next poll.
    - **Hero names during strategy time (Claude's call):** until Steam reports a player's hero, the hero line shows "Hero shows at about 0:30" in muted text and fills in by itself later. The owner's own hero comes from GSI at once. Stats, scores and links don't depend on the current hero, so they show right after picks.
    - **When spectating,** GSI alone gives players and heroes from the start of the draft (above); no console log is needed.

### 6.2 Data sources

| Source | Key needed | Used for |
|---|---|---|
| OpenDota API | No (optional key) | Profile (name, avatar, rank medal); last matches (hero, result, K/D/A, GPM, party size, time); total wins/losses; hero pool; "peers" (who they queue with); per-match benchmarks; hero names list |
| STRATZ GraphQL API | Yes, free token (log in with Steam at stratz.com/api) | "Performance vs same hero at the same rank" (STRATZ's IMP score); party ID per match; rank per match. One query can fetch all 10 players with all their analyzed games. |
| Steam Web API | Yes, free key (steamcommunity.com/dev/apikey; the account must have spent $5 on Steam) | Steam profile visibility, account creation date (if public), Steam level, number of games owned and Dota hours (if public), friend count (if public), game server ID (6.1) |
| GitHub Releases API | No | Update check (6.7) |
| Dotabuff | — | Links only: `dotabuff.com/players/<id>` and `dotabuff.com/matches/<id>` |

**Match links** follow the "Game history data source" option: `https://www.dotabuff.com/matches/<id>`, `https://www.opendota.com/matches/<id>` or `https://stratz.com/matches/<id>`.

- **Which service supplies the games** follows the "Game history data source" option (goal 4): OpenDota or STRATZ when one of them is chosen; with Dotabuff chosen, STRATZ if a token is set, otherwise OpenDota.
- **Without a STRATZ token, the app still works.** The performance column falls back to OpenDota's benchmark percentile, which compares against everyone on that hero, not just the same rank. The column header then changes to "vs same hero".
  - **How (Claude's call, changed while writing Plan 2):** the app asks OpenDota for each hero's benchmark table (`/benchmarks?hero_id=…`) once and keeps it in memory while the app runs. Each game's GPM, XPM, kills, last hits and hero damage per minute are placed in that table, and the five percentiles are averaged.
  - An earlier draft asked for one call per match. That is about 90 calls for 9 players, far over the call budget, which is why it was limited to the 10 most recent games. Benchmark tables cost one call per distinct hero, and every analyzed game gets a value. A game shows "—" only if its hero's table can't be loaded.
- **If STRATZ fails (Claude's call):** if STRATZ refuses or errors, the app gets the games from OpenDota instead. The overlay then shows "STRATZ unavailable, using OpenDota", and the header reads "vs same hero". That notice appears only when every loaded player came from OpenDota, since a STRATZ outage fails the whole request. When STRATZ gives nothing for one player, only that player is retried, 30 s later, from OpenDota, and no notice appears. A STRATZ limit is always named ("STRATZ limit reached, using OpenDota"). STRATZ blocks requests without a token, so its fields can only be checked with the owner's token during the manual tests.
- **Detecting hidden match data (Claude's call):** OpenDota marks it with `profile.fh_unavailable`, and STRATZ with `steamAccount.isAnonymous`.
- **Lock rules (Claude's call):**
  - The Steam icon is locked when the Steam profile is not public.
  - The OpenDota and Dotabuff icons are locked when the player's Dota "Expose public match data" setting is off. Both sites get their data from Valve and follow that setting. OpenDota (or STRATZ) is checked; Dotabuff's lock is inferred from the same setting.
- **Profile links:**
  - Steam: `steamcommunity.com/profiles/<SteamID64>`
  - Dotabuff and OpenDota: `.../players/<account ID>`
  - account ID = SteamID64 − 76561197960265728
- **Hero names** ship with the app as a file and are refreshed in memory from OpenDota at startup. Nothing is saved back to disk.

### 6.3 Booster % and carried % (Claude's approach)

- **How a score is built.** Each score combines weighted signals into 0–100% and keeps its top 3 reasons as plain sentences, e.g. "10-0 lately". Those sentences appear in the details header.
- **Starting weights are Claude's guess.** They live in a read-only JSON file shipped next to the app, so they can be tuned after testing on spectated games without rebuilding.
- **Limited data is marked.** When a score rests on little data, as with hidden profiles, the badge shows that, e.g. "limited data".
- **Score windows:** the signals use the analyzed games (the options setting). A minimum sample is required before win-rate signals count.

**Booster signals (public profile):**
- Recent win rate far above 50%.
- Performance vs same hero and rank consistently high (e.g. average above the 80th percentile).
- Narrow hero pool in recent games.
- Few total matches for their rank.
- A long break, then a return with much stronger play (bought or shared account).
- K/D/A and GPM far above their rank's normal values.
- Often queues with the same weaker partner (party boosting).
- Steam account: new, low level, few games, few friends.

**Booster signals (hidden profile), the "investigation":**
- Steam account age, Steam level, number of games, Dota hours (if public), friend count, and rank medal (if available).
- Whether a public player in this match lists them as a frequent partner.
- The details list shows these as a table, as in the mockup.

**Carried signals:**
- Has recently queued with a player in this match whose booster score is high.
- Wins much more with that partner than without.
- Own performance below their rank.
- Rank rising fast, if rank history is available.

**"Party" means "played together recently"** (on the same team, found from match history or the peers list). Valve does not tell outside apps who is in a party in the current match.

### 6.4 Overlay window and controls

- **Window style:** borderless, transparent, always on top, no taskbar button, never takes focus. It can be placed anywhere inside the Windows work area plus Dota's own window, so with Dota full screen it reaches the bottom edge over the hidden taskbar (owner, 2026-12-21).
- **Reading keys without taking them:** the app checks key states about 30 times per second with `GetAsyncKeyState`. This is a normal Windows call, not a hook into Dota.
  - It never uses `RegisterHotKey`. That call would take Shift+Tab away from Steam, and the Steam overlay would stop opening.
- **Show hotkey (default Shift+Tab, owner):**
  - Pressing it toggles the overlay. It counts only while Dota or gcOverlay's own Options window is in front (keys are read for the whole PC, so Shift+Tab in a browser must not open it), and not while Options records a new key (owner, 2026-12-20).
  - With Options open it hides and shows the overlay preview; Options skips its own Shift+Tab focus move then. Closing Options puts the overlay back as it was, including whether clicks went through to the game. Its Options row says so under the label: "Works in game or while Options is open".
  - When opened this way, the overlay is clickable, because the Steam overlay is open and the game isn't taking input.
  - **Esc** also hides it, since Esc closes the Steam overlay too.
  - The panel has a small × button.
  - **Known limit:** the app cannot see whether the Steam overlay is open; finding out would mean hooking into the game. If the user closes Steam's overlay with its own × button, ours stays open until Esc, our ×, or the hotkey.
- **Details key (default Ctrl):**
  - While it is held and the cursor is over the overlay, the details list opens and the overlay is clickable, also when it opened automatically.
  - **The list stays with its row (owner, 2026-12-20):** it opens for the first row under the cursor while the key is held and stays with that row until the key is released, so the mouse can cross other rows to reach it and click its links. While it is open it stays in front of the overlay (also after a click on the overlay, which cannot be dragged then) and, like the overlay, never takes focus. The list is as wide as its content (the games table plus its scroll bar, or the header for a hidden profile); there is no empty space on its right, and the reasons line wraps at 616. With more games than fit (about 10 rows), the table scrolls with a thin dark scroll bar beside the Match column, never over it (owner, 2026-12-21). Every scroll bar in the app uses that style: 6 px, rounded, no arrows, gray thumb on a row-colored track. Sample players have as many games as "Games to analyze", also when it is changed while Options is open (owner, 2026-12-21). Every cell of the games table starts at its column's left edge, like the header: the ranked trophy follows the time, and the "vs same hero" column is a bar 110 x 16 starting under its header, with the percentage in white in its middle (owner, 2026-12-20).
  - **Click to open (owner, 2026-12-20):** when the overlay takes clicks (opened with the show hotkey, or the details key held over it), a click on a player opens their list, a click on the same player or anywhere else (empty overlay, the game, the desktop) closes it, and a click on another player switches to theirs. Clicks inside the list (its links) keep it open. While the details key is held its row wins; on release the clicked list comes back. A press that moves the overlay is a drag, not a click; no dragging while a list is open. Clicks elsewhere are noticed by polling the mouse button, like the keys (no hooks).
  - Holding Ctrl alone does nothing in Dota.
- **Automatic behavior (owner, 2026-12-20):** with "Show automatically in loaded match" on, the overlay opens once the match is loaded: from hero selection on, in the owner's own matches and when spectating, also when joining a game already past 0:00 (not after the game ended). It stays open until the user closes it or leaves the match; nothing hides it at 0:00. In an own match it says "Players appear right after picks" until Steam lists them, then shows each player's loading progress. It is click-through then, except while Ctrl is held. It opens once per match: a closed overlay stays closed for the rest of that match.
- **Event and custom games without a player list (owner, 2026-12-21):** Dota's feed names a custom game in `map.customgamename` (empty in normal matches; e.g. `…\dota_addons\dark_carnival` for Midway of Madness). When such a game comes without a player list (Watch Friend Live, or playing it yourself), the overlay shows "Event and custom games don't share their player list" and never asks Steam's live stats, which answer HTTP 400 for these servers (checked live on 2026-12-21). A spectated custom game that does list its players (Watch Game) is shown as before.
- **Missing game data feed (owner, 2026-12-22):** opening the overlay while the feed isn't installed (Dota 2 installed after the welcome window, or Done pressed without installing it) shows "Game data feed isn't installed: install it in Options → Data sources, then restart Dota 2" instead of an empty panel. Checked each time the overlay is opened and when Options closes. gcOverlay itself installs and runs without Dota 2 or Steam and waits in the tray.
- **Dota 2's folder:** one rule everywhere (`DotaInstallLocator.Resolve`): the folder chosen by hand while Dota 2 is really there, else the one Steam knows. So moving Dota 2 doesn't leave an old folder in use for the feed's token or its removal.
- **The game's name (owner, 2026-12-22):** every text in the app, installer and README writes it "Dota2", without a space and never "Dota" alone (first "Dota 2", changed the same day). Names such as OpenDota and Dota Plus, folder names such as "dota 2 beta", and data recorded from Dota2 or Steam stay as they are.
- **Position (owner):**
  - Default is the area the owner marked on the Steam overlay screenshot: centered horizontally, top edge at about 13% of the screen height, as wide as the options window (660 at 100% size, times the Size option; owner, 2026-12-20).
  - It goes on the monitor where the Dota window is.
  - It can be dragged while the details key is held, and the position is saved in the settings file.
  - It scales with the screen resolution and the Windows DPI setting.
- **Loading and errors:**
  - **Loading circles (owner asked):** players load one by one, and each row moves through these stages:
    1. As soon as a player is known, the hero name, nickname and three icons appear. The squares line shows a small spinning circle with "Loading games...", and each badge shows a small spinner in place of its number.
    2. When that player's games arrive, the squares and record appear, and the booster badge gets its number.
    3. The carried badge gets its number once every player has loaded, because it depends on the other players' booster scores. Only then do the party tags appear.
  - While loading, the panel header shows a spinner and "Loading players N of 9" in place of "Last 10 games".
  - If the details list is opened before a player's games arrive, it shows the same spinner and "Loading games...".
  - Each row shows its own loading state.
  - Errors are short, sit on the affected row, and retry by themselves, e.g. "OpenDota limit reached, retrying in 30 s".
  - **Limits and key problems are named (owner, 2026-12-20).** OpenDota's daily limit (its `X-Rate-Limit-Remaining-Day` header is 0) stops the retries: the row says "OpenDota daily limit reached, try again tomorrow" and the header "…add an OpenDota key in Options, or try again tomorrow". After the last retry a row keeps the reason ("OpenDota limit reached, couldn't load games"). Steam answering 401/403 shows "Steam rejected the Steam Web API key: check it in Options", 429 shows "Steam limit reached for this key, retrying"; both clear on the next answer from Steam. A STRATZ limit shows "STRATZ limit reached, using OpenDota" instead of "STRATZ unavailable".
  - The overlay never shows a stack trace.
- **Links** open the default browser.
- **Look:** follow the approved mockups (dark panel, green/red squares, grey/amber/red badges, round icons with lock corners). The real app uses each site's own small logo instead of letters.
- **Same look for every window (owner, 2026-12-20):** the overlay, options and first-run windows all have 8 px rounded corners and the same border and background; the options section buttons are bordered, with an icon and a left-aligned label.

### 6.5 Tray app, settings and first run

- **Tray icon menu:** show/hide overlay, Options, Check for updates..., quit, in that order (owner, 2026-12-20). "Check for updates..." opens Options on the Update section and presses its button; with a check already running it only switches the section. No About section anywhere: the version is shown in Options → Update (owner, 2026-12-20). The menu uses the app's dark colors (owner, 2026-12-20). Tooltips everywhere in the app (site icons, ×, party tag, "1 to 50") use the same dark look: row-gray box, thin border, light text, 4 px corners.
- **Settings file:** `%AppData%\<AppName>\settings.json`, holding the options from goal 4 and the overlay position. Keys are encrypted for the current Windows user (DPAPI). If the file is missing or broken, the defaults are used and a fresh file is written.
- **Log file:** `%LocalAppData%\<AppName>\logs\`, rolling and size-capped. It never contains API keys.
- **First-run screen:**
  - Tells the user to switch Dota to Borderless Window.
  - Explains where to get each key.
  - Has a button that installs the GSI config file. It finds Dota through Steam's registry entry and `libraryfolders.vdf`. If Dota is missing it shows an error, and the user can choose the folder by hand.
- **GSI:** the app receives GSI messages on `127.0.0.1` with a fixed port (configurable). It checks the auth token from its config file. Receiving must not need admin rights. If the port can't be used, because another program has it or Windows reserved it (Hyper-V, WSL2 and Docker reserve blocks of ports above 49152), the overlay's first notice and a red line under "Dota 2 game data feed" in Options say "Port 52790 is blocked by another program or by Windows: close that program and restart gcOverlay, or restart Windows".
- **Window icons (owner, 2026-12-22):** Options and the welcome window show the app icon (the tray icon) before their title; the overlay, its Ctrl list and hover hints have no icon, to stay small over the game.

### 6.6 Language system (prepared in v1.0, more languages in v1.1)

- All UI text comes from per-language resource files through one localization service. No hard-coded strings in views or view-models.
- The Language drop-down lists the languages found among the resource files. In v1.0 that is only **"en"**, which is also the default.
- Adding a language in v1.1 should mean adding a resource file plus small fixes, with no structural changes.

### 6.7 Update system (prepared in v1.0, full auto-update later)

- One update service, behind an interface, reading GitHub Releases of `Dimoniada/claude-dota2-gcOverlay`. Versions have two numbers, `major.minor` (section 7). Release tags look like `v1.0` and `v1.1`. They are compared as numbers, so 1.10 is newer than 1.9.
- **v1.0 behavior (Claude's call for how much is implemented):**
  - **"Check for updates..."** asks GitHub for the latest release and shows one of three results:
    - "You have the latest version".
    - "Version X is available", with a button that opens the release page in the browser.
    - "No releases yet", because the repository doesn't exist until v1.0 is published.
  - **"Autoupdate"** checked: the same check runs once each time the app starts, and a tray notification appears when a newer version exists. No timestamps are stored (stateless).
- **Later (not in v1.0):** download the installer asset from the release, verify it, and run it silently. The interface already has a place for this; v1.0's implementation reports "not supported yet".

- **Code signing flow, option A (owner, 2026-12-21):** the Certum key stays in Certum's cloud (SimplySign) and is used only on the owner's PC while logged in with a phone code; GitHub never signs. Every push still builds and tests on GitHub; a tag creates a draft release without an installer; `build/release-signed.ps1` on the owner's PC checks it runs on the tagged commit, builds and signs the app, installer and uninstaller (SHA-256, timestamped by time.certum.pl), verifies the signatures, attaches the installer to the draft and fills in its SHA-256; the owner publishes. Plan: `docs/superpowers/plans/2026-12-21-plan-4-signed-releases.md`.

### 6.8 v1.1: languages and automatic updates (owner, 2026-12-20)

**Languages**
- Russian (`ru`), Ukrainian (`uk`), Spanish for Latin America (`es`), Portuguese for Brazil (`pt-BR`) and Chinese Simplified (`zh-CN`), next to English. Hero names stay English, as most of the community uses them.
- The picker shows native names, sorted alphabetically: English, Español (Latinoamérica), Português (Brasil), Русский, Українська, 简体中文 (owner).
- The language box's text is left-aligned with a 10 px inset, and its open list is exactly as wide as the box, items starting at the same inset (owner, 2026-12-20). Other drop-downs keep centered text; every list is as wide as its box.
- The language switches live, like every option; Cancel brings the old one back everywhere (overlay, Options, tray).
- On first run the app uses the language chosen in the installer (`install_language.txt` next to the program, written by the installer, removed by the uninstaller). Without a usable choice it follows Windows' display language when it's one of these, else English. Later starts, updates and reinstalls over existing settings keep the language set in Options (owner, 2026-12-22).
- Plural forms come from the text files (`{N:p:one|few|many}`), so "1 game / 2 games" and Russian "1 игра / 2 игры / 5 игр" are right.
- Badges: Russian «бустер» / «на бусте», Ukrainian «бустер» / «на бусті» (owner). «тащат» was rejected: in Russian Dota it reads as "plays carry".
- Longer translations must fit: all buttons of a window share one width, set by the widest label (at least 84 px), and every window is checked in every language.
- The installer asks for the language first (owner, 2026-12-22): a small window titled "Language" with just "Select:" above the list (owner: no long text); same list and order as Options, preselecting Windows' display language or the previous install's choice. The whole installer then uses it. Silent installs and automatic updates never ask.

**Automatic updates (from 1.1 on; 1.0 can only notify)**
- With "Autoupdate" on: checks at start and every 6 hours while the app runs. Each check first asks the ordinary release page (`github.com/…/releases/latest`, which redirects to the latest tag and is outside the API's 60-requests-per-hour limit for unsigned requests); only when that version is newer does it ask the API for the installer's SHA-256 and the immutable flag (owner, 2026-12-21: the limit was hit, and unsigned 304 answers still count, so remembering ETags would not help). When GitHub's limit is reached, Options says "GitHub's limit reached, try again after 03:03" with the reset time GitHub sends. Debug test copies (GCO_DATA_DIR) never contact GitHub. Off: no background checks; "Check for updates..." offers **Install now** for a newer version.
- A newer version is downloaded quietly to `%LocalAppData%\gcOverlay\updates` as a `.part` file. It's installed only if the release is immutable and the file's SHA-256 equals the `digest` GitHub publishes for it (once the running app is itself signed, the installer must also carry a valid signature from the same publisher, "Open Source Developer Vladyslav Dubov"). Anything else deletes the file, is logged, and is tried again at the next check.
- It waits for a safe moment: never during a match (from loading into it until leaving it) and never while Options or the welcome window is open. Then a tray message says "Updating to X", the app starts the installer silently and exits. The installer waits for the app to close, installs over it (settings, keys and the "Start with Windows" choice are kept) and starts the new version, which says "Updated to X" and deletes the download.
- No connection or GitHub down: nothing visible, logged, tried at the next check. A download that gets no data for 60 s counts as failed. A partial download is deleted; a partial or damaged file can never be installed. If the installer itself fails, Inno Setup rolls back and the old version stays; it then has to be started by hand.

## 7. Installer (Inno Setup)

- **Follow the owner's style** in `Project CoW-Wizard.iss`: a block of `#define`s at the top, `[CustomMessages]` for all text, `PrivilegesRequired=lowest`, a renamed uninstaller, and the install log copied into the app folder.
- **Differences from the example:**
  - No service and no NSSM.
  - No bundled Java. The app is published **self-contained for win-x64**, so users install nothing else.
  - `ArchitecturesAllowed=x64compatible`, `ArchitecturesInstallIn64BitMode=x64compatible`, `MinVersion=10.0`.
  - **Theme: the installer matches the app's dark look (owner asked; Claude's pick).**
    - Use Inno Setup 7's built-in forced dark mode with the Polar style: `WizardStyle=modern dark polar`.
    - Set `WizardBackColor=#161b21`, the options window's background, so installer and app share one color.
    - No `VclStylesInno.dll`. That 2013 add-on is what the example uses, but Inno Setup 7 now has dark mode and VCL style files built in, so the extra DLL and its unload code in `[Code]` go away.
    - Dark only, not `dynamic`, because the app itself is dark only.
  - **Fallback if the built-in look doesn't match closely enough** when the installer is first built in Plan 2: load a dark `.vsf` file through `WizardStyleFile`, e.g. "Charcoal Dark Slate" from the VCL Styles collection. This needs a style whose license allows bundling it.
- **Tasks:** start with Windows (the same Run entry as the options checkbox), desktop shortcut, launch after install.
- **Uninstall:** close the running app, remove the Run entry, and remove the GSI config file from the Dota folder. Ask whether to delete settings and logs.
- **Version (owner): two numbers only, `major.minor`, e.g. `1.0`.** It is the same for app and installer and is set in one place at build time. The update check compares against it.
  - Everywhere a person sees it, it reads `1.0`: the options window, the installer, Windows' installed-apps list, the installer file name and the GitHub release tag `v1.0`.
  - Windows' own file-version fields require four numbers, so there it is padded to `1.0.0.0`. That includes the assembly and file version and Inno Setup's `VersionInfoVersion`. Inno Setup's `AppVersion` stays `1.0`.
- **Language:** English only; `[Languages]` is ready for more in v1.1.

## 8. Code quality and testing (owner: "cover code with tests, apply clean patterns")

- **Layers:**
  - A core library with no UI: player discovery, data clients, scoring, settings, localization and update logic.
  - A WPF app on top: views, view-models and window handling.
  - The core never references WPF.
- **Patterns:**
  - MVVM for the UI and dependency injection for wiring.
  - Small single-purpose services behind interfaces (player source, each data client, scorer, settings store, localizer, updater, clock, key-state reader).
  - No static state, and time comes from an injectable clock.
- **Tests:**
  - Written first (test-driven).
  - Unit tests cover the core and the view-models, using saved JSON answers from OpenDota, STRATZ, Steam, GitHub and GSI. No network is needed.
  - Window behavior (click-through, key reading, links) is wrapped behind interfaces so the logic is testable. The parts that touch Windows directly are kept thin.
- **Libraries:** free, permissive licenses only. For example, avoid FluentAssertions 8+, which became commercial.
- **Manual checks:**
  - Window behavior, first against a plain desktop window, then over Dota in Borderless Window.
  - End to end: spectate live games, and confirm that all 10 rows fill in, the links open the right profiles, and the reasons match what the profiles show.

## 9. Caching

- Player data is kept **in memory only**, for about 30 minutes. Reopening the overlay, or meeting the same player again soon, costs no new calls. Restarting the app clears it (stateless).

## 10. Build order

1. Probe tool and the owner's two test runs (6.1). **Decision point.**
2. Core library: data clients, scores, settings, localization and update services, all with tests.
3. Overlay window and controls.
4. Tray app, options window, first run, GSI install.
5. Installer.
6. Owner tests while spectating real games; tune score weights; fix bugs.
7. Owner creates `github.com/Dimoniada/claude-dota2-gcOverlay`; publish v1.0 as a GitHub release with the installer attached.
8. v1.1: more languages and bug fixes.

## 11. Left to the builder

- Project layout, libraries and internal structure (beyond C#/WPF/.NET 10 and section 8).
- Exact endpoints and fields within the listed sources, and how to detect "match data hidden".
- The score formula and starting weights, inside the signal lists above.
- Visual polish within the mockups' look.
- GSI port number, log format, resource file format.

## 12. Still open

- **Player source in the owner's own matches:** decided by the probe (6.1).
- **App name:** gcOverlay, small "g" everywhere users or Windows see it (owner, 2026-12-20).
