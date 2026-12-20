# Plan 1: Foundation and probe — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Set up the solution and build the pieces that learn who is in a match: Dota folder lookup, GSI config install, a GSI receiver, a Steam Web API client and a `console.log` reader. On top of them sits a small console "probe" that the owner runs once while spectating and once in their own match, to decide how the app finds players (design 6.1).

**Architecture:** `GcOverlay.Core` is a UI-free class library holding production code that the overlay app (Plan 2) reuses. `GcOverlay.Probe` is a thin console app over Core, with a manual composition root, that records everything it sees to a JSON Lines file. Everything is test-first with xUnit, fake HTTP handlers, temp folders and `FakeTimeProvider`.

**Tech Stack:** C# (latest), .NET 10 (`net10.0-windows`), xUnit v3, `Microsoft.Extensions.TimeProvider.Testing`, `Microsoft.Extensions.Logging` (abstractions and console), `System.Text.Json`, `System.Net.Sockets.TcpListener`.

**Spec:** `docs/superpowers/specs/2026-12-20-dota-booster-overlay-design.md` (sections 4, 5, 6.1, 6.5, 8)

**What comes next:** Plan 2 (data clients, scoring, settings, language and update services, overlay, options window, installer). It is written after the probe run, because the run gives the real GSI and Steam answers that Plan 2's parsers and tests are built on.

## Global Constraints

- Target Windows 10/11 x64 only. All projects use `net10.0-windows`. The SDK is pinned by `global.json` to `10.0.100` with `rollForward: latestFeature`.
- `Nullable` enabled, `ImplicitUsings` enabled, `TreatWarningsAsErrors` true, `LangVersion` latest. These are set once in `Directory.Build.props`.
- Never read Dota's memory, inject, hook DirectX or capture network traffic. Allowed sources: GSI, `console.log`, Steam Web API.
- GSI listens on `127.0.0.1` only, default port **52790**, and every payload is checked against the auth token.
- No admin rights are needed for anything. That is why the GSI receiver uses `TcpListener` and not `HttpListener`, which can require URL reservations.
- API keys never appear in log files, console output or exception messages.
- Libraries must have free, permissive licenses. No FluentAssertions 8+; use xUnit `Assert`.
- Stateless: the probe writes only its own `.jsonl` file and the GSI config file.
- All user-facing text is English.
- Commit messages end with the line `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Repository root: `D:\Data\Work\Vlad\Claude-Dota2-gcOverlay`. The folder `CoW-Wizard-installer-InnoSetup-example/` is the owner's reference and has its own `.git`. Never commit it; it goes into `.gitignore`.

## Review Focus

1. **Dota in a second Steam library, with escaped paths.** `libraryfolders.vdf` lists Dota under a non-default library whose path has escaped backslashes, spaces or quotes. The locator must still find `dota 2 beta`. Test in Task 2.
2. **GSI port already taken.** Another program holds port 52790. Start must fail with a clear "port … already in use" message, and the probe must report it instead of crashing. Test in Task 4.
3. **GSI request split across TCP reads.** Dota's POST may arrive in pieces, or with a lowercase `content-length` header. The body must still be read whole. Tests in Task 4.
4. **`console.log` recreated or locked.** Dota recreates the file on every start and keeps it open while writing. The reader must reset when the file shrinks, and must open it with shared read/write access. Tests in Task 7.
5. **Steam API errors and key leaks.** A bad key (403), rate limit (429) or empty answer must be recorded as an error while probing continues. The key must never appear in the recorded text. Tests in Task 6 and Task 8.

---

### Task 1: Solution scaffold and Steam ID conversions

**Files:**
- Create: `global.json`, `Directory.Build.props`, `.gitignore`, `GcOverlay.sln`
- Create: `src/GcOverlay.Core/GcOverlay.Core.csproj`, `src/GcOverlay.Core/Steam/SteamIds.cs`
- Create: `tests/GcOverlay.Core.Tests/GcOverlay.Core.Tests.csproj`, `tests/GcOverlay.Core.Tests/Steam/SteamIdsTests.cs`

**Interfaces:**
- Produces: `public static class SteamIds` in namespace `GcOverlay.Core.Steam`:
  - `const ulong IndividualBase = 76561197960265728UL`
  - `uint ToAccountId(ulong steamId64)`
  - `ulong FromAccountId(uint accountId)`
  - `bool TryParseBracketed(string? text, out ulong steamId64)`. Supports `[U:1:<account>]` (type 1, instance 1) and `[A:1:<account>:<instance>]` (type 4, the anonymous game server). The formula is `(1UL<<56) | (type<<52) | (instance<<32) | account`.

- [ ] **Step 1: Prerequisites.** Check that `dotnet --list-sdks` shows a `10.0.*` SDK. If it doesn't, stop and ask the owner to run `winget install Microsoft.DotNet.SDK.10` (it downloads from Microsoft and asks for admin once).
- [ ] **Step 2: Create the scaffold.**
  - `git init` in the repository root.
  - `.gitignore` = the standard `dotnet new gitignore` content, plus the lines `CoW-Wizard-installer-InnoSetup-example/`, `artifacts/` and `*.jsonl`.
  - `dotnet new sln -n GcOverlay`.
  - Core: `dotnet new classlib -o src/GcOverlay.Core`. Set `<TargetFramework>net10.0-windows</TargetFramework>`.
  - Tests: an xUnit v3 test project at `tests/GcOverlay.Core.Tests`.
    - Packages: `xunit.v3`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.Extensions.TimeProvider.Testing`.
    - It references Core.
  - Add both projects to the solution.
  - Delete the template `Class1.cs` and `UnitTest1.cs`.
