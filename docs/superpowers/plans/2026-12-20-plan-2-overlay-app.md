# Plan 2: The overlay app — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the real app on top of Plan 1. It finds the 10 players, loads their recent games, scores booster and carried suspicion, and shows it all in a click-through overlay. It also gets a live options window, tray icon, first-run screen and an Inno Setup installer.

**Architecture:** Three layers.
- `GcOverlay.Core` (exists) gains: match tracking, stats clients, scoring, settings, localization, update and support-link services. No UI.
- `GcOverlay.Presentation` (new, no WPF) holds the view-models and the overlay's input and visibility rules, so they are unit-tested.
- `GcOverlay.App` (new, WPF) is the thin shell: windows, Win32 calls, tray and the DI composition root.

Everything is test-first, using saved JSON answers and `FakeTimeProvider`.

**Tech Stack:** C# latest, .NET 10 (`net10.0-windows`), WPF (App only), xUnit v3 on Microsoft.Testing.Platform, CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection / Logging, System.Security.Cryptography.ProtectedData (DPAPI), ZXing.Net + System.Drawing.Common (one test only), Inno Setup 7.

**Spec:** `docs/superpowers/specs/2026-12-20-dota-booster-overlay-design.md`, all sections. Probe results are in 6.1.

**Starting point:** branch `feat/plan-2-overlay-app`, cut from the tip of `feat/plan-1-foundation-probe`. Plan 1 is complete there, with 91 tests passing.

## Global Constraints

- Windows 10/11 x64 only. All projects target `net10.0-windows`, with the settings in `Directory.Build.props` (Nullable, ImplicitUsings, TreatWarningsAsErrors, LangVersion latest). The SDK is pinned by `global.json`.
- **Layers:** only `GcOverlay.App` may reference WPF or WinForms. Core and Presentation never do. Presentation references Core. App references both.
- **Allowed sources only:** GSI, Dota's reconnect file, `console.log`, Steam's `localconfig.vdf` (read-only), Steam Web API, OpenDota, STRATZ, GitHub. Never read Dota's memory, inject, hook DirectX or capture traffic. Never scrape Dotabuff; it is used for links only.
- **Keys:** never `RegisterHotKey`. Keys are read by polling `GetAsyncKeyState` about 30 times a second, and are never swallowed. The overlay never takes focus.
- **Secrets:** the Steam key, STRATZ token and OpenDota key are stored with DPAPI (CurrentUser). They never appear in logs, exception messages or URLs written to logs.
- **Keys change live:** no long-lived object holds a key as a fixed value. Clients read the current key on every request through a `Func<string?>`, so a key entered in Options is used on the next request without a restart (design goal 4).
- **Stateless:** the only files written are `%AppData%\GcOverlay\settings.json`, logs in `%LocalAppData%\GcOverlay\logs\`, and the GSI config in Dota's folder. The only registry value written is the HKCU Run entry. Caches live in memory only (player data for 30 minutes).
- **Call budget:** about 40 calls per match to the rate-limited stats sites, which are OpenDota (60 a minute, 3,000 a day on the free tier) and STRATZ.
  - Use bulk calls: one STRATZ query, or three OpenDota calls per player.
  - OpenDota also gets one benchmark call per hero not yet cached. On a cold cache the first match can pass 60 a minute; the retry path handles the 429 answers.
  - Steam calls don't count against this budget (100,000 a day). Use one `GetPlayerSummaries` call for all 10 players, and three profile calls per player.
- **UI text:** comes only from `src/GcOverlay.Presentation/Strings/en.json` through `ILocalizer`. There are no literal user-facing strings in view-models or XAML. Language is `"en"` only.
- **Version:** `1.0`, set once as `<AppVersion>1.0</AppVersion>` in `Directory.Build.props`. It is padded to `1.0.0.0` only in Windows file-version fields and Inno's `VersionInfoVersion`.
- **Libraries** (all permissive): CommunityToolkit.Mvvm (MIT), Microsoft.Extensions.DependencyInjection and Logging (MIT), System.Security.Cryptography.ProtectedData (MIT), xunit.v3 (Apache-2.0), Microsoft.Extensions.TimeProvider.Testing (MIT), ZXing.Net (Apache-2.0, tests only), System.Drawing.Common (MIT, tests only). No FluentAssertions 8+.
- **Tests:** run with `dotnet test`, using the MTP filters `--filter-class` and `--filter-method`. No test touches the network, the real registry (except the DPAPI and Run-entry round trips, which use a test-only value name), or the real Dota folder.
- **Privacy:** files in `recordings/` are never committed. Fixtures made from them replace every account ID, Steam ID, server ID and nickname with fake values.
- Commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Never push; there is no remote yet.

## Review Focus

1. **A new match starts while the old one is still loading.** Results for the old roster must never land in the new match's rows. Test in Task 8: `Results_for_a_replaced_roster_are_dropped`.
2. **OpenDota rate limit or no network partway through loading.** The affected rows show "retrying in N s" and retry by themselves, the other rows keep loading, and nothing crashes. Tests in Task 8: `Rate_limited_player_retries_after_delay`, `Other_players_finish_while_one_fails`.
3. **Settings file edited by hand or broken.** Out-of-range numbers, unknown enum text, invalid JSON, or a protected key made by another Windows user must load as clamped values or defaults with an empty key, never as a crash. Tests in Task 9.
4. **App started mid-match with an old reconnect file.** The file can name the server of a previous match. That server must be ignored, because its realtime `match_id` differs from GSI's `matchid`. Test in Task 3: `Ignores_server_whose_match_id_differs_from_gsi`.
5. **No Steam key.** Spectating still works fully. In an own match the overlay says a Steam key is needed and makes no Steam calls. Tests in Task 3 (`Own_match_without_steam_reports_needs_key`) and Task 12 (`Shows_steam_key_notice_in_own_match_without_key`).

---

## Part A: Core services (no UI)

### Task 1: Steam Web API: batch summaries, profile facts, parsed live match

**Files:**
- Modify: `src/GcOverlay.Core/Steam/ISteamWebApi.cs`, `src/GcOverlay.Core/Steam/SteamWebApiClient.cs`, `tests/GcOverlay.Probe.Tests/ProbeSessionTests.cs` (its fake `ISteamWebApi` gets the new members; the ones the probe doesn't use throw `NotSupportedException`)
- Create: `src/GcOverlay.Core/Steam/RealtimeMatch.cs`, `src/GcOverlay.Core/Steam/RealtimeStatsParser.cs`, `src/GcOverlay.Core/Steam/OwnedGames.cs`
- Create fixtures in `tests/GcOverlay.Core.Tests/Fixtures/steam/`: `realtime-strategy-ten-players.json`, `realtime-hero-selection-no-teams.json`, `player-summaries-two.json`, `steam-level.json`, `owned-games.json`, `owned-games-private.json`, `friend-list.json`
- Test: `tests/GcOverlay.Core.Tests/Steam/RealtimeStatsParserTests.cs`, extend `SteamWebApiClientTests.cs`

**Interfaces:**
- `SteamWebApiClient(HttpClient http, Func<string?> apiKey)` reads the key on every request. The existing `(HttpClient, string)` constructor stays as a shorthand for `() => apiKey`, so the probe and the existing tests don't change.
- Produces, added to `ISteamWebApi` (the existing members stay):
  - `bool HasKey { get; }`: true when the current key is non-empty. Callers check it before each call instead of holding a null client.
  - `Task<IReadOnlyList<PlayerSummary>> GetPlayerSummariesAsync(IReadOnlyCollection<ulong> steamIds, CancellationToken ct)`. Up to 100 IDs per call; it splits larger sets. Players Steam doesn't return are left out.
  - `Task<int?> GetSteamLevelAsync(ulong steamId64, CancellationToken ct)`: null when the answer has no `player_level`.
  - `Task<OwnedGames?> GetOwnedGamesAsync(ulong steamId64, CancellationToken ct)`: null when the game list is private (`response` is `{}`).
  - `Task<int?> GetFriendCountAsync(ulong steamId64, CancellationToken ct)`: null on HTTP 401 (private friend list).
  - `Task<RealtimeMatch?> GetRealtimeStatsAsync(ulong serverSteamId, CancellationToken ct)`: parsed with `RealtimeStatsParser`.
- `public sealed record OwnedGames(int GameCount, int? DotaMinutes)`. Dota is app 570, from `playtime_forever`.
- `public sealed record RealtimeMatch(ulong MatchId, int GameState, IReadOnlyList<RealtimePlayer> Players)`
- `public sealed record RealtimePlayer(uint AccountId, string Name, int TeamNumber, int TeamSlot, int HeroId)`. `HeroId` 0 means "not known yet".
- `public static class RealtimeStatsParser { public static RealtimeMatch? Parse(string json); }`. Lenient like `GsiParser`: no `match` gives null, and no `teams` gives an empty `Players`.
- URLs (on the existing base `https://api.steampowered.com/`):
  - `ISteamUser/GetPlayerSummaries/v2/?key=K&steamids=a,b,c`
  - `IPlayerService/GetSteamLevel/v1/?key=K&steamid=S`
  - `IPlayerService/GetOwnedGames/v1/?key=K&steamid=S&include_played_free_games=1&include_appinfo=0`
  - `ISteamUser/GetFriendList/v1/?key=K&steamid=S&relationship=friend`

- [ ] **Step 1: Make the realtime fixtures** from `recordings/probe-20261220-062536.jsonl`. Take one `steam.realtime` entry from strategy time (10 players) and one from hero selection (no `teams`). Keep the structure, and replace:
  - account IDs with `1001`–`1010` (`1001` is the owner);
  - names with `Player 1`–`Player 10`, except Player 3 becomes `Игрок 😀`, to cover non-ASCII names;
  - `server_steam_id` with `90071996842377339`, and `match_id` with `8000000001`.

  Write the other Steam fixtures by hand in the documented shapes, with fake IDs.
- [ ] **Step 2: Write the failing tests.**
  - `RealtimeStatsParserTests`:
    - `Parses_ten_players_with_team_and_slot`: 10 players, Player 1 has team 2 and slot 0, all `HeroId == 0`, `MatchId == 8000000001`.
    - `Keeps_non_ascii_names`.
    - `Hero_selection_answer_has_no_players`.
    - `Returns_null_for_garbage_or_missing_match`.
  - `SteamWebApiClientTests`:
    - `Summaries_are_requested_in_one_call_for_ten_ids`: the fake handler sees one URL, with `steamids=` and 10 comma-separated IDs.
    - `Summaries_split_above_100_ids`: 150 IDs give 2 calls.
    - `Steam_level_parsed`.
    - `Owned_games_reads_count_and_dota_minutes`.
    - `Owned_games_private_returns_null`.
    - `Friend_count_counts_entries`.
    - `Friend_list_401_returns_null`.
    - `Realtime_parsed_from_answer`.
    - `New_calls_never_leak_key_in_errors`: a 500 on each new call gives a `SteamApiException` whose message contains no key.
    - `Key_read_on_every_request`: change what the `Func` returns between two calls, and the second URL carries the new key. `HasKey` follows it.
- [ ] **Step 3: Run** `dotnet test --filter-class "*RealtimeStatsParserTests" --filter-class "*SteamWebApiClientTests"`. Expected: build errors, because the members don't exist yet.
- [ ] **Step 4: Implement.** Reuse the existing request helper, redaction and `Child()` guards in `SteamWebApiClient`.
- [ ] **Step 5: Run** `dotnet test`. Expected: all tests pass, 0 warnings.
- [ ] **Step 6: Commit** `feat(core): batch Steam summaries, profile facts and parsed live match`.

