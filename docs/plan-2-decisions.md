# Plan 2: decisions made while building, and deferred findings

Kept from the build record (the working notes are deleted after the final review). Each ruling says what was decided, why, and what it costs if wrong.

## Rulings, in the order they were made

- Task 1: Ruling: brief's test said 'Player 1 has team 2 and slot 0'; in the real recording the owner was Dire slot 0 — test asserts team 3 slot 0 from the sanitized fixture — none
- Task 1: Ruling: added internal JsonRead helpers (Core/Json) shared by SteamWebApiClient and RealtimeStatsParser instead of a second private copy — lean reuse — none
- Task 2: Ruling: ServerIdWatcher takes an optional TimeProvider (default System) so "console line seen after the file's last change" is testable — brief's signature had no clock — none
- Task 2: Ruling: probe tests used a made-up line "Connecting to [A:1:123:1]"; ConsoleServerIds matches only Dota's two real lines (checked in recordings), so the probe tests now use the real "connecting to MatchID … at ServerID" line — the probe no longer reacts to other [A:…] lines — low (diagnostic tool only)
- Task 3: Ruling: added MatchTracker.StatusChanged event (the overlay needs to hear NeedsSteamKey/Ready changes; plan only had a Status property) and MatchRoster.SameAs (records compare lists by reference) — none
- Task 3: Ruling: RosterPlayer, MatchRoster and TrackerStatus share MatchRoster.cs instead of three files — small related types — none
- Task 3: Ruling: a test-wide FakeSteamWebApi lives in Core.Tests/TestDoubles for reuse in Task 8 — none
- Task 4: Ruling: HistorySite/HistoryProvider/PerformanceBasis/HistorySource/HistorySourcePolicy share HistorySite.cs (plan listed HistorySourcePolicy.cs separately); HeroCatalog.Replace merges and ignores an empty map so a failed refresh never blanks names — none
- Task 5: Ruling: HeroBenchmarks.PercentileOf returns double? (null when the table lacks that metric); performance averages the metrics the table has — plan said double — none
- Task 5: Ruling: GameRecord/PlayerHistory/Peer/HistoryResult share PlayerHistory.cs; RateLimitedException sits in StatsApiException.cs and carries the service name (the row text needs "{0} limit reached") — none
- Task 5: Ruling: added Core/AppInfo (version without +commit, User-Agent "GcOverlay/<version>") for OpenDota now and AppVersion later — none
- Task 5: Ruling: OpenDota rows without a winner (radiant_win null) are skipped as unfinished — none
- Task 5: Ruling: fixtures use public pro account data with fake account (1002), names and match IDs; expected performance 86 for match …102 computed by hand from hero 53's table — none
- Task 6: Ruling: a player STRATZ returns as null gets an empty public history, not an error — an unknown player shouldn't retry 5 times or block the fallback decision — low
- Task 6: Ruling: STRATZ fixture and field names are UNVERIFIED (schema-based, marked in the fixture's _comment); owner verifies with a token in Task 17 — fallback keeps the app working if wrong — medium until verified
- Task 7: Ruling: BoosterScorer.Score also takes accountId and names (the partnerOf reason needs the partner's nickname) — plan signature lacked them — none
- Task 7: Ruling: medal names in reasons are TextKey args ("rank.ancient") that the presentation localizes before formatting — none
- Task 7: Ruling: KDA and party-share signals also need minGames (5), like win rate, so 1–4 games can't trigger them — low
- Task 7: Ruling: score types (Score, Reason, TextKey, SteamFacts, PartyLink) share Score.cs; RankTiers sits in NoisyOr.cs — none
- Task 8: Ruling: PlayerStats gained ErrorSource (the "{0} limit reached" text needs the service name) — none
- Task 8: Ruling: Steam facts load in parallel with the games (not before them) so rows fill faster; boosters are re-scored once both are in — none
- Task 8: Ruling: a missing Steam summary (with a key set) counts as "profile not public" (lock shown); with no key, Steam is null and no lock is shown — low
- Task 8: Ruling: peers are fetched for every public player, the owner included (the owner's peers can reveal a hidden partner) — none
- Task 8: Ruling: HistoryClientFactory and IHistoryClientFactory share HistoryClientFactory.cs; LoadRequest/LoadStage share PlayerStats.cs; loader tests repeated 5× with no flakes — none
- Task 9: Ruling: settings are read field by field (one broken field falls back without losing the keys); the file is written via a temp file + move so a crash can't leave half a file — none
- Task 9: Ruling: SettingsService.IsFirstRun (from SettingsStore.Existed) added for Task 14's first-run window; Changed fires only on a real change — none
- Task 9: Ruling: FeedInstaller.Status is Installed only when the file's token equals the listener's; InstallTo refuses a folder without game\dota (so a wrong pick can't create folders elsewhere) — none
- Task 9: Ruling: an out-of-range GsiPort resets to 52790 instead of clamping (a clamped port would silently mismatch Dota's config) — none
- Task 9: Ruling: files grouped — SecretProtection.cs (ISecretProtector + DPAPI), StartupRegistration.cs (+ AppPaths), FeedInstaller.cs (+ FeedStatus, IFeedInstaller) — none
- Task 10: Ruling: the localizer formats TextKey args itself and falls back per key to English before showing [key] — keeps view-models simple, ready for v1.1 languages — none
- Task 10: Ruling: types grouped — ILocalizer in JsonLocalizer.cs; UpdateStatus/UpdateCheck/IUpdateService in GitHubUpdateService.cs; SupportLinks in SupportLinksProvider.cs — none
- Task 11: Ruling: the details list's party column says "party" or "solo" per game, not "with <name>" — party links carry no match IDs, so per-game partners aren't known; the row's party tag tooltip names the partners — low
- Task 11: Ruling: GameLineViewModel also carries PerformancePct (the view needs it for the bar length); PlayerRowViewModel.UpdatePlayer handles roster changes such as a hero arriving later — none
- Task 11: Ruling: small row types grouped in RowParts.cs (BadgeLevel, BadgeViewModel, SiteLinkViewModel, GameLineViewModel, InvestigationRowViewModel, RelativeTime); en.json already holds all texts for Tasks 12–16 — none
- Task 12: Ruling: automatic show happens once per match — PhaseChanged repeats with every clock change, and a player who closed the overlay must not see it pop back — none
- Task 12: Ruling: during the options preview the overlay is clickable and Shift+Tab/Esc don't hide it; a phase that arrives before any roster is treated as the user's own match — low
- Task 12: Ruling: SamplePlayers uses neutral names "Player 1…10" (the mockups' nicknames resembled real people) — none
- Task 13: Ruling: OptionsViewModel takes an optional dispatch action so the 1-second debounce applies on the UI thread (a timer thread would touch WPF-bound view-models) — none
- Task 13: Ruling: Save also commits keys typed but not yet confirmed (leaving the box isn't needed before Save) — none
- Task 13: Ruling: key names ("Shift+Tab", "Ctrl") come from KeyNames and aren't localized — they're printed on keyboards the same way — low
- Task 14: Ruling: FirstRunViewModel and its tests were built here instead of Task 16 (AppRuntime shows the first-run screen); overlay/options/first-run windows are simple first versions that Tasks 15–16 replace — none
- Task 14: Ruling: WFO0003 silenced — it's a WinForms analyzer rule; this WPF app declares PerMonitorV2 in app.manifest as WPF expects — none
- Task 14: Ruling: SessionState holds the own account (from GSI) for the server watcher and the condebug check; a player load restarts only when the match or the set of players changes, not when heroes arrive — none
- Task 15: Ruling: site icons are each site's own favicon (Steam, Dotabuff) and OpenDota's logo.png (its /favicon.ico serves HTML), scaled to 64 px — per design 6.4 — none
- Task 15: Ruling: the template-based spinner was replaced by a Spinner control animated from code — WPF can't resolve named template parts for collapsed controls (crashed in the details popup); it also stops animating while hidden — none
- Task 15: Ruling: App logs unexpected UI/task errors and keeps running instead of crashing — the overlay must never take the session down — none
- Task 15: Ruling: a row with no games says "No recent normal games" instead of "0-0" (new test) — none
- Task 15: Ruling: Debug-only switches GCO_SAMPLE (sample players, hotkey without Dota) and GCO_SAMPLE_DETAILS=n (keeps row n's details open) for desktop checks; Release builds ignore them — none
- Task 16: Ruling: the options window opens next to the overlay preview (right, else left, else below — OverlayPlacement.Beside, tested) — both centered, the always-on-top preview covered the window, against design goal 4's "next to it" — none
- Task 16: Ruling: key boxes are PasswordBoxes (keys don't show on screen or in screen shares), 176 px wide like Cancel+gap+Save; they apply on leaving the box or Enter — low
- Task 16: Ruling: × glyph is right-aligned in its button so it ends exactly at Save's right edge; drop-down arrow made smaller so "Dotabuff" doesn't touch it — none
- Task 16: Ruling: Debug-only GCO_OPTIONS_SECTION / GCO_RENDER_OPTIONS / GCO_RENDER_FIRSTRUN render the windows' own pixels (no screen capture — an earlier screen capture caught the owner's desktop and was deleted) — none
- Task 17: Ruling: installer checked with a silent install/uninstall run in the owner's terminal (24/24 checks, feed file backed up and restored, test settings removed); the wizard's look and the settings question are in docs/manual-checks.md for the owner — Claude must not capture the screen — cost if wrong: a visual flaw in the wizard found later.
- Final: Ruling: reviewer's "Declined to judge" items (layout pixels, STRATZ field names, weight values, cold-cache OpenDota burst, wizard look, FPS, make-icon tool, fixtures, Plan 1 code) — all are covered by the owner's manual checks or are accepted design choices — cost if wrong: found during manual checks

## Fixed after the final review

- C1 (Win32/ hidden by .gitignore) — fresh-clone build failed (reviewer) -> 0 errors after commit eec9694
- C2 (own-match roster raised on a pool thread) — Roster_from_steam_arrives_on_the_callers_thread RED(9 vs 12)->GREEN, Core 321/321
- I1 (auto-show re-armed by first roster) — Closed_overlay_stays_closed_when_the_own_roster_arrives_later RED->GREEN, Presentation 137/137
- I2 (Steam failure cached as hidden) — Failed_summaries_call_leaves_steam_unknown_and_retries_next_load + Failed_profile_calls_are_not_cached RED->GREEN, Core 323/323
- I4 (None/loading state resets the match) — recordings show no mid-match loading state (WAIT_FOR_PLAYERS_TO_LOAD only before the draft), fixed anyway for reconnects: Loading_state_inside_the_same_match_changes_nothing RED->GREEN, Core 324/324
- I5 (partly broken weights file stops scoring) — Misspelled_signal_falls_back_to_its_default_and_keeps_the_rest + Min_games_below_one_is_raised_to_one RED->GREEN, suite 487/487
- I3 (Run entry from Options left after uninstall) — install-check -StartupFromOptions RED ("Run entry left behind": True) -> GREEN 26/26 signed, 25/25 unsigned
- (found while verifying I3) signed uninstaller could not run: unins000.msg was not renamed with the .exe/.dat — same install checks RED -> GREEN

## Deferred small findings (not fixed)

- stats reports already queued before Cancel can land on a row also in the new match (guard Progress with _loadCts == cts)
- STRATZ partial errors — a null alias named in errors[] becomes an empty public history, cached 30 min
- peers are not cached; Cancel in Options can re-issue up to 10 OpenDota peer calls
- Cancel restores the overlay position in memory but a drag already saved it to disk
- slider drags re-run Update on every row; only needed when the history site changes
- countdowns and key polling freeze while a realtime call hangs (up to 15 s)
- party "with whom" could be derived from shared match IDs among players in the match
- feed status checks the token, not the port; DotaFolder from settings used without LooksLikeDota
- PartyDetector ToDictionary throws on a duplicate match row
- support QR can come from the bundle while the ING link comes from GitHub
- installer has no AppMutex (the uninstaller closes the app itself; setup relies on CloseApplications)