- [ ] **Step 3: Write the failing tests** in `SteamIdsTests.cs`:

```csharp
[Fact] public void ToAccountId_strips_individual_base() => Assert.Equal(22202u, SteamIds.ToAccountId(76561197960287930UL));
[Fact] public void FromAccountId_adds_individual_base() => Assert.Equal(76561197960287930UL, SteamIds.FromAccountId(22202u));
[Theory]
[InlineData("[U:1:22202]", 76561197960287930UL)]
[InlineData("[A:1:123:1]", 90071996842377339UL)]
public void TryParseBracketed_parses_known_ids(string text, ulong expected)
{ Assert.True(SteamIds.TryParseBracketed(text, out var id)); Assert.Equal(expected, id); }
[Theory] [InlineData(null)] [InlineData("")] [InlineData("garbage")] [InlineData("[U:1:abc]")] [InlineData("[X:1:5]")]
public void TryParseBracketed_rejects_bad_input(string? text) => Assert.False(SteamIds.TryParseBracketed(text, out _));
```

- [ ] **Step 4: Run** `dotnet test --filter FullyQualifiedName~SteamIdsTests`. Expected: build error, `SteamIds` does not exist.
- [ ] **Step 5: Implement `SteamIds`** in `src/GcOverlay.Core/Steam/SteamIds.cs`, matching the Interfaces block. Use a regex for the bracketed forms.
- [ ] **Step 6: Run** `dotnet test`. Expected: all tests pass, 0 warnings.
- [ ] **Step 7: Commit** everything except the ignored paths, with the message `chore: scaffold solution; feat: Steam ID conversions` and the co-author line.

### Task 2: Find the Dota folder (VDF parser and locator)

**Files:**
- Create: `src/GcOverlay.Core/Dota/VdfNode.cs`, `src/GcOverlay.Core/Dota/VdfParser.cs`, `src/GcOverlay.Core/Dota/SteamLibraries.cs`, `src/GcOverlay.Core/Dota/IRegistryReader.cs`, `src/GcOverlay.Core/Dota/WindowsRegistryReader.cs`, `src/GcOverlay.Core/Dota/DotaInstallLocator.cs`
- Test: `tests/GcOverlay.Core.Tests/Dota/VdfParserTests.cs`, `tests/GcOverlay.Core.Tests/Dota/DotaInstallLocatorTests.cs`