### Task 2: Own-match server discovery and launch-option check

**Files:**
- Create: `src/GcOverlay.Core/Dota/ReconnectFile.cs`, `src/GcOverlay.Core/Dota/ConsoleServerIds.cs`, `src/GcOverlay.Core/Dota/ServerIdWatcher.cs`, `src/GcOverlay.Core/Dota/LaunchOptions.cs`
- Modify: `src/GcOverlay.Core/Dota/IRegistryReader.cs`, `WindowsRegistryReader.cs`, `src/GcOverlay.Core/Gsi/GsiSnapshot.cs`, `GsiParser.cs`, `src/GcOverlay.Probe/ProbeSession.cs` (use `ConsoleServerIds` in place of its private regex)
- Test: `tests/GcOverlay.Core.Tests/Dota/ReconnectFileTests.cs`, `ConsoleServerIdsTests.cs`, `ServerIdWatcherTests.cs`, `LaunchOptionsTests.cs`, extend `Gsi/GsiParserTests.cs`

**Interfaces:**
- `public sealed record ReconnectInfo(ulong ServerSteamId, long Timestamp)`
- `public static class ReconnectFile`:
  - `string PathFor(string steamFolder, uint accountId)` gives `<steam>\userdata\<accountId>\570\remote\scripts\dota_local_disk_lobby_data.txt`.
  - `ReconnectInfo? TryRead(string path)` parses with `VdfParser`: `lobby/connect` is `=[A:1:N:I]`; strip the `=`, then `SteamIds.TryParseBracketed`. It returns null on a missing, locked or malformed file, and never throws.
- `public static class ConsoleServerIds { public static ulong? FindIn(string line); }` matches both `... connecting to MatchID <n> at ServerID [A:1:N:I]` and `StartWatchingGame request SteamID: [A:1:N:I]`.
- `public sealed class ServerIdWatcher(string? reconnectPath, ConsoleLogTailer? console)`:
  - `ulong? Poll()` returns the latest known server ID. The reconnect file is re-read only when its `LastWriteTimeUtc` changed. A server found in `console.log` wins only when it is newer than the file's last change.
  - It is cheap enough to call every second.
- `IRegistryReader` gains `uint? ReadActiveUserAccountId()`: `HKCU\Software\Valve\Steam\ActiveProcess`, DWORD `ActiveUser`, where 0 gives null.
- `public static class LaunchOptions { public static bool? HasCondebug(string steamFolder, uint accountId); }` reads `<steam>\userdata\<acc>\config\localconfig.vdf`, key `UserLocalConfigStore/Software/Valve/Steam/apps/570/LaunchOptions`. It returns null when the file is unreadable.
- `GsiSnapshot` gains `int? OwnHeroId`, from `hero.id` in an own match. It stays null when spectating or when the ID is 0.

- [ ] **Step 1: Write the failing tests.**
  - `ReconnectFile_reads_server_and_timestamp`, with the exact KeyValues shape from design 6.1.
  - `ReconnectFile_returns_null_for_missing_malformed_or_bad_id`.
  - `ReconnectFile_path_uses_account_folder`.
  - `ConsoleServerIds_finds_own_match_line`.
  - `ConsoleServerIds_finds_spectate_line`.
  - `ConsoleServerIds_ignores_other_lines`.
  - `Watcher_returns_server_from_reconnect_file`.
  - `Watcher_picks_up_rewritten_file`: rewrite the file and bump its write time.
  - `Watcher_falls_back_to_console_line`: no file, but a console line.
  - `Watcher_without_sources_returns_null`.
  - `LaunchOptions_detects_condebug`.
  - `LaunchOptions_false_without_flag`.
  - `LaunchOptions_null_when_file_missing`.
  - `GsiParser_reads_own_hero_id`, using the existing `own-player-strategy.json` with `hero.id` added.
- [ ] **Step 2: Run** `dotnet test --filter-class "*ReconnectFileTests"`. Expected: build errors.
- [ ] **Step 3: Implement**, then switch `ProbeSession` to `ConsoleServerIds.FindIn`. Its existing tests must stay green.
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** `feat(core): find own-match server via reconnect file, console fallback`.

### Task 3: Match tracker: roster, phases and live-match polling

**Files:**
- Create: `src/GcOverlay.Core/Match/MatchPhase.cs`, `RosterPlayer.cs`, `MatchRoster.cs`, `TrackerStatus.cs`, `MatchTracker.cs`
- Test: `tests/GcOverlay.Core.Tests/Match/MatchTrackerTests.cs`
- Modify: `tests/GcOverlay.Core.Tests/GcOverlay.Core.Tests.csproj` (add `Microsoft.Extensions.TimeProvider.Testing` back)

**Interfaces:**
- Consumes: `GsiSnapshot` (with `OwnHeroId`), `ISteamWebApi.GetRealtimeStatsAsync`, `RealtimeMatch`.
- `public enum MatchPhase { None, HeroSelection, StrategyTime, PreGame, InProgress, PostGame }` and `public static class MatchPhases { public static MatchPhase FromGsi(string? gameState); }`.
  - `STRATEGY_TIME` and `TEAM_SHOWCASE` map to StrategyTime.
  - `WAIT_FOR_MAP_TO_LOAD` and `WAIT_FOR_PLAYERS_TO_LOAD` map to None.
- `public sealed record RosterPlayer(uint AccountId, string Name, int Team, int Slot, int? HeroId, bool IsOwn)`. Team is 2 or 3.
- `public sealed record MatchRoster(string MatchId, bool IsSpectating, int? OwnTeam, IReadOnlyList<RosterPlayer> Players)`
- `public enum TrackerStatus { Idle, WaitingForPlayers, NeedsSteamKey, Ready }`
- `public sealed class MatchTracker(ISteamWebApi steam, TimeProvider time, ILogger<MatchTracker> logger)`. `steam` is never null; `steam.HasKey` is checked on every tick:
  - `void OnGsi(GsiSnapshot snapshot)`
  - `void OnServerId(ulong? serverId)`
  - `Task TickAsync(CancellationToken ct)`, called every second.
  - Events: `RosterChanged(MatchRoster)` and `PhaseChanged(MatchPhase phase, int? clockTime)`, both raised only on change, and `MatchEnded()`.
  - Property: `TrackerStatus Status`.
- **Rules:**
  - **Spectating:** the roster comes from GSI players and heroes on every payload. No Steam calls are made.
  - **Own match:**
    - Poll `GetRealtimeStatsAsync(serverId)` every **3 s** while the roster has no players, every **10 s** while some hero is unknown, then stop.
    - Accept an answer only when its `MatchId` equals GSI's `matchid`.
    - The own player is the one whose account matches GSI's own Steam ID, and `OwnTeam` is that player's team.
    - The own hero comes from `OwnHeroId` at once. Other heroes come from realtime, where 0 gives null.
    - A failed call (`SteamApiException`) is retried at the next interval.
  - **Match changes:** a new GSI `matchid`, or the phase going back to None, resets everything and raises `MatchEnded`.
  - **No Steam key:** in an own match with `steam.HasKey == false`, `Status == NeedsSteamKey` and no calls are made. As soon as a key is entered, the next tick starts polling.

- [ ] **Step 1: Write the failing tests** with a fake `ISteamWebApi` (it queues answers and counts calls) and `FakeTimeProvider`:
  - `Phase_mapping_covers_all_gsi_states`.
  - `Spectator_roster_comes_from_gsi_with_heroes`.
  - `Spectating_makes_no_steam_calls`.
  - `Own_match_polls_every_3s_until_players_appear`: advance 9 s and expect 3 calls; also expect `Status == WaitingForPlayers`.
  - `Own_match_roster_marks_own_player_and_team`.
  - `Own_hero_comes_from_gsi_immediately`.
  - `Polls_every_10s_until_heroes_then_stops`.
  - `Ignores_server_whose_match_id_differs_from_gsi`: no roster is raised.
  - `Failed_call_retried_next_interval`.
  - `New_match_id_resets_and_raises_match_ended`.
  - `Own_match_without_steam_reports_needs_key`.
  - `Steam_key_added_mid_match_starts_polling`.
  - `Roster_changed_not_raised_when_nothing_changed`.
- [ ] **Step 2: Run** `dotnet test --filter-class "*MatchTrackerTests"`. Expected: build errors.
- [ ] **Step 3: Implement** `MatchTracker` and its records.
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** `feat(core): match tracker with roster, phases and realtime polling`.

### Task 4: Hero names, site links and history-source policy

**Files:**
- Create: `src/GcOverlay.Core/Stats/HistorySite.cs`, `HistorySourcePolicy.cs`, `SiteLinks.cs`, `HeroCatalog.cs`, and `src/GcOverlay.Core/Data/heroes.json` (embedded resource)
- Test: `tests/GcOverlay.Core.Tests/Stats/HistorySourcePolicyTests.cs`, `SiteLinksTests.cs`, `HeroCatalogTests.cs`

**Interfaces:**
- `public enum HistorySite { Dotabuff, OpenDota, Stratz }`, `public enum HistoryProvider { OpenDota, Stratz }`, `public enum PerformanceBasis { SameHeroAndRank, SameHero }`
- `public sealed record HistorySource(HistoryProvider Provider, PerformanceBasis Basis, bool StratzTokenMissing)`
- `public static class HistorySourcePolicy { public static HistorySource Resolve(HistorySite site, bool hasStratzToken); }`, following design goal 4's table. Dotabuff uses STRATZ when a token is set, otherwise OpenDota. STRATZ without a token gives OpenDota with `StratzTokenMissing = true`. The basis is `SameHeroAndRank` only when the provider is STRATZ.
- `public static class SiteLinks`:
  - `SteamProfile(ulong steamId64)` gives `https://steamcommunity.com/profiles/<id>`.
  - `DotabuffPlayer(uint accountId)` gives `https://www.dotabuff.com/players/<id>`.
  - `OpenDotaPlayer(uint accountId)` gives `https://www.opendota.com/players/<id>`.
  - `Match(HistorySite site, ulong matchId)` gives `https://www.dotabuff.com/matches/<id>`, `https://www.opendota.com/matches/<id>` or `https://stratz.com/matches/<id>`.
  - `SiteName(HistorySite site)` gives `"Dotabuff"`, `"OpenDota"` or `"STRATZ"`. These are brand names, not translated text.
- `public sealed class HeroCatalog`:
  - `static HeroCatalog LoadBundled()`
  - `string? NameOf(int heroId)`
  - `void Replace(IReadOnlyDictionary<int, string> names)`, used for the in-memory refresh.
  - `static IReadOnlyDictionary<int, string> ParseOpenDotaConstants(string json)` reads `/api/constants/heroes`: keys are IDs, each with `localized_name`.
  - `heroes.json` is the flat `{ "1": "Anti-Mage", ... }`.

- [ ] **Step 1: Create `heroes.json`.** Fetch `https://api.opendota.com/api/constants/heroes` once, reduce it to `{id: localized_name}`, and commit it as an embedded resource.
- [ ] **Step 2: Write the failing tests.**
  - `Policy_follows_design_table`: a theory over all 6 combinations of site and token.
  - `Links_match_design_urls`: one assertion per method, including all 3 match sites.
  - `Bundled_catalog_has_long_names`: Keeper of the Light and Phantom Assassin are present and unshortened.
  - `Unknown_hero_returns_null`.
  - `Parses_opendota_constants`.
  - `Replace_updates_names`.