**Interfaces:**
- Produces (namespace `GcOverlay.Core.Dota`):
  - `public sealed record VdfNode(string? Value, IReadOnlyDictionary<string, VdfNode> Children)`. Child keys are case-insensitive.
  - `public static class VdfParser { public static VdfNode Parse(string text); }`. Handles quoted keys and values, `{ }` nesting, the `\\` and `\"` escapes, and `//` comments. Throws `FormatException` on unbalanced braces.
  - `public static class SteamLibraries { public static IReadOnlyList<string> FindLibrariesWithApp(VdfNode root, string appId); }` reads `libraryfolders/<n>/path` where `libraryfolders/<n>/apps` contains `appId`.
  - `public interface IRegistryReader { string? ReadSteamPath(); }`. The real implementation, `WindowsRegistryReader`, reads `HKCU\Software\Valve\Steam`, value `SteamPath`.
  - `public sealed class DotaInstallLocator(IRegistryReader registry) { public const string DotaAppId = "570"; public string? FindDotaFolder(); }`. It returns `Path.GetFullPath(<library>\steamapps\common\dota 2 beta)` for the first library that lists 570 and where that folder exists, and `null` otherwise. It normalizes `/` to `\`.

- [ ] **Step 1: Write the failing tests.**
  - `VdfParserTests`:
    - `Parses_nested_blocks`: `"a" { "b" "1" }` gives `root.Children["a"].Children["b"].Value == "1"`.
    - `Unescapes_backslashes_and_quotes`: `"path" "C:\\Games\\Steam \"X\""` gives `C:\Games\Steam "X"`.
    - `Ignores_line_comments`.
    - `Throws_on_unbalanced_braces`.
    - `FindLibrariesWithApp_returns_only_libraries_listing_app`: a two-library sample where library `"1"` has path `"D:\\Steam Library"` and apps containing `"570"`. Expected result: `["D:\Steam Library"]`.
  - `DotaInstallLocatorTests`, each using a temp directory:
    - `Finds_dota_in_second_library`. The fake registry returns the temp Steam path written with forward slashes. `steamapps/libraryfolders.vdf` lists library 0 (no 570) and a temp library 1 (with 570). `lib1\steamapps\common\dota 2 beta` exists. Expected: that path.
    - `Returns_null_when_registry_has_no_steam`.
    - `Returns_null_when_libraryfolders_missing`.
    - `Returns_null_when_listed_folder_does_not_exist`.
- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~Dota`. Expected: build errors, the types don't exist yet.
- [ ] **Step 3: Implement** the six files per the Interfaces block. The parser is a small hand-written tokenizer with no library.
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** with the message `feat: locate Dota 2 install via Steam libraries`.

### Task 3: GSI config file

**Files:**
- Create: `src/GcOverlay.Core/Gsi/GsiConfig.cs`, `src/GcOverlay.Core/Gsi/GsiConfigWriter.cs`
- Test: `tests/GcOverlay.Core.Tests/Gsi/GsiConfigWriterTests.cs`