- [ ] **Step 3: Run** `dotnet test --filter-class "*HistorySourcePolicyTests"`. Expected: build errors.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 6: Commit** `feat(core): hero catalog, site links and history-source policy`.

### Task 5: OpenDota client

**Files:**
- Create: `src/GcOverlay.Core/Stats/GameRecord.cs`, `PlayerHistory.cs`, `Peer.cs`, `HistoryResult.cs`, `IHistoryClient.cs`, `StatsApiException.cs`, `RateLimitedException.cs`
- Create: `src/GcOverlay.Core/Stats/OpenDota/IOpenDotaApi.cs`, `OpenDotaClient.cs`, `OpenDotaParser.cs`, `HeroBenchmarks.cs`, `NormalMatchFilter.cs`
- Fixtures in `tests/GcOverlay.Core.Tests/Fixtures/opendota/`: `profile-public.json`, `profile-hidden.json`, `matches.json`, `wl.json`, `peers.json`, `benchmarks-hero-53.json`
- Test: `tests/GcOverlay.Core.Tests/Stats/OpenDotaClientTests.cs`, `HeroBenchmarksTests.cs`, `NormalMatchFilterTests.cs`

**Interfaces:**
- `public sealed record GameRecord(ulong MatchId, DateTimeOffset StartTime, int HeroId, bool IsRadiant, bool Won, bool IsRanked, int Kills, int Deaths, int Assists, int Gpm, int? PerformancePct, int? PartySize, long? PartyId)`
- `public sealed record PlayerHistory(uint AccountId, string? Name, int? RankTier, bool IsMatchDataPublic, int? TotalMatches, IReadOnlyList<GameRecord> Games, HistoryProvider Provider)`. Games are newest first.
- `public sealed record Peer(uint AccountId, int WithGames, int WithWins)`
- `public sealed record HistoryResult(uint AccountId, PlayerHistory? History, Exception? Error)`
- `public interface IHistoryClient { HistoryProvider Provider { get; } IAsyncEnumerable<HistoryResult> GetHistoriesAsync(IReadOnlyList<uint> accountIds, int games, CancellationToken ct); }`. Results are yielded per player as each one finishes. A failure for one player is a result with `Error` set, never a thrown exception. Only cancellation throws.
- `public class StatsApiException(string message, int? statusCode) : Exception`. `public sealed class RateLimitedException(TimeSpan retryAfter) : StatsApiException`. The message never contains a key.
- `public interface IOpenDotaApi : IHistoryClient`:
  - `Task<IReadOnlyList<Peer>> GetPeersAsync(uint accountId, int games, CancellationToken ct)`
  - `Task<IReadOnlyDictionary<int, string>> GetHeroNamesAsync(CancellationToken ct)`
- `public sealed class OpenDotaClient(HttpClient http, Func<string?> apiKey, ILogger<OpenDotaClient> logger) : IOpenDotaApi`
  - Base URL `https://api.opendota.com/api/`. The `api_key` query parameter is read on every request, and sent only when set. User-Agent is `GcOverlay/<AppVersion>`.
  - At most 3 players load at once.
  - **Calls per player:**
    - `players/{id}`: name, `rank_tier`. `profile.fh_unavailable == true` gives `IsMatchDataPublic = false`.
    - `players/{id}/wl`: `TotalMatches = win + lose`.
    - `players/{id}/matches?limit={min(games*3,150)}`, with `&project=` for each of: hero_id, kills, deaths, assists, gold_per_min, xp_per_min, last_hits, hero_damage, duration, start_time, radiant_win, player_slot, lobby_type, game_mode, party_size.
  - **Matches:** filtered by `NormalMatchFilter`, then the first `games` are kept.
    - `IsRadiant = player_slot < 128`.
    - `IsRanked = lobby_type == 7`.
  - **Peers:** `players/{id}/peers?limit={games}` gives `account_id`, `with_games`, `with_win`.
  - **Heroes:** `constants/heroes`.
  - **Errors:** HTTP 429 throws `RateLimitedException`, with `Retry-After` seconds or 30 s by default. Any other non-success gives `StatsApiException`.
- `public static class NormalMatchFilter { public static bool IsNormal(int lobbyType, int gameMode); }`: lobby type is 0 or 7, and game mode is one of {1, 2, 3, 4, 5, 16, 22}. That excludes Turbo (23), custom (15) and practice or league (lobby type 1).
- **Performance (no STRATZ), `HeroBenchmarks`:**
  - Data: `benchmarks?hero_id=X`, one call per distinct hero, cached in memory for the app's lifetime, and requested only for heroes in the analyzed games.
  - `double PercentileOf(string metric, double value)` interpolates linearly between the table's points:
    - below the first point, it scales linearly from 0;
    - above the last point, the result is 0.99.
  - `PerformancePct = round(100 × average)` over these five metrics:
    - `gold_per_min`, `xp_per_min`;
    - `kills_per_min = kills / (duration/60)`;
    - `last_hits_per_min = last_hits / (duration/60)`;
    - `hero_damage_per_min = hero_damage / (duration/60)`.
  - **Benchmark failures:** a benchmark table is cached only when it loaded successfully. If a benchmark call fails, that player's result becomes an error: `RateLimitedException` for HTTP 429, otherwise `StatsApiException`. The loader's retry path then fetches it again (Task 8). This way a history with missing performance values is never handed on or cached, and a retry only costs the tables still missing.

- [ ] **Step 1: Capture the fixtures** from the live API for public pro account `86745912`, then sanitize: personaname becomes `Pro Player`, and every steamid, avatar and profile URL gets a fake value.
  - That profile has `fh_unavailable: true`, so it becomes `profile-hidden.json`.
  - Make `profile-public.json` from the same file with `fh_unavailable: false`.
  - In `matches.json`, keep 30 rows, and set 2 rows to `game_mode` 23 and 1 row to `lobby_type` 1, so the filter is exercised.
  - `peers.json` lists 2 fake peers, `1002` and `1003`.
- [ ] **Step 2: Write the failing tests.**
  - `NormalMatchFilterTests`: a theory over the mode and lobby table above.
  - `Benchmarks_interpolate_between_points`: for hero 53's GPM, the value halfway between the 0.5 and 0.6 points gives 0.55.
  - `Benchmarks_clamp_outside_table`.
  - `History_filters_turbo_and_practice_and_takes_n`: with games = 10, expect 10 games, none of them Turbo or practice, newest first.
  - `History_maps_side_result_and_ranked`.
  - `History_reads_total_matches_and_rank_tier`.
  - `Hidden_profile_sets_match_data_not_public`.
  - `Performance_is_average_of_five_benchmark_percentiles`: computed by hand from the fixture for one row, expecting the exact integer.
  - `Benchmarks_requested_once_per_hero`: two players on the same hero give one benchmark call.
  - `Benchmark_429_makes_player_rate_limited_and_is_not_cached`: the next request fetches that table again.
  - `New_opendota_key_used_on_next_request`.
  - `Rate_limit_429_gives_rate_limited_result_with_retry_after`.
  - `Error_result_for_one_player_does_not_stop_others`.
  - `Api_key_sent_when_set_and_never_in_error_text`.
  - `Peers_parsed`.
  - `Hero_names_parsed`.
- [ ] **Step 3: Run** `dotnet test --filter-class "*OpenDotaClientTests"`. Expected: build errors.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 6: Commit** `feat(core): OpenDota history client with hero benchmarks`.

### Task 6: STRATZ client with automatic OpenDota fallback

**Files:**
- Create: `src/GcOverlay.Core/Stats/Stratz/StratzClient.cs`, `StratzQuery.cs`, `StratzParser.cs`, `src/GcOverlay.Core/Stats/FallbackHistoryClient.cs`
- Fixture: `tests/GcOverlay.Core.Tests/Fixtures/stratz/players-two.json`
- Test: `tests/GcOverlay.Core.Tests/Stats/StratzClientTests.cs`, `FallbackHistoryClientTests.cs`

**Interfaces:**
- `public sealed class StratzClient(HttpClient http, string token, double impScale) : IHistoryClient`
  - It sends **one** POST to `https://api.stratz.com/graphql` for all players, with headers `Authorization: Bearer <token>`, `User-Agent: STRATZ_API` and `Content-Type: application/json`.
- `public static class StratzQuery { public static string Build(IReadOnlyList<uint> accountIds, int games); }`. It writes one alias per player. IDs are numbers, so no text is injected. For each player:

  ```graphql
  p0: player(steamAccountId: 1001) {
    steamAccountId matchCount
    steamAccount { name isAnonymous seasonRank }
    matches(request: { take: 10, lobbyTypeIds: [0, 7], gameModeIds: [1, 2, 3, 4, 5, 16, 22] }) {
      id didRadiantWin startDateTime durationSeconds lobbyType
      players(steamAccountId: 1001) { heroId isRadiant isVictory kills deaths assists goldPerMinute imp partyId }
    }
  }
  ```

- **Mapping:**
  - `isAnonymous == true` gives `IsMatchDataPublic = false`.
  - `seasonRank` is the rank tier.
  - `matchCount` is `TotalMatches`.
  - `lobbyType == "RANKED"` (or `7`) gives `IsRanked`.
  - `PerformancePct = round(100 / (1 + exp(-imp / impScale)))`.
  - An error in the GraphQL `errors` array, or a non-success status, gives `StatsApiException`. HTTP 429 gives `RateLimitedException`.
- `public sealed class FallbackHistoryClient(IHistoryClient primary, IHistoryClient fallback, ILogger logger) : IHistoryClient`
  - If the primary fails for the whole batch (any exception, or every result an error), the same request goes to the fallback. A fallback is logged once.
  - `Provider` always reports the primary's provider. Each `PlayerHistory.Provider` says which site actually supplied it; the overlay reads that (Tasks 11 and 12).
- **Unverified fields:** STRATZ blocks unauthenticated requests, so the fixture is written from STRATZ's public schema and the first lines of the fixture file note that it was not captured from a real answer. The owner verifies it with a real token in Task 17's manual check. If the fields differ, the fallback keeps the app working, and the parser gets fixed then.

- [ ] **Step 1: Write the fixture** for 2 players. One is public with 3 matches, including one with `imp` 0 and one with `imp` 24. The other is `isAnonymous: true` with no matches.
- [ ] **Step 2: Write the failing tests.**
  - `Query_has_one_alias_per_player_with_take_and_filters`.
  - `One_request_for_all_players_with_bearer_and_user_agent`.
  - `Maps_games_side_result_ranked`.
  - `Imp_zero_maps_to_50_percent`: with `impScale` 12, `imp` 24 gives 88.
  - `Anonymous_player_is_not_public`.
  - `Graphql_errors_array_is_an_error`.
  - `Fallback_used_when_primary_throws`.
  - `Fallback_used_when_all_results_are_errors`.
  - `No_fallback_when_primary_succeeds`: the histories' `Provider` is Stratz.
  - `Fallback_histories_report_opendota_provider`.
- [ ] **Step 3: Run** `dotnet test --filter-class "*StratzClientTests"`. Expected: build errors.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 6: Commit** `feat(core): STRATZ history client with OpenDota fallback`.

### Task 7: Party detection and the two scores

**Files:**
- Create: `src/GcOverlay.Core/Scoring/Score.cs`, `Reason.cs`, `SteamFacts.cs`, `PartyLink.cs`, `PartyDetector.cs`, `ScoreWeights.cs`, `NoisyOr.cs`, `BoosterScorer.cs`, `CarriedScorer.cs`, `RankTiers.cs`
- Create: `src/GcOverlay.Core/Scoring/score-weights.json` (copied to output; read-only next to the app)
- Test: `tests/GcOverlay.Core.Tests/Scoring/PartyDetectorTests.cs`, `BoosterScorerTests.cs`, `CarriedScorerTests.cs`, `ScoreWeightsTests.cs`

**Interfaces:**
- `public sealed record Reason(string Key, IReadOnlyList<object> Args, double Strength)`. `Key` is a localization key under `reason.*`.
- `public sealed record Score(int Percent, IReadOnlyList<Reason> Reasons, bool LimitedData)`. It keeps at most 3 reasons, strongest first.
- `public sealed record SteamFacts(bool ProfilePublic, DateTimeOffset? AccountCreated, int? Level, int? GameCount, int? DotaHours, int? FriendCount)`
- `public sealed record PartyLink(uint A, uint B, int GamesTogether, int WinsTogether)`
- `public static class PartyDetector { public static IReadOnlyList<PartyLink> Find(IReadOnlyDictionary<uint, PlayerHistory> histories, IReadOnlyDictionary<uint, IReadOnlyList<Peer>> peers); }`
  - From histories: a game counts as "together" when both players' lists hold the same `MatchId` with the same `IsRadiant`, and either:
    - both have the same non-null `PartyId`, or
    - both have `PartySize > 1` in that game (one player's party alone is not enough), or
    - neither has party data and they share at least 2 such games.
  - From peers: a roster player in another roster player's peers list with `WithGames >= 2`.
  - Each pair appears once.
- `public static class RankTiers { public static string? MedalKey(int? rankTier); }` maps the tens digit 1–8 to `rank.herald` … `rank.immortal`.
- `public static class NoisyOr { public static int Combine(IEnumerable<(double Weight, double Strength)> parts); }`: `round(100 × (1 − Π(1 − w·s)))`, with each strength clamped to 0–1.
- `public sealed record ScoreWeights(...)` is loaded by `ScoreWeights.Load(string path)`. A missing or broken file falls back to `ScoreWeights.Default`, which equals the shipped JSON.
- `public sealed class BoosterScorer(ScoreWeights w, TimeProvider time) { public Score Score(PlayerHistory? history, SteamFacts? steam, IReadOnlyList<PartyLink> linksToPublicPlayers); }`
- `public sealed class CarriedScorer(ScoreWeights w) { public Score Score(uint accountId, PlayerHistory? history, IReadOnlyList<PartyLink> links, IReadOnlyDictionary<uint, Score> boosterScores, IReadOnlyDictionary<uint, string> names); }`
- **Signals and starting weights (Claude's call; design 6.3).** `clamp` means clamp to 0–1. `n` is the number of analyzed games. Win-rate signals need `n >= minGames`, which is 5. Each item is listed as `key`, weight: strength, then reason key and text.
  - **Booster:**
    - `winRate`, 0.45: `clamp((wr − 0.55) / 0.30)`. Reason `reason.record`, "{0}-{1} lately".
    - `performance`, 0.45: `clamp((avg − 60) / 25)`, needs at least 3 values. Reason `reason.performanceHigh`, "Average performance {0}%".
    - `heroPool`, 0.20: `clamp((0.5 − distinct/n) / 0.3)`, needs `n >= 8`. Reason `reason.heroPool`, "{0} heroes in {1} games".
    - `lowMatchCount`, 0.30: `clamp((1500 − total) / 1200)`, needs rank tier ≥ 50. Reason `reason.lowMatches`, "Only {0} matches at {1}".
    - `returnAfterBreak`, 0.35. Strength is 1 when the largest gap between analyzed games is ≥ 45 days and the games after it number ≥ 4 with a win rate ≥ 0.75. Reason `reason.returnAfterBreak`, "Back after {0} days, {1}-{2} since".
    - `kda`, 0.20: `clamp((avgKda − 4) / 4)`, where `kda = (k + a) / max(1, d)`. Reason `reason.kda`, "KDA {0} on average".
    - `partyShare`, 0.15: `clamp((share − 0.5) / 0.4)`, over games with a party. Reason `reason.partyShare`, "In a party in {0} of {1} games".
    - `steamNew`, 0.20: `clamp((730 − ageDays) / 670)`. Reason `reason.steamAge`, "Steam account {0} days old".
    - `steamLevel`, 0.10: `clamp((10 − level) / 10)`. Reason `reason.steamLevel`, "Steam level {0}".
    - `fewGames`, 0.10: `clamp((5 − count) / 4)`. Reason `reason.steamGames`, "{0} games on Steam".
    - `fewFriends`, 0.10: `clamp((10 − friends) / 10)`. Reason `reason.steamFriends`, "{0} Steam friends".
    - `lowDotaHours`, 0.25: `clamp((1500 − hours) / 1200)`, needs rank tier ≥ 60. Reason `reason.dotaHours`, "{0} Dota hours at {1}".
    - `partnerOfPublic`, 0.20: 1 when linked to a public roster player. Reason `reason.partnerOf`, "Frequent partner of {0}".
  - **Carried:**
    - `queuesWithBooster`, 0.60: `partnerBooster/100 × clamp(together/3)`, using the partner with the highest booster score. Reason `reason.queuesWith`, "Queues with {0} (booster {1}%)".
    - `winsWithPartner`, 0.30: `clamp((wrWith − wrWithout − 0.1) / 0.3)`, needs ≥ 3 games with and ≥ 3 without. Reason `reason.winsWith`, "{0}% wins with {1}, {2}% without".
    - `performanceLow`, 0.25: `clamp((45 − avg) / 25)`. Reason `reason.performanceLow`, "Average performance {0}%".
  - `LimitedData` is true when the profile is hidden or `n < minGames`. Rank history isn't in any chosen call, so "rank rising fast" is left out.

- [ ] **Step 1: Write `score-weights.json`** with exactly the weights and thresholds above. Test `Shipped_json_equals_defaults` loads it and compares it with `ScoreWeights.Default`.
- [ ] **Step 2: Write the failing tests.**
  - `NoisyOr_matches_formula`: `[(0.45, 1), (0.45, 1)]` gives 70.
  - `Party_found_by_shared_match_and_party_id`.
  - `Party_found_by_party_size`.
  - `Party_size_of_one_player_is_not_enough`.
  - `Two_shared_games_needed_without_party_data`.
  - `Opposite_sides_are_not_a_party`.
  - `Party_found_from_peers`.
  - `Pair_listed_once`.
  - `Ten_wins_in_ten_scores_high_with_record_reason`: at least 45, and the first reason is `reason.record` with args 10 and 0.
  - `Win_rate_ignored_below_min_games`.
  - `Average_player_scores_low`: 5-5 at 50% performance gives less than 10.
  - `Reasons_capped_at_three_strongest_first`.
  - `Hidden_profile_uses_steam_facts_and_marks_limited`.
  - `Return_after_break_detected`.
  - `Carried_by_high_booster_partner`: partner booster 90 and 3 games together give at least 54, with reason `reason.queuesWith`.
  - `Wins_with_partner_signal`.
  - `No_links_no_carried_score_from_partners`.
  - `Broken_weights_file_falls_back_to_defaults`.
- [ ] **Step 3: Run** `dotnet test --filter-class "*BoosterScorerTests"`. Expected: build errors.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 6: Commit** `feat(core): party detection, booster and carried scores`.

### Task 8: Match stats loader: cache, retries, staged updates

**Files:**
- Create: `src/GcOverlay.Core/Stats/LoadStage.cs`, `PlayerStats.cs`, `LoadRequest.cs`, `PlayerDataCache.cs`, `IHistoryClientFactory.cs`, `HistoryClientFactory.cs`, `MatchStatsLoader.cs`
- Test: `tests/GcOverlay.Core.Tests/Stats/MatchStatsLoaderTests.cs`, `PlayerDataCacheTests.cs`

**Interfaces:**
- `public enum LoadStage { Known, GamesLoaded, Complete, Failed }`
- `public sealed record PlayerStats(uint AccountId, LoadStage Stage, PlayerHistory? History, SteamFacts? Steam, Score? Booster, Score? Carried, IReadOnlyList<PartyLink> Party, string? ErrorKey, DateTimeOffset? RetryAt)`
- `public sealed record LoadRequest(MatchRoster Roster, int Games, HistorySite Site, bool HasStratzToken)`
- `public interface IHistoryClientFactory { IHistoryClient Create(HistorySource source); }`. The real one gives the OpenDota client, or `FallbackHistoryClient(Stratz, OpenDota)`.
- `public sealed class PlayerDataCache(TimeProvider time)`: in memory, 30-minute expiry.
  - Histories are keyed by `(resolved provider, accountId, games)`, where the resolved provider comes from `HistorySourcePolicy`. The same key is used to store and to look up, so a history that came through the STRATZ fallback is still found on the next reload. Steam facts are keyed by account.
  - Methods: `TryGetHistory`, `PutHistory`, `TryGetSteam`, `PutSteam`.
- `public sealed class MatchStatsLoader(IHistoryClientFactory factory, ISteamWebApi steam, IOpenDotaApi openDota, BoosterScorer booster, CarriedScorer carried, PlayerDataCache cache, TimeProvider time, ILogger<MatchStatsLoader> logger)`
  - `Task LoadAsync(LoadRequest request, IProgress<PlayerStats> progress, CancellationToken ct)`
- **Order:**
  1. Report `Known` for every player.
  2. One `GetPlayerSummariesAsync` call for all 10 gives the Steam lock and account age. Then Steam level, owned games and friend count are fetched for every player except the owner; the design lists these as booster signals for public profiles too (6.3). All Steam calls are skipped when `steam.HasKey` is false, checked at the start of each load.
  3. Stream histories from the factory's client; the cache is used first. For each player, report `GamesLoaded` with the booster score; the own player gets no scores. A player whose Steam facts arrive later is re-scored.
  4. If any player is hidden, fetch OpenDota peers for the public players.
  5. Once every player has had its first attempt, run `PartyDetector` and the carried scores on what has loaded, and report `Complete` for the players that loaded. When a retried player arrives later, run both again and report the changed players.
- **Failures:** a failed player reports `Failed` with `ErrorKey`:
  - `error.rateLimited` ("{0} limit reached, retrying in {1} s"), or
  - `error.loadFailed` ("Couldn't load games, retrying in {0} s").

  `RetryAt` is now + RetryAfter, or 30 s by default. The player is retried up to 5 times, then stays `Failed` with no `RetryAt`. Carried scores and parties don't wait for retries (step 5): a failing player must not hold back the other players' badges past the roughly 2 minutes before the overlay hides.
- **Cancellation:** cancelling `ct` (a new roster) stops all work, and nothing more is reported.

- [ ] **Step 1: Write the failing tests** with a fake client factory, fake Steam, fake OpenDota, `FakeTimeProvider`, and a recording `IProgress`:
  - `Reports_known_for_all_then_games_loaded_then_complete`.
  - `Own_player_gets_no_scores`.
  - `One_summaries_call_for_all_players`.
  - `Steam_facts_fetched_for_every_player_but_owner`.
  - `Hidden_player_gets_limited_score`.
  - `Peers_fetched_only_when_someone_is_hidden`.
  - `Carried_reported_after_first_round`.
  - `Carried_computed_after_first_round_and_updated_late`: one player fails once; the others get carried scores right away, and they update when that player arrives.
  - `Rate_limited_player_retries_after_delay`: Failed with `RetryAt` = now + 30 s; advance 30 s, then GamesLoaded.
  - `Other_players_finish_while_one_fails`.
  - `Gives_up_after_five_retries`.
  - `Results_for_a_replaced_roster_are_dropped`: cancel during the stream, and no more reports arrive.
  - `Cached_history_used_within_30_minutes`.
  - `Cache_expires_after_30_minutes`.
  - `Fallback_history_found_in_cache_on_reload`.
  - `Works_without_steam_key`: no Steam calls are made, and scores still come from history.
- [ ] **Step 2: Run** `dotnet test --filter-class "*MatchStatsLoaderTests"`. Expected: build errors.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** `feat(core): staged match stats loader with cache and retries`.

### Task 9: Settings, protected keys, the startup entry and the feed installer

**Files:**
- Create: `src/GcOverlay.Core/Settings/KeyCombo.cs`, `AppSettings.cs`, `ISecretProtector.cs`, `DpapiSecretProtector.cs`, `SettingsStore.cs`, `ISettingsService.cs`, `SettingsService.cs`, `IStartupRegistration.cs`, `RegistryStartupRegistration.cs`, `AppPaths.cs`
- Create: `src/GcOverlay.Core/Gsi/FeedStatus.cs`, `IFeedInstaller.cs`, `FeedInstaller.cs`
- Move: `src/GcOverlay.Probe/FeedFile.cs` → `src/GcOverlay.Core/Gsi/FeedFile.cs`, and `tests/GcOverlay.Probe.Tests/FeedFileTests.cs` → `tests/GcOverlay.Core.Tests/Gsi/FeedFileTests.cs`. Change the namespace; the probe keeps calling it.
- Test: `tests/GcOverlay.Core.Tests/Settings/SettingsStoreTests.cs`, `SettingsServiceTests.cs`, `DpapiSecretProtectorTests.cs`, `RegistryStartupRegistrationTests.cs`, `tests/GcOverlay.Core.Tests/Gsi/FeedInstallerTests.cs`
- Modify: `src/GcOverlay.Core/GcOverlay.Core.csproj` (add `System.Security.Cryptography.ProtectedData`)

**Interfaces:**
- `public sealed record KeyCombo(bool Ctrl, bool Shift, bool Alt, int Key)`. `Key` is a Windows virtual-key code. `static KeyCombo ShowDefault = new(false, true, false, 0x09)` is Shift+Tab.
- `public sealed record AppSettings`. Defaults are in brackets:
  - There is no "start with Windows" field. The Run entry itself is the only record of it, so the installer task and the Options checkbox can never disagree (`IStartupRegistration`).
  - `Language` ["en"]
  - `ShowHotkey` [Shift+Tab]
  - `DetailsKey` [0x11, Ctrl]
  - `AutoShow` [true]
  - `GamesToAnalyze` [10; 1–50]
  - `SizePercent` [100; 75–150]
  - `OpacityPercent` [92; 50–100]
  - `SteamApiKey` [""], `StratzToken` [""], `OpenDotaKey` [""]
  - `HistorySite` [Dotabuff]
  - `Autoupdate` [true]
  - `OverlayLeft` / `OverlayTop` [null; fractions 0–1 of the monitor work area]
  - `GsiPort` [52790]
  - `DotaFolder` [null]: the folder the user chose by hand when Dota wasn't found. It is used before the automatic lookup.
  - `AppSettings Normalize()` clamps every number and replaces an unknown language with "en".
- `public interface ISecretProtector { string Protect(string plain); string? Unprotect(string protectedText); }`. `DpapiSecretProtector` uses `ProtectedData` with CurrentUser scope and entropy `"GcOverlay.v1"`, Base64 text, and null on failure.
- `public sealed class SettingsStore(string path, ISecretProtector protector, ILogger<SettingsStore> logger)`
  - `AppSettings Load()`. A missing or broken file gives defaults and writes a fresh file. Bad fields are normalized. A key that can't be unprotected becomes "" and logs a warning without the value.
  - `void Save(AppSettings s)`.
  - On disk: camelCase JSON. Keys are written as `steamApiKeyProtected`, `stratzTokenProtected` and `openDotaKeyProtected`, never in plain text. Enums are stored as strings.
- `public interface ISettingsService { AppSettings Current { get; } event Action<AppSettings, AppSettings>? Changed; void Apply(AppSettings next); void Save(); }`. `Apply` normalizes and takes effect live (old and new are passed to `Changed`). `Save` persists `Current`. `SettingsService(SettingsStore store)` loads at construction.
- `public interface IStartupRegistration { bool IsEnabled(); void SetEnabled(bool enabled); }`. `RegistryStartupRegistration(string valueName, string exePath)` writes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `"<exe>" --autostart`. The app uses `valueName = "GcOverlay"`.
- `public static class AppPaths`:
  - `SettingsFile` = `%AppData%\GcOverlay\settings.json`
  - `LogFolder` = `%LocalAppData%\GcOverlay\logs`
  - `AppFolder` = `AppContext.BaseDirectory`
- **Feed installer (one GSI config for the whole app):**
  - `public enum FeedStatus { Installed, NotInstalled, DotaNotFound }`
  - `public interface IFeedInstaller { FeedStatus Status(); FeedStatus Reinstall(); FeedStatus InstallTo(string dotaFolder); bool? CondebugActive(); }`
  - `public sealed class FeedInstaller(GsiConfig config, ISettingsService settings, DotaInstallLocator locator, Func<string?> steamFolder, Func<uint?> ownAccountId) : IFeedInstaller`
    - The folder is `settings.Current.DotaFolder`, or else `locator.FindDotaFolder()`.
    - `Reinstall` and `InstallTo` write exactly the `config` they were given, through `FeedFile.TryInstall`. `AppRuntime` passes the same `GsiConfig` object to `GsiListener`, so the token in the file always matches the listener's.
    - `InstallTo` also stores the chosen folder in `DotaFolder`, then calls `settings.Apply` and `Save`.
    - `CondebugActive` uses `LaunchOptions.HasCondebug`.

- [ ] **Step 1: Write the failing tests** (a fake protector that reverses the string, except where noted):
  - `Missing_file_gives_defaults_and_writes_file`.
  - `Round_trip_keeps_every_field`.
  - `Broken_json_gives_defaults_and_rewrites`.
  - `Out_of_range_values_are_clamped`: games 0 → 1, games 99 → 50, opacity 20 → 50, size 500 → 150.
  - `Unknown_enum_text_falls_back_to_default`.
  - `Keys_never_written_in_plain_text`: the saved file's text doesn't contain the key.
  - `Unreadable_protected_key_becomes_empty`.
  - `Dpapi_round_trip`: real DPAPI.
  - `Dpapi_rejects_foreign_blob`.
  - `Apply_raises_changed_with_old_and_new`.
  - `Apply_normalizes`.
  - `Save_persists_current`.
  - `Startup_round_trip`: real HKCU Run, value name `GcOverlay.Test.<guid>`, deleted in `finally`.
  - `Reinstall_writes_the_listener_token`: the file in a temp Dota folder holds the given config's token and port.
  - `Install_to_chosen_folder_saves_it_and_status_uses_it`.
  - `Dota_not_found_without_folder`.
- [ ] **Step 2: Run** `dotnet test --filter-class "*SettingsStoreTests"`. Expected: build errors.
- [ ] **Step 3: Implement.** Move `FeedFile` and its tests into Core; the probe's tests must stay green.
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** `feat(core): settings with DPAPI-protected keys, startup entry and feed installer`.

### Task 10: Localization, version and update check, support links

**Files:**
- Create: `src/GcOverlay.Core/Localization/ILocalizer.cs`, `JsonLocalizer.cs`
- Create: `src/GcOverlay.Core/Updates/AppVersion.cs`, `UpdateCheck.cs`, `IUpdateService.cs`, `GitHubUpdateService.cs`
- Create: `src/GcOverlay.Core/Support/SupportLinks.cs`, `SupportLinksProvider.cs`
- Fixtures: `tests/GcOverlay.Core.Tests/Fixtures/github/release-latest.json`
- Test: `JsonLocalizerTests.cs`, `AppVersionTests.cs`, `GitHubUpdateServiceTests.cs`, `SupportLinksProviderTests.cs`, `SupportQrTests.cs`
- Modify: `tests/GcOverlay.Core.Tests/GcOverlay.Core.Tests.csproj`. Add ZXing.Net and System.Drawing.Common, and link `..\..\assets\support\*` into the output folder `support\`.

**Interfaces:**
- `public interface ILocalizer { string Language { get; } IReadOnlyList<string> Languages { get; } string Get(string key, params object[] args); }`
- `JsonLocalizer(string folder, string language, ILogger<JsonLocalizer> logger)`:
  - `Languages` lists the `*.json` file names in the folder, sorted.
  - A flat key → text map uses `string.Format` placeholders.
  - A missing key gives `[key]` and is logged once. An unknown language falls back to `"en"`.
- `public readonly record struct AppVersion(int Major, int Minor) : IComparable<AppVersion>`
  - `static bool TryParse(string? text, out AppVersion v)` accepts `1.0`, `v1.10` and `1.0.0.0` (it reads the first two parts).
  - `ToString()` gives `"1.0"`.
  - `static AppVersion Current` is read from the entry assembly's informational version.
- `public enum UpdateStatus { UpToDate, Available, NoReleases, Failed }` and `public sealed record UpdateCheck(UpdateStatus Status, AppVersion? Latest, string? ReleaseUrl)`
- `public interface IUpdateService { Task<UpdateCheck> CheckAsync(CancellationToken ct); Task InstallAsync(UpdateCheck check, CancellationToken ct); }`. In v1.0, `InstallAsync` throws `NotSupportedException`.
- `GitHubUpdateService(HttpClient http, AppVersion current)` sends `GET https://api.github.com/repos/Dimoniada/gcOverlay/releases/latest` with a User-Agent.
  - 404 gives NoReleases.
  - `tag_name` is compared with the current version; `html_url` is the release page.
  - Network errors and other statuses give Failed.
- `public sealed record SupportLinks(string? IngUrl, string? WiseUrl, byte[]? IngQr)`
- `SupportLinksProvider(HttpClient http, string bundledFolder)`:
  - `SupportLinks LoadBundled()` reads `support-link-ing.txt`, `support-link-wise.txt` and `support-qr-ing.jpg`.
  - `Task<SupportLinks> RefreshAsync(SupportLinks bundled, CancellationToken ct)` fetches each file from `https://raw.githubusercontent.com/Dimoniada/gcOverlay/main/assets/support/<file>`. Each file falls back to its bundled copy on any failure.
  - An empty or whitespace link gives null. `IngQr` is null when `IngUrl` is null.

- [ ] **Step 1: Write the failing tests.**
  - `Localizer_formats_args`.
  - `Localizer_missing_key_shows_bracketed_key`.
  - `Localizer_lists_languages_from_files`.
  - `Localizer_unknown_language_falls_back_to_en`.
  - `Version_parses_two_part_and_tag_forms`.
  - `Version_compares_numerically`: 1.10 is greater than 1.9.
  - `Version_to_string_has_two_numbers`.
  - `Update_404_means_no_releases`.
  - `Update_newer_tag_is_available_with_url`.
  - `Update_same_tag_is_up_to_date`.
  - `Update_network_error_is_failed`.
  - `Install_not_supported_in_v1`.
  - `Support_bundled_files_loaded`.
  - `Support_empty_link_hidden`.
  - `Support_qr_hidden_without_ing_link`.
  - `Support_refresh_uses_remote_when_available`.
  - `Support_refresh_falls_back_per_file`.
  - `Qr_image_encodes_exactly_the_ing_link`: decode `support\support-qr-ing.jpg` with ZXing.Net (System.Drawing bitmap → `RGBLuminanceSource` → `QRCodeReader`). Expect `Text` to equal the trimmed `support-link-ing.txt`.
- [ ] **Step 2: Run** `dotnet test --filter-class "*AppVersionTests"`. Expected: build errors.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass. If `Qr_image_encodes_exactly_the_ing_link` fails because the QR holds a different link, **stop and ask the owner** which one is right; don't edit either file on your own.
- [ ] **Step 5: Commit** `feat(core): localization, update check and support links`.

---

## Part B: The app

### Task 11: Presentation project, strings and player rows

**Files:**
- Create: `src/GcOverlay.Presentation/GcOverlay.Presentation.csproj` (references Core and CommunityToolkit.Mvvm), `Strings/en.json` (copied to output), `StringKeys.cs`
- Create: `src/GcOverlay.Presentation/Overlay/BadgeLevel.cs`, `BadgeViewModel.cs`, `SiteLinkViewModel.cs`, `GameLineViewModel.cs`, `InvestigationRowViewModel.cs`, `PlayerRowViewModel.cs`, `RelativeTime.cs`
- Create: `tests/GcOverlay.Presentation.Tests/` (xUnit v3, same setup as Core.Tests), with `Overlay/PlayerRowViewModelTests.cs`, `StringKeysTests.cs`
- Modify: `GcOverlay.sln`

**Interfaces:**
- `public static class StringKeys`: one `const string` per UI text, e.g. `HeroPending = "row.heroPending"`.
- `en.json` holds every key. It includes:
  - `row.heroPending`: "Hero shows at about 0:30"
  - `row.loadingGames`: "Loading games..."
  - `header.lastGames`: "Last {0} games"
  - `header.loadingPlayers`: "Loading players {0} of {1}"
  - `column.yourTeam`, `column.enemies`, `column.radiant`, `column.dire`
  - `details.vsSameHeroAndRank`: "vs same hero and rank"
  - `details.vsSameHero`: "vs same hero"
  - `details.solo`: "solo"
  - `details.with`: "with {0}"
  - `details.hiddenData`: "Match data hidden, score uses limited data"
  - every `reason.*` and `error.*` key from Tasks 7–8, and the `rank.*` medal names
  - `notice.needsSteamKey`: "Add a Steam Web API key in Options to see players in your own matches"
  - `notice.stratzFallback`: "STRATZ unavailable, using OpenDota"
  - all options-window and first-run texts used in Tasks 13 and 16
- `public enum BadgeLevel { Grey, Amber, Red }`. Below 30 is Grey, 30–59 is Amber, 60 and above is Red.
- `public sealed partial class BadgeViewModel : ObservableObject`: `int? Percent`, `BadgeLevel Level`, `bool IsLoading`, `bool LimitedData`.
- `public sealed record SiteLinkViewModel(string Site, string Url, bool Locked)`. The Steam lock means the Steam profile isn't public. The Dotabuff and OpenDota locks both mean `IsMatchDataPublic == false`.
- `public sealed record GameLineViewModel(string When, bool IsRanked, string Hero, bool Won, string Kda, string Gpm, string Performance, bool PerformanceGood, string Party, string LinkText, string LinkUrl)`.
  - `Performance` is `"19%"`, or `"—"` when null.
  - `PerformanceGood` is true at 50 and above.
  - `Kda` is `"12/3/9"`.
  - `When` comes from `RelativeTime.Format(start, now, localizer)`: "2 h ago", "3 d ago".
- `public sealed record InvestigationRowViewModel(string Label, string Value)`: Steam account age, Steam level, games on Steam, Dota hours, Steam friends, rank medal, and frequent partner of. Unknown values show "hidden".
- `public sealed partial class PlayerRowViewModel : ObservableObject`. Built with `PlayerRowViewModel(RosterPlayer player, HeroCatalog heroes, ILocalizer l, TimeProvider time)`, and updated with `void Update(PlayerStats stats, HistorySite site, IReadOnlyDictionary<uint, string> names)`. The performance header follows the provider that actually supplied the games: `stats.History.Provider == Stratz` gives "vs same hero and rank", and OpenDota gives "vs same hero". That way a STRATZ fallback shows the right header. Properties:
  - `HeroText`, `HeroPending`, `Nickname`
  - `IReadOnlyList<SiteLinkViewModel> Links`, in the order Steam, Dotabuff, OpenDota
  - `IReadOnlyList<bool> Squares`: at most 10, newest first
  - `RecordText` ("31-19")
  - `BadgeViewModel Booster`, `BadgeViewModel Carried`, `ShowBadges` (false for the own row)
  - `PartyText` (null, or "party")
  - `IsLoadingGames`, `ErrorText`: the localized error with seconds left, refreshed by `void Tick()`
  - `WhyText`: the top booster reasons, then the top carried reasons, localized and joined with " · "
  - `PerformanceHeader`, `IReadOnlyList<GameLineViewModel> Games`, `IReadOnlyList<InvestigationRowViewModel> Investigation`
  - `ShowInvestigation`: true when hidden and fewer than 5 games
  - `HiddenNote`: `details.hiddenData`, when hidden

- [ ] **Step 1: Write the failing tests.**
  - `Every_string_key_exists_in_en_json`: reflects over the `StringKeys` constants.
  - `Every_reason_and_error_key_used_by_core_exists`: the test holds the list of every `reason.*`, `error.*` and `rank.*` key named in Tasks 7 and 8, and each one must exist in `en.json`.
  - `Known_player_shows_hero_name_nickname_and_links_with_spinners`.
  - `Hero_pending_text_when_hero_unknown`.
  - `Long_hero_names_unchanged`.
  - `Games_loaded_fills_squares_newest_first_max_ten_and_record`.
  - `Badge_levels_split_at_30_and_60`: a theory over 29, 30, 59 and 60.
  - `Own_row_hides_badges`.
  - `Steam_lock_and_dota_locks_follow_visibility`.
  - `Match_links_follow_selected_site`: one case per site, checking both the text and the URL.
  - `Performance_header_follows_provider`.
  - `Performance_good_at_50_and_above`.
  - `Missing_performance_shows_dash`.
  - `Hidden_profile_shows_investigation_and_note`.
  - `Error_text_counts_down`: `Tick()` after 10 s shows 20 s left.
  - `Why_text_lists_top_reasons`.
- [ ] **Step 2: Run** `dotnet test --filter-class "*PlayerRowViewModelTests"`. Expected: build errors.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** `feat(presentation): player row view-model and English strings`.

### Task 12: Overlay view-model, hotkeys and visibility rules

**Files:**
- Create: `src/GcOverlay.Presentation/Input/IKeyStateReader.cs`, `HotkeyWatcher.cs`
- Create: `src/GcOverlay.Presentation/Overlay/OverlayViewModel.cs`, `SamplePlayers.cs`
- Test: `tests/GcOverlay.Presentation.Tests/Input/HotkeyWatcherTests.cs`, `Overlay/OverlayViewModelTests.cs`

**Interfaces:**
- `public interface IKeyStateReader { bool IsDown(int virtualKey); }`
- `public sealed class HotkeyWatcher(IKeyStateReader keys, Func<bool> gameInFront)`. `GetAsyncKeyState` sees keys in every app, so `ShowPressed` is raised only while `gameInFront()` is true; Shift+Tab in a browser must not open the overlay. Esc and the details key aren't gated, because they only act on an overlay that is already visible:
  - Properties: `KeyCombo ShowHotkey`, `int DetailsKey`.
  - `void Tick()`, called about 30 times a second.
  - Events: `ShowPressed` and `EscPressed`, each raised once per press on the key-down edge, never repeated while held.
  - `bool DetailsHeld`.
  - The show combo needs exactly the configured modifiers: Shift+Tab doesn't fire while Ctrl is also held.
- `public sealed partial class OverlayViewModel : ObservableObject`. Built with `OverlayViewModel(ISettingsService settings, HeroCatalog heroes, ILocalizer l, TimeProvider time)`.
  - **Bindable state:**
    - `bool Visible`, `bool Clickable`
    - `string LeftTitle`, `RightTitle`
    - `ObservableCollection<PlayerRowViewModel> LeftRows`, `RightRows`
    - `string HeaderText`, `bool HeaderLoading`
    - `PlayerRowViewModel? DetailsRow`
    - `string? Notice`
    - `double Scale` (= SizePercent/100), `double BackgroundOpacity` (= OpacityPercent/100)
    - `IRelayCommand CloseCommand`
  - **Inputs:**
    - `OnShowHotkey()`, `OnEsc()`
    - `OnDetails(bool held, PlayerRowViewModel? rowUnderCursor, bool cursorOverOverlay)`
    - `OnPhase(MatchPhase phase, int? clock)`
    - `OnRoster(MatchRoster roster)`, `OnStats(PlayerStats stats)`
    - `OnTrackerStatus(TrackerStatus status)`, `OnMatchEnded()`
    - `BeginOptionsPreview()`, `EndOptionsPreview()`
    - `Tick()`, which refreshes the error countdowns
- **Rules:**
  - The show hotkey toggles `Visible`, and while open this way the overlay is clickable. Esc or × hides it.
  - Auto show: at StrategyTime in an own match, or when a spectator roster first arrives, if `AutoShow` is on.
  - Auto hide: at InProgress, or at clock ≥ 0, but only if the overlay is visible because of auto show.
  - `Clickable` = `Visible && (openedByHotkey || (detailsHeld && cursorOverOverlay))`.
  - `DetailsRow`: while the details key is held, it opens for the row under the cursor. It changes only when the cursor moves onto a different row, so it stays open while the cursor moves down into its list. Releasing the key closes it.
  - Columns: in an own match, the own team is on the left ("Your team" and "Enemies"); spectating, Radiant (2) is left and Dire (3) is right.
  - Header: `header.loadingPlayers` while any non-own player is below GamesLoaded, then `header.lastGames` with the games setting.
  - Notice: `notice.needsSteamKey` when the tracker says NeedsSteamKey. `notice.stratzFallback` when the settings resolve to STRATZ (`HistorySourcePolicy`) but a loaded history's `Provider` is OpenDota.
  - The options preview shows the overlay with the last roster, or `SamplePlayers` if there was none, and restores the previous visibility when it ends.
  - Settings `Changed` updates `Scale` and `BackgroundOpacity` at once.

- [ ] **Step 1: Write the failing tests.**
  - `HotkeyWatcher`:
    - `Shift_tab_fires_once_per_press`.
    - `Held_combo_does_not_repeat`.
    - `Extra_modifier_blocks_combo`.
    - `Esc_fires_on_edge`.
    - `Details_held_follows_key`.
    - `Changed_hotkey_used_on_next_tick`.
    - `Show_hotkey_ignored_when_game_not_in_front`.
  - `OverlayViewModel`:
    - `Hotkey_toggles_visible_and_clickable`.
    - `Esc_and_close_hide`.
    - `Auto_shows_at_strategy_time`.
    - `Auto_show_off_keeps_hidden`.
    - `Auto_hides_at_game_start_only_if_auto_shown`.
    - `Spectator_roster_auto_shows`.
    - `Details_open_only_while_held_over_row`.
    - `Details_stay_open_while_cursor_moves_into_list`.
    - `Stratz_fallback_notice_when_history_came_from_opendota`.
    - `Held_details_over_overlay_makes_auto_shown_clickable`.
    - `Own_team_left_when_playing`.
    - `Radiant_left_when_spectating`.
    - `Header_shows_loading_count_then_last_games`.
    - `Shows_steam_key_notice_in_own_match_without_key`.
    - `Options_preview_shows_samples_and_restores`.
    - `Size_and_opacity_follow_settings_live`.
    - `Match_ended_clears_rows`.
- [ ] **Step 2: Run** `dotnet test --filter-class "*OverlayViewModelTests"`. Expected: build errors.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** `feat(presentation): overlay view-model with hotkey and visibility rules`.

### Task 13: Options view-model with live changes, Save and Cancel

**Files:**
- Create: `src/GcOverlay.Presentation/Options/OptionsSection.cs`, `OptionsViewModel.cs`
- Test: `tests/GcOverlay.Presentation.Tests/Options/OptionsViewModelTests.cs`

**Interfaces:**
- `public enum OptionsSection { General, Overlay, DataSources, Update }`
- Consumes `IFeedInstaller` and `FeedStatus` from Task 9.
- `public sealed partial class OptionsViewModel : ObservableObject`. Built with `OptionsViewModel(ISettingsService settings, IStartupRegistration startup, IUpdateService updates, IFeedInstaller feed, SupportLinks support, ILocalizer l, TimeProvider time)`.
  - **Navigation:** `OptionsSection Section`.
  - **Options:** each two-way property applies at once through `settings.Apply`:
    - `StartWithWindows`, which reads `startup.IsEnabled()` and writes `startup.SetEnabled` (it is not in `AppSettings`)
    - `Language`, `IReadOnlyList<string> Languages`
    - `string ShowHotkeyText`, `string DetailsKeyText`, `bool CapturingShowHotkey`, `bool CapturingDetailsKey`
    - `AutoShow`, `SizePercent`, `OpacityPercent`
    - `HistorySite`, `IReadOnlyList<HistorySite> Sites`
    - `Autoupdate`
  - **Games box:** `string GamesText`, `bool GamesInvalid`, `IRelayCommand GamesUpCommand`, `GamesDownCommand`, `CommitGamesCommand`.
  - **Key boxes:** `string SteamKeyText`, `StratzTokenText`, `OpenDotaKeyText`, and `IRelayCommand CommitKeysCommand`. The view runs it on LostFocus or Enter.
  - **Hints:** `bool StratzWarningVisible`, `string FeedStatusText`, `string CondebugText`, `string UpdateHint`, `bool UpdateAvailable`.
  - **Commands:** `ReinstallFeedCommand`, `IAsyncRelayCommand CheckUpdatesCommand`, `OpenReleaseCommand`, `SaveCommand`, `CancelCommand`, `OpenLinkCommand(string url)`.
  - **Support row:** `SupportLinks Support`, `bool ShowQr`.
  - **Events:** `RequestClose`, and `OpenUrl(string)`, which the view handles with the shell.
  - **Capture:** `void OnKeyCaptured(KeyCombo combo)`. Esc cancels the capture.
- **Rules (design goal 4):**
  - A snapshot of the settings and the startup state is taken at construction.
  - `GamesToAnalyze` and `HistorySite` reach `settings.Apply` only after **1 s** with no further change (debounced on the injected `TimeProvider`).
  - `GamesText` is invalid while it isn't a number in 1–50. Commit clamps it to 1–50, or sets 10 if it isn't a number.
  - Keys apply only on `CommitKeysCommand`.
  - Cancel (and × or Esc, which call it) applies the snapshot, restores the startup state, never calls `Save`, and raises `RequestClose`.
  - Save applies any pending debounced value, calls `settings.Save()` and raises `RequestClose`.
  - Reinstall and Check for updates are actions: Cancel doesn't undo them.
  - Update hint:
    - UpToDate gives "You have the latest version".
    - Available gives "Version {0} is available", with `UpdateAvailable` true.
    - NoReleases gives "No releases yet".
    - Failed gives "Couldn't check for updates".
  - `CondebugText` shows "-condebug: active" or "-condebug: not needed".

- [ ] **Step 1: Write the failing tests** (fake settings service, fake startup, fake updates, fake feed, `FakeTimeProvider`):
  - `Size_and_opacity_apply_immediately`.
  - `Checkbox_applies_immediately_and_startup_follows`.
  - `Hotkey_capture_applies_new_combo`.
  - `Esc_cancels_capture`.
  - `Games_change_applies_after_one_quiet_second`.
  - `Fast_games_changes_cause_one_apply`: ten up-clicks 100 ms apart give one `Apply` with 20.
  - `History_site_change_debounced`.
  - `Games_text_invalid_outside_1_to_50`.
  - `Commit_games_clamps_or_resets_to_10`.
  - `Keys_apply_only_on_commit`.
  - `Cancel_restores_every_option_and_startup_and_never_saves`.
  - `Save_writes_once_including_pending_debounce`.
  - `Stratz_warning_when_stratz_without_token`.
  - `Check_updates_shows_each_result`: a theory over the 4 statuses.
  - `Reinstall_not_undone_by_cancel`.
  - `Qr_hidden_without_ing_link`.
- [ ] **Step 2: Run** `dotnet test --filter-class "*OptionsViewModelTests"`. Expected: build errors.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** `feat(presentation): options view-model with live apply, save and cancel`.

### Task 14: WPF app shell: composition, tray, logging, single instance

**Files:**
- Create: `src/GcOverlay.App/GcOverlay.App.csproj` (WinExe, `UseWPF`, `UseWindowsForms`, `app.manifest` with PerMonitorV2 DPI awareness, `ApplicationIcon`; it links `..\..\assets\support\*` into the output folder `support\` with copy-to-output, so development builds have the support files too), `App.xaml`, `App.xaml.cs`, `Composition.cs`, `TrayIcon.cs`, `AppRuntime.cs`, `Assets/app.ico`
- Create: `src/GcOverlay.Core/Logging/FileLoggerProvider.cs`, `src/GcOverlay.Presentation/AppCommandLine.cs`
- Test: `tests/GcOverlay.Core.Tests/Logging/FileLoggerProviderTests.cs`, `tests/GcOverlay.Presentation.Tests/AppCommandLineTests.cs`
- Modify: `GcOverlay.sln`

**Interfaces:**
- `public sealed class FileLoggerProvider(string folder, long maxBytes, int maxFiles, Func<IEnumerable<string>> secrets) : ILoggerProvider`
  - It rolls `gcoverlay.log` → `gcoverlay.1.log` … with 1 MB per file and 3 files.
  - Every current secret value in a message is replaced with `***` before writing.
- `public sealed record AppCommandLine(bool Autostart, bool RemoveFeed)` with `static AppCommandLine Parse(string[] args)`, for `--autostart` and `--remove-feed`. Unknown arguments are ignored.
- **`AppRuntime`** (App) wires everything, with no logic of its own:
  - It loads settings and builds **one** `GsiConfig`: the port is `GsiPort`, and the token comes from the existing config file via `TryReadToken`, or is new. That same object goes to `GsiListener` and to `FeedInstaller`, so installing the feed later writes the token the listener already checks.
  - The clients get key providers that read the current settings: `() => settings.Current.SteamApiKey`, and likewise for OpenDota. `IHistoryClientFactory` reads the STRATZ token when it creates a client for each load.
  - It creates the `ServerIdWatcher` once the own account ID is known: from GSI, or from the registry's `ActiveUser` at start. It polls the watcher and `MatchTracker.TickAsync` every second.
  - It forwards tracker events to `OverlayViewModel` and starts `MatchStatsLoader.LoadAsync` per roster, cancelling the previous load. It also starts a reload when `GamesToAnalyze`, `HistorySite` or a key changes, and marshals progress to the dispatcher.
  - At start it refreshes hero names and support links, and runs the update check when Autoupdate is on, with a tray balloon if a newer version exists.
- **Single instance:** a named mutex `GcOverlay.SingleInstance`, the same name as Inno's `AppMutex`.
  - A second start signals the running copy through a named `EventWaitHandle`, `GcOverlay.ShowOptions`, and exits. The running copy then opens Options, so clicking the desktop shortcut always shows something.
  - A start without `--autostart` also opens Options. The autostart at login stays quiet in the tray.
- **`--remove-feed`:** use `DotaFolder` from the settings file if set, otherwise find Dota. Then call `GsiConfigWriter.Remove`, and exit 0 without UI and without taking the mutex. The uninstaller uses this.
- **Tray menu:** Options, Show or hide overlay, Quit. The texts come from the localizer.
- **First start** (no settings file existed): open the first-run window from Task 16.

- [ ] **Step 1: Write the failing tests.**
  - `Logger_writes_and_rolls_at_max_bytes`.
  - `Logger_keeps_max_files`.
  - `Logger_redacts_secrets`.
  - `Command_line_parses_flags`.
  - `Command_line_ignores_unknown`.
- [ ] **Step 2: Run** `dotnet test --filter-class "*FileLoggerProviderTests"`. Expected: build errors.
- [ ] **Step 3: Implement** the logger and command line, then the App project, tray and `AppRuntime`. The Dota window and placement come in Task 15; here the overlay window is a placeholder.
- [ ] **Step 4: Run** `dotnet test`, then `dotnet build src/GcOverlay.App`. Expected: all tests pass, and the build has 0 warnings.
- [ ] **Step 5: Manual check.** Run the app.
  - The tray icon appears and its menu works.
  - A second start exits, and the running copy opens Options.
  - The support files are in the build output's `support\` folder.
  - The log file is created and holds no keys.
  - `--remove-feed` removes the GSI file from a temp copy. Point it at a test folder via a debug-only environment variable `GCO_DOTA_FOLDER`.
- [ ] **Step 6: Commit** `feat(app): WPF shell with tray, logging, single instance and wiring`.

### Task 15: Overlay window

**Files:**
- Create: `src/GcOverlay.App/Overlay/OverlayWindow.xaml(.cs)`, `Overlay/Templates.xaml`, `Overlay/Converters.cs`, `Win32/NativeMethods.cs`, `Win32/WindowStyles.cs`, `Win32/AsyncKeyStateReader.cs`, `Win32/DotaWindow.cs`, `Overlay/OverlayPlacement.cs`
- Create: `src/GcOverlay.App/Assets/Icons/steam.png`, `dotabuff.png`, `opendota.png` (each site's own favicon, 32 px)
- Test: `tests/GcOverlay.Presentation.Tests/Overlay/OverlayPlacementTests.cs`. `OverlayPlacement` is pure math, so it lives in Presentation.

**Interfaces:**
- `public static class OverlayPlacement { public static Rect Default(Rect workArea, double scale); public static Rect FromSaved(Rect workArea, double left, double top, Size size); public static (double Left, double Top) ToSaved(Rect workArea, Point topLeft); }`
  - The default is centered horizontally, with the top at 13% of the height and the width at 37% of the work area, multiplied by `scale`.
  - A saved position is clamped so the window stays on screen.
  - `Rect`, `Point` and `Size` are small records defined in Presentation, not the WPF types.
- **`OverlayWindow`:**
  - `WindowStyle=None`, `AllowsTransparency=True`, `Background=Transparent`, `Topmost=True`, `ShowInTaskbar=False`, `ShowActivated=False`.
  - On `SourceInitialized`, add `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`.
  - `WS_EX_TRANSPARENT` is toggled by `OverlayViewModel.Clickable`.
- **Game in front:** `DotaWindow.IsForeground()` is true when `GetForegroundWindow` belongs to the `dota2` process. It is also true while `GCO_SAMPLE=1` is set, so the overlay can be tested on the desktop. This is the `gameInFront` that `HotkeyWatcher` receives.
- **30 Hz `DispatcherTimer`:**
  - `HotkeyWatcher.Tick()`
  - cursor test: `GetCursorPos` against the window rectangle, then a hit test for the row under the cursor
  - `OverlayViewModel.OnDetails(...)`
  - `OverlayViewModel.Tick()` once a second
- **Placement:** on the monitor of the Dota window (process `dota2`, its main window handle, then `MonitorFromWindow`), or the primary monitor. It is DPI-aware through `VisualTreeHelper.GetDpi`.
- **Drag:** while the details key is held, dragging the header moves the window, and the end position is saved as fractions through `settings.Apply` and `Save`.
- **Links:** `Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })`, only for `https://` URLs built by `SiteLinks`.
- **Look:** follow the approved final overlay mockup.
  - Dark panel, with `BackgroundOpacity` applied to the background brush only.
  - Full hero names, which wrap if needed and are never cut.
  - Round site icons, each with a lock corner when locked.
  - Squares, badges in grey, amber or red, the party tag, spinners, and the details list under the row with the performance color split at 50%. The list scrolls once it has more than 10 lines.
  - The trophy marks ranked games, the investigation table shows for hidden profiles, and an × sits in the header.

- [ ] **Step 1: Write the failing tests.**
  - `Default_is_centered_at_13_percent_and_37_percent_wide`.
  - `Scale_enlarges_default`.
  - `Saved_position_round_trips`.
  - `Saved_position_clamped_on_smaller_monitor`.
- [ ] **Step 2: Run** `dotnet test --filter-class "*OverlayPlacementTests"`. Expected: build errors.
- [ ] **Step 3: Implement** the placement math, then the window, templates and Win32 helpers. Get the three favicons from each site's own favicon URL.
- [ ] **Step 4: Run** `dotnet test` and `dotnet build`. Expected: all tests pass, 0 warnings.
- [ ] **Step 5: Manual check on the desktop, without Dota.** Start the app with `GCO_SAMPLE=1`, a debug-only switch that feeds `SamplePlayers` as a spectator roster.
  - Shift+Tab shows and hides the overlay. Another app keeps focus; check that typing still goes to it.
  - When the overlay was auto-shown, clicks pass through.
  - Holding Ctrl over a row opens the details list, the links open in the browser, and releasing Ctrl closes the list.
  - Esc and × hide the overlay.
  - The size and opacity sliders in the options window change it live.
- [ ] **Step 6: Commit** `feat(app): click-through overlay window with details list`.

### Task 16: Options window and first-run window

**Files:**
- Create: `src/GcOverlay.App/Options/OptionsWindow.xaml(.cs)`, `Options/OptionsStyles.xaml`, `FirstRun/FirstRunWindow.xaml(.cs)`, `FirstRun/FirstRunViewModel.cs` (in Presentation, with a test file `FirstRunViewModelTests.cs`)

**Interfaces:**
- `public sealed partial class FirstRunViewModel(IFeedInstaller feed, ILocalizer l)`: `BorderlessText` ("Set Dota 2 to Borderless Window: Settings → Video → Display mode"), `KeysText` (what each key is for, from design goal 4), `FeedStatusText`, `InstallFeedCommand`, `ChooseFolderCommand(string folder)` (calls `IFeedInstaller.InstallTo`, which also saves the folder), `OpenUrl` (for `https://steamcommunity.com/dev/apikey` and `https://stratz.com/api`), and `DoneCommand`.
- **`OptionsWindow` follows the look rules in design goal 4 exactly.** All sizes are in device-independent pixels, as in the mockup.
  - Background `#161b21`, with section buttons on the left: all the same size, labels on one line.
  - **Sizes:**
    - Buttons Cancel, Save, Change... and Reinstall are 84 × 30. "Check for updates..." is 176 × 30.
    - The Language and Game history data source drop-downs and the "Games to analyze" box are 84 × 30.
    - Checkboxes are 18 × 18.
    - No row is shorter than 44.
    - The window height is fixed to the tallest section, Overlay.
  - **Text and arrows:**
    - Text is centered in both directions.
    - The custom ComboBox template centers the closed text across the full width, with the arrow drawn over the right edge. Its open list items share one left edge, lined up with where the selected text starts.
    - The custom number box has stacked up and down arrows inside its right edge, each half the height. It has the tooltip "1 to 50" and a red border while `GamesInvalid`.
  - **Alignment:** one shared right margin, so every last control ends where Save ends. Slider values are right-aligned.
  - **Row content:**
    - "Show or hide overlay" and "Games to analyze" have no hint line.
    - The STRATZ warning goes under the Game history data source label when shown.
    - The Update section ends with the Support row: QR 84 × 84 on white, plus the two links, each line hidden when its link is null.
  - **Keys:** LostFocus or Enter runs `CommitKeysCommand` and `CommitGamesCommand`; × or Esc runs `CancelCommand`.
- While the options window is open, the overlay is in preview (`BeginOptionsPreview`).

- [ ] **Step 1: Write the failing tests** for `FirstRunViewModel`:
  - `Install_feed_updates_status`.
  - `Dota_not_found_offers_choose_folder`.
  - `Choose_folder_installs_there`.
  - `Links_are_the_documented_urls`.
- [ ] **Step 2: Run** `dotnet test --filter-class "*FirstRunViewModelTests"`. Expected: build errors.
- [ ] **Step 3: Implement** the view-model, then both windows and the styles.
- [ ] **Step 4: Run** `dotnet test` and `dotnet build`. Expected: all tests pass, 0 warnings.
- [ ] **Step 5: Manual check against the final options mockup**, section by section:
  - sizes, centering and the shared right edge;
  - live changes; Cancel restores everything, including the startup entry in `regedit`; Save writes;
  - the window keeps one height;
  - the QR code and links open in the browser.

  Take one screenshot per section and send them to the owner.
- [ ] **Step 6: Commit** `feat(app): options and first-run windows`.

### Task 17: Installer, release build and the owner's checks

**Files:**
- Modify: `Directory.Build.props`. Add `AppVersion` 1.0, `Version` $(AppVersion), `FileVersion` and `AssemblyVersion` $(AppVersion).0.0, `InformationalVersion` $(AppVersion), and `IncludeSourceRevisionInInformationalVersion` false. Remove the probe's own version lines.
- Create: `installer/gcOverlay.iss`, `build/build-release.ps1`, `docs/manual-checks.md`

**Interfaces:**
- **`build/build-release.ps1`:**
  1. Run `dotnet test`. Stop on any failure.
  2. Run `dotnet publish src/GcOverlay.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o artifacts/app`. `score-weights.json`, `Strings/` and `support/` are copy-to-output items, so publish places them next to the exe; check that they are there.
  3. Read `AppVersion` from `Directory.Build.props`.
  4. Run `& "C:\Program Files\Inno Setup 7\ISCC.exe" /DAppVersion=<v> installer\gcOverlay.iss`, which writes `artifacts\installer\gcOverlay-Setup-<v>.exe`.
- **`installer/gcOverlay.iss`** follows the owner's style in `CoW-Wizard-installer-InnoSetup-example/Project CoW-Wizard.iss`:
  - A `#define` block at the top, `[CustomMessages]` for all text, a renamed uninstaller as in the example, and the install log copied into the app folder.
  - **[Setup]:**
    - A new `AppId` GUID, `AppName=Dota2 gcOverlay`, `AppVersion={#AppVersion}`, `VersionInfoVersion={#AppVersion}.0.0`.
    - `PrivilegesRequired=lowest`, `DefaultDirName={localappdata}\Programs\GcOverlay`.
    - `ArchitecturesAllowed=x64compatible`, `ArchitecturesInstallIn64BitMode=x64compatible`, `MinVersion=10.0`.
    - `WizardStyle=modern dark polar`, `WizardBackColor=#161b21`.
    - `AppMutex=GcOverlay.SingleInstance`, `CloseApplications=yes`, `SetupLogging=yes`.
    - `OutputBaseFilename=gcOverlay-Setup-{#AppVersion}`.
  - **[Tasks]:** `startup` (checked), `desktopicon`. **[Registry]:** HKCU Run value `GcOverlay` = `"{app}\GcOverlay.exe" --autostart`, with `Tasks: startup` and `Flags: uninsdeletevalue`.
  - **[Run]:** launch after install (`postinstall nowait`). **[UninstallRun]:** `"{app}\GcOverlay.exe" --remove-feed` (`runhidden`, with a `RunOnceId`).
  - **[Code]:** at `usUninstall`, ask whether to delete settings and logs, and on yes delete `{userappdata}\GcOverlay` and `{localappdata}\GcOverlay\logs`. There is no VclStyles code.
  - **[Languages]:** English.
- **`docs/manual-checks.md`** is the owner's checklist:
  - Install without admin, check the dark theme, and confirm the app starts.
  - Install a newer build over it, and confirm the settings are kept.
  - Uninstall: the app closes, the Run entry and the GSI file are gone, and it asks about settings.
  - Spectate a live game: all 10 rows fill in, links open the right profiles, and the reasons match the profiles.
  - Play an own match, with and without `-condebug`: the rows appear during strategy time, and heroes fill in by about 0:30.
  - STRATZ token: enter it and confirm the rows load with "vs same hero and rank". If they don't, the overlay shows the fallback notice; send the log.

- [ ] **Step 1: Set the version in one place,** then run `dotnet build`. Expected: 0 warnings. The App exe's file version is `1.0.0.0` and its product version `1.0`.
- [ ] **Step 2: Write `build-release.ps1` and `gcOverlay.iss`,** then run `.\build\build-release.ps1`. Expected: all tests pass, and `artifacts\installer\gcOverlay-Setup-1.0.exe` exists.
- [ ] **Step 3: Install locally** from that file, as this Windows user. Expected:
  - no admin prompt and a dark wizard;
  - the app starts in the tray;
  - the Run entry exists;
  - "Dota2 gcOverlay 1.0" appears in Installed apps.

  If the dark polar look doesn't match the app closely, use the fallback in design 7, and tell the owner which style was used.
- [ ] **Step 4: Uninstall locally.** Expected: the app closes, the Run entry and the GSI file are removed, and the settings question appears.
- [ ] **Step 5: Write `docs/manual-checks.md`** and commit `build: installer, release script and manual checks`.
- [ ] **Step 6: Hand over to the owner** for the spectate, own-match and STRATZ checks in `docs/manual-checks.md`. Their results feed the bug-fix round and the tuning of score weights.