**Interfaces:**
- Produces (namespace `GcOverlay.Core.Gsi`):
  - `public sealed record GsiConfig(int Port, string Token) { public const int DefaultPort = 52790; public static GsiConfig CreateNew(int port = DefaultPort); }`. The token is 32 lowercase hex characters from `RandomNumberGenerator`.
  - `public static class GsiConfigWriter`:
    - `public const string FileName = "gamestate_integration_gcoverlay.cfg";`
    - `public static string BuildContent(GsiConfig config);`
    - `public static string Install(string dotaFolder, GsiConfig config);` writes into `<dotaFolder>\game\dota\cfg\gamestate_integration\`, creating the folder if needed, and returns the full file path.
    - `public static bool Remove(string dotaFolder);`

- [ ] **Step 1: Write the failing tests.**
  - `BuildContent_matches_exact_format`: compare against this exact text (tabs as shown, `\r\n` line ends), with port 52790 and token `abc`:

```
"gcOverlay"
{
	"uri"		"http://127.0.0.1:52790/"
	"timeout"	"5.0"
	"buffer"	"0.1"
	"throttle"	"0.5"
	"heartbeat"	"30.0"
	"data"
	{
		"provider"	"1"
		"map"		"1"
		"player"	"1"
		"hero"		"1"
		"draft"		"1"
		"abilities"	"0"
		"items"		"0"
		"wearables"	"0"
	}
	"auth"
	{
		"token"		"abc"
	}
}
```

  - `Install_creates_missing_folder_and_writes_file`: the returned path ends with `game\dota\cfg\gamestate_integration\gamestate_integration_gcoverlay.cfg`, and its content equals `BuildContent`.
  - `Install_overwrites_existing_file`.
  - `Remove_deletes_file_and_returns_true`. `Remove_returns_false_when_absent`.
  - `CreateNew_makes_32_hex_token_that_differs_each_call`.
- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~GsiConfigWriterTests`. Expected: build errors.
- [ ] **Step 3: Implement** both files.
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** with the message `feat: write and remove Dota GSI config`.

### Task 4: GSI receiver

**Files:**
- Create: `src/GcOverlay.Core/Gsi/HttpRequestReader.cs`, `src/GcOverlay.Core/Gsi/GsiListener.cs`, `src/GcOverlay.Core/Gsi/GsiListenerException.cs`
- Test: `tests/GcOverlay.Core.Tests/Gsi/HttpRequestReaderTests.cs`, `tests/GcOverlay.Core.Tests/Gsi/GsiListenerTests.cs`
- Modify: `src/GcOverlay.Core/GcOverlay.Core.csproj`: add `Microsoft.Extensions.Logging.Abstractions`, and `InternalsVisibleTo` for `GcOverlay.Core.Tests`.

**Interfaces:**
- Consumes: `GsiConfig` (Task 3).
- Produces:
  - `internal static class HttpRequestReader { public const int MaxBodyBytes = 1_048_576; public static Task<string?> ReadBodyAsync(Stream stream, CancellationToken ct); }`. It reads headers up to `\r\n\r\n`, finds `Content-Length` (case-insensitive) and reads exactly that many bytes, looping over partial reads. It returns `null` when the header is missing or invalid, the body is too large, or the stream ends early. The body is decoded as UTF-8.
  - `public sealed class GsiListener(GsiConfig config, ILogger<GsiListener> logger) : IAsyncDisposable`:
    - `public event Action<string>? PayloadReceived;` passes on the raw JSON, only when `auth.token` equals `config.Token`.
    - `public void Start();` binds `TcpListener(IPAddress.Loopback, config.Port)`. On `SocketException` with `AddressAlreadyInUse` it throws `GsiListenerException("Port {port} is already in use. Close the other program or choose another port.")`.
    - Each connection gets the reply `HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n` and is then closed, even when the token is wrong or the body is broken.
  - `public sealed class GsiListenerException(string message) : Exception(message)`.

- [ ] **Step 1: Write the failing tests.**
  - `HttpRequestReaderTests`:
    - `Reads_body_from_single_chunk`.
    - `Reads_body_delivered_one_byte_at_a_time`, using a test `TrickleStream` that returns 1 byte per `ReadAsync`.
    - `Accepts_lowercase_content_length`.
    - `Returns_null_without_content_length`.
    - `Returns_null_when_body_exceeds_max`.
    - `Returns_null_when_stream_ends_early`.
  - `GsiListenerTests`, each on a free port found with `new TcpListener(IPAddress.Loopback, 0)`:
    - `Raises_event_for_valid_token`: `HttpClient` POSTs `{"auth":{"token":"t1"},"map":{}}`. The event fires within 2 s with the same JSON, and the response is 200.
    - `Ignores_wrong_token`: the response is still 200, and no event fires within 500 ms.
    - `Start_throws_clear_error_when_port_in_use`: the port is held by another `TcpListener`. Expect `GsiListenerException` with a message containing `already in use`.
- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~Gsi`. Expected: build errors.
- [ ] **Step 3: Implement** the three files. Run the accept loop on a background task, cancelled in `DisposeAsync`. Read `auth.token` with `JsonDocument`. Broken JSON is logged at Debug and dropped.
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** with the message `feat: loopback GSI receiver with token check`.

### Task 5: GSI snapshot parser

**Files:**
- Create: `src/GcOverlay.Core/Gsi/GsiPlayer.cs`, `src/GcOverlay.Core/Gsi/GsiSnapshot.cs`, `src/GcOverlay.Core/Gsi/GsiParser.cs`
- Create fixtures (copied to the output folder): `tests/GcOverlay.Core.Tests/Fixtures/gsi/own-player-strategy.json`, `tests/GcOverlay.Core.Tests/Fixtures/gsi/spectator-ten-players.json`
- Test: `tests/GcOverlay.Core.Tests/Gsi/GsiParserTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record GsiPlayer(int Slot, int Team, ulong SteamId64, string Name, int? HeroId, string? HeroName);`. `Team` is 2 for Radiant and 3 for Dire.
  - `public sealed record GsiSnapshot(string? MatchId, string? GameState, int? ClockTime, ulong? OwnSteamId64, bool IsSpectating, IReadOnlyList<GsiPlayer> Players) { public static readonly GsiSnapshot Empty; }`
  - `public static class GsiParser { public static bool TryParse(string json, out GsiSnapshot snapshot); }`:
    - It reads `map.matchid`, `map.game_state` and `map.clock_time`.
    - Own match shape: `player.steamid` gives `OwnSteamId64`.
    - Spectator shape: `player.team2.player0..4` and `player.team3.player5..9`, each with `steamid` and `name`, and `hero.teamN.playerK` with `id` and `name`. These give `Players` sorted by slot, and `IsSpectating = true`.
    - Missing nodes become nulls or an empty list. It returns false only for JSON that doesn't parse.
- Fixture shapes follow the community-documented GSI format. Plan 2 replaces them with real captures from the probe.

- [ ] **Step 1: Create the two fixtures.**
  - `own-player-strategy.json`: `map.matchid` "8640000123", `map.game_state` "DOTA_GAMERULES_STATE_STRATEGY_TIME", `map.clock_time` -38, `player.steamid` "76561197960287930", `player.name` "You", `hero.id` 8, `hero.name` "npc_dota_hero_juggernaut".
  - `spectator-ten-players.json`: 10 players. `player5` is steamid "76561198000000005", name "x1", in team3, with `hero.team3.player5` `{ "id": 74, "name": "npc_dota_hero_invoker" }`.
- [ ] **Step 2: Write the failing tests.**
  - `Parses_own_player_strategy_time`: `OwnSteamId64 == 76561197960287930`, `IsSpectating == false`, `Players` empty, `GameState == "DOTA_GAMERULES_STATE_STRATEGY_TIME"`, `ClockTime == -38`, `MatchId == "8640000123"`.
  - `Parses_spectator_ten_players`: `IsSpectating`, `Players.Count == 10`, and `Players[5]` equals `new GsiPlayer(5, 3, 76561198000000005, "x1", 74, "npc_dota_hero_invoker")`.
  - `Empty_object_gives_empty_snapshot`.
  - `Invalid_json_returns_false`.
- [ ] **Step 3: Run** `dotnet test --filter FullyQualifiedName~GsiParserTests`. Expected: build errors.
- [ ] **Step 4: Implement** the three files with `JsonDocument`. Use `TryGetProperty` everywhere, so no exception escapes for unknown shapes.
- [ ] **Step 5: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 6: Commit** with the message `feat: parse GSI snapshots (own player and spectator)`.

### Task 6: Steam Web API client

**Files:**
- Create: `src/GcOverlay.Core/Steam/ISteamWebApi.cs`, `src/GcOverlay.Core/Steam/SteamWebApiClient.cs`, `src/GcOverlay.Core/Steam/PlayerSummary.cs`, `src/GcOverlay.Core/Steam/SteamApiException.cs`
- Create fixture: `tests/GcOverlay.Core.Tests/Fixtures/steam/player-summary-in-game.json`
- Test: `tests/GcOverlay.Core.Tests/Steam/SteamWebApiClientTests.cs`, plus the test helper `tests/GcOverlay.Core.Tests/TestDoubles/FakeHttpHandler.cs`

**Interfaces:**
- Produces:
  - `public sealed record PlayerSummary(ulong SteamId64, string PersonaName, int CommunityVisibilityState, long? TimeCreated, string? GameId, ulong? GameServerSteamId, string? LobbySteamId, string RawJson);`
  - `public interface ISteamWebApi { Task<PlayerSummary?> GetPlayerSummaryAsync(ulong steamId64, CancellationToken ct); Task<string> GetRealtimeStatsRawAsync(ulong serverSteamId, CancellationToken ct); }`
  - `public sealed class SteamWebApiClient(HttpClient http, string apiKey) : ISteamWebApi`. The URLs are exactly:
    - `https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v2/?key={key}&steamids={id}`
    - `https://api.steampowered.com/IDOTA2MatchStats_570/GetRealtimeStats/v1/?key={key}&server_steam_id={id}`
  - `public sealed class SteamApiException(int? statusCode, string message) : Exception(message) { public int? StatusCode { get; } }`. Its message never contains the key: any `key=…` text is replaced by `key=***`.

- [ ] **Step 1: Create the fixture.** `response.players[0]` has `steamid` "76561197960287930", `personaname` "You", `communityvisibilitystate` 3, `timecreated` 1300000000, `gameid` "570", `gameserversteamid` "90071996842377339".
- [ ] **Step 2: Write the failing tests.** `FakeHttpHandler` records request URIs and returns queued responses.
  - `GetPlayerSummary_calls_exact_url_and_parses_fields`: the URI equals the summaries URL with key `K-SECRET` and id `76561197960287930`. Then `GameServerSteamId == 90071996842377339`, `CommunityVisibilityState == 3`, `TimeCreated == 1300000000`.
  - `GetPlayerSummary_returns_null_for_empty_players`.
  - `GetRealtimeStatsRaw_calls_exact_url_and_returns_body`.
  - `GetRealtimeStatsRaw_returns_empty_object_text_as_is`, for a body of `{}`.
  - `Http_403_throws_SteamApiException_without_key`: `StatusCode == 403`, and `ex.Message` doesn't contain `K-SECRET`.
  - `Http_429_throws_SteamApiException_with_status`.
- [ ] **Step 3: Run** `dotnet test --filter FullyQualifiedName~SteamWebApiClientTests`. Expected: build errors.
- [ ] **Step 4: Implement** the four files. Fields that are missing in the answer become nulls.
- [ ] **Step 5: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 6: Commit** with the message `feat: Steam Web API client (summaries, realtime stats)`.

### Task 7: `console.log` reader

**Files:**
- Create: `src/GcOverlay.Core/Dota/ConsoleLogTailer.cs`
- Test: `tests/GcOverlay.Core.Tests/Dota/ConsoleLogTailerTests.cs`

**Interfaces:**
- Produces: `public sealed class ConsoleLogTailer(string path, bool startAtEnd = true) { public IReadOnlyList<string> ReadNewLines(); public static string DefaultPath(string dotaFolder); }`:
  - `DefaultPath` is `<dotaFolder>\game\dota\console.log`.
  - Each call opens the file with `FileShare.ReadWrite | FileShare.Delete`, reads from the remembered position and returns complete lines only. An unfinished last line is kept until its newline arrives.
  - When the length drops below the remembered position, it restarts at 0.
  - A missing file gives an empty list.
  - With `startAtEnd`, the first time the file is seen its existing content is skipped.

- [ ] **Step 1: Write the failing tests**, each using a temp file:
  - `Returns_appended_lines`.
  - `Holds_partial_line_until_newline`: append `abc`, which returns nothing; append `def\n`, which returns `["abcdef"]`.
  - `Restarts_after_truncation`.
  - `Missing_file_returns_empty_then_reads_when_created`. The file is created after the first call, so the reader starts at 0 for a newly created file.
  - `Reads_while_another_writer_holds_file_open`, with a writer stream opened with `FileShare.ReadWrite`.
  - `StartAtEnd_skips_existing_content`.
- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~ConsoleLogTailerTests`. Expected: build errors.
- [ ] **Step 3: Implement** `ConsoleLogTailer`.
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass.
- [ ] **Step 5: Commit** with the message `feat: tail Dota console.log safely`.

### Task 8: Probe console app and the owner's run instructions

**Files:**
- Create: `src/GcOverlay.Probe/GcOverlay.Probe.csproj` (Exe, `net10.0-windows`; references Core, `Microsoft.Extensions.Logging.Console`)
- Create: `src/GcOverlay.Probe/Program.cs`, `src/GcOverlay.Probe/ProbeOptions.cs`, `src/GcOverlay.Probe/ProbeRecorder.cs`, `src/GcOverlay.Probe/ProbeSession.cs`
- Create: `tests/GcOverlay.Probe.Tests/GcOverlay.Probe.Tests.csproj`, `tests/GcOverlay.Probe.Tests/ProbeSessionTests.cs`, `tests/GcOverlay.Probe.Tests/ProbeOptionsTests.cs`
- Create: `docs/probe-run.md`
- Modify: `GcOverlay.sln` (add both projects)

**Interfaces:**
- Consumes:
  - `DotaInstallLocator`, `WindowsRegistryReader` (Task 2)
  - `GsiConfig`, `GsiConfigWriter` (Task 3)
  - `GsiListener` (Task 4)
  - `GsiParser` (Task 5)
  - `ISteamWebApi`, `SteamWebApiClient`, `SteamApiException` (Task 6)
  - `ConsoleLogTailer` (Task 7)
  - `SteamIds.TryParseBracketed` (Task 1)
- Produces:
  - `public sealed record ProbeOptions(string? SteamKey, int Port) { public static ProbeOptions Parse(string[] args, Func<string, string?> getEnv); }`:
    - It reads `--steam-key <key>` and `--port <n>`.
    - If there is no `--steam-key`, it uses the environment variable `GCO_STEAM_KEY`.
    - The default port is `GsiConfig.DefaultPort`.
  - `public interface IProbeRecorder { void Record(string source, string payload); }`. `ProbeRecorder` writes one JSON object per line to `probe-yyyyMMdd-HHmmss.jsonl` in the working folder: `{"t":"<UTC ISO-8601>","source":"<source>","data":<payload as JSON if it parses, else as a string>}`.
  - `public sealed class ProbeSession(ISteamWebApi? steam, ConsoleLogTailer? console, IProbeRecorder recorder, TimeProvider time, string? steamKeyForRedaction)`:
    - `public void OnGsiPayload(string json);` records it under `gsi`, then parses it and remembers the own Steam ID and game state.
    - `public Task TickAsync(CancellationToken ct);` is called once per second by `Program`.
    - Every 1 s it reads new console lines. Lines matching `\[A:1:\d+:\d+\]|lobby|server|steamid` (case-insensitive) are recorded under `console`. Each new bracketed server ID found triggers one realtime call.
    - When `steam != null` and the own ID is known, it gets the summary on the first tick after the ID becomes known, then every 5 s, and records it under `steam.summary`.
    - When a server ID is known (from the summary or the console), it gets the realtime stats on the first tick after that, then every 10 s, and records them under `steam.realtime`.
    - A `SteamApiException` or `HttpRequestException` is recorded under `error` with the message, and the loop continues.
    - Every recorded payload goes through redaction (`steamKeyForRedaction` is replaced by `***`) before `Record`.

- [ ] **Step 1: Write the failing tests.** The `GcOverlay.Probe.Tests` project references Probe and Core and uses `FakeTimeProvider`, a fake `ISteamWebApi` and an in-memory `IProbeRecorder`.
  - `ProbeOptionsTests`:
    - `Reads_key_and_port_from_args`.
    - `Falls_back_to_env_key`.
    - `Defaults_port_52790`.
  - `ProbeSessionTests`:
    - `Records_gsi_then_summary_then_realtime`. The own-player GSI payload goes in, and the fake summary returns server ID 90071996842377339. Call `TickAsync` twice, advancing 1 s each time. The first three recorded sources, in order, are `gsi`, `steam.summary`, `steam.realtime`.
    - `Summary_repeats_every_5_seconds`. After the first summary, advancing 4 s with ticks gives no new summary, and advancing a 5th second gives one.
    - `No_steam_calls_without_key`. With `steam == null`, only `gsi` is recorded.
    - `Steam_error_is_recorded_and_probing_continues`. The fake throws `SteamApiException(403, …)` once, then succeeds. Expected: an `error` entry, then a `steam.summary` entry.
    - `Key_never_reaches_recorder`. The fake summary's `RawJson` contains `K-SECRET`, and no recorded payload contains it.
    - `Console_server_id_triggers_realtime_call`. A temp `console.log` gets the line `Connecting to [A:1:123:1]`, and the fake receives `GetRealtimeStatsRawAsync(90071996842377339)`.
- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~Probe`. Expected: build errors.
- [ ] **Step 3: Implement** `ProbeOptions`, `ProbeRecorder`, `ProbeSession` and `Program`. `Program` does, in order:
  1. Parse the options.
  2. Locate Dota. If it isn't found, print `Dota 2 not found. Is Steam installed?` and exit with code 1.
  3. Install the GSI config with `GsiConfig.CreateNew(port)` and print its path.
  4. Start `GsiListener`. On `GsiListenerException`, print its message and exit with code 2.
  5. Create `ConsoleLogTailer(ConsoleLogTailer.DefaultPath(dota))`.
  6. Print the instructions: `Restart Dota 2 now if it is running.`; `Optional: add -condebug to Dota's launch options.`; `Recording to <file>. Press Ctrl+C to stop.`
  7. Run `TickAsync` every second until Ctrl+C.
  8. On exit, print `Done. Send <file> to Claude.` Leave the GSI config in place, since the app reuses it.
- [ ] **Step 4: Run** `dotnet test`. Expected: all tests pass, 0 warnings.
- [ ] **Step 5: Publish** with `dotnet publish src/GcOverlay.Probe -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o artifacts/probe`. Expected: `artifacts/probe/GcOverlay.Probe.exe` exists. Run it with no Dota or Steam key on a dev box. Expected: it either prints the Dota-not-found message or installs the config and waits, with no crash.
- [ ] **Step 6: Write `docs/probe-run.md`** for the owner, in plain English, covering:
  1. Get a Steam Web API key (steamcommunity.com/dev/apikey).
  2. Optionally add `-condebug` to Dota's launch options.
  3. Start `GcOverlay.Probe.exe --steam-key <key>` and restart Dota.
  4. Spectate a live game from the draft until a minute after the horn.
  5. Play one own match from accept until a minute after the horn.
  6. Press Ctrl+C and send the `.jsonl` file.

  Note that the file holds the public Steam IDs and nicknames of the players in those matches, and never the key.
- [ ] **Step 7: Commit** with the message `feat: probe console app and run instructions`.
