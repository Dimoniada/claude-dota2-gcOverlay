using System.Text.RegularExpressions;
using GcOverlay.Core.Dota;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Steam;

namespace GcOverlay.Probe;

/// <summary>
/// Collects everything that might reveal the players of a match: GSI payloads, the owner's Steam summary
/// (every 5 s), realtime stats for a known game server (every 10 s) and interesting console.log lines.
/// <see cref="OnGsiPayload"/> may be called from any thread; <see cref="TickAsync"/> is called once per second.
/// </summary>
public sealed partial class ProbeSession(
    ISteamWebApi? steam,
    ConsoleLogTailer? console,
    IProbeRecorder recorder,
    TimeProvider time,
    string? steamKeyForRedaction)
{
    private static readonly TimeSpan SummaryInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RealtimeInterval = TimeSpan.FromSeconds(10);

    /// <summary>Game clock (seconds) up to which every GSI payload is saved; later only state or match changes are.</summary>
    private const int RecordEveryPayloadUntilClock = 120;

    private readonly Lock _gate = new();
    private readonly HashSet<ulong> _consoleServers = [];
    private ulong? _ownSteamId;
    private ulong? _serverId;
    private bool _serverFromSummary;
    private DateTimeOffset _nextSummary = DateTimeOffset.MinValue;
    private DateTimeOffset _nextRealtime = DateTimeOffset.MinValue;
    private string? _lastGameState;
    private string? _lastMatchId;

    public void OnGsiPayload(string json)
    {
        var parsed = GsiParser.TryParse(json, out var snapshot);
        if (!parsed || ShouldRecord(snapshot))
        {
            Record("gsi", json);
        }

        if (parsed && snapshot.OwnSteamId64 is { } own)
        {
            lock (_gate)
            {
                if (_ownSteamId != own)
                {
                    _ownSteamId = own;
                    _nextSummary = DateTimeOffset.MinValue;
                }
            }
        }
    }

    /// <summary>Keeps the recording small: everything until 2:00 on the game clock, after that only changes of state or match.</summary>
    private bool ShouldRecord(GsiSnapshot snapshot)
    {
        lock (_gate)
        {
            var changed = snapshot.GameState != _lastGameState || snapshot.MatchId != _lastMatchId;
            _lastGameState = snapshot.GameState;
            _lastMatchId = snapshot.MatchId;
            return changed || snapshot.ClockTime is null or <= RecordEveryPayloadUntilClock;
        }
    }

    public async Task TickAsync(CancellationToken ct)
    {
        ReadConsole();
        await MaybeGetSummaryAsync(ct).ConfigureAwait(false);
        await MaybeGetRealtimeAsync(ct).ConfigureAwait(false);
    }

    private void ReadConsole()
    {
        if (console is null)
        {
            return;
        }

        foreach (var line in console.ReadNewLines())
        {
            if (!InterestingLine().IsMatch(line))
            {
                continue;
            }

            Record("console", line);
            foreach (Match match in ServerIdText().Matches(line))
            {
                if (SteamIds.TryParseBracketed(match.Value, out var serverId) && _consoleServers.Add(serverId))
                {
                    SetServer(serverId, fromSummary: false);
                }
            }
        }
    }

    private async Task MaybeGetSummaryAsync(CancellationToken ct)
    {
        ulong own;
        lock (_gate)
        {
            if (steam is null || _ownSteamId is null || time.GetUtcNow() < _nextSummary)
            {
                return;
            }

            own = _ownSteamId.Value;
            _nextSummary = time.GetUtcNow() + SummaryInterval;
        }

        try
        {
            var summary = await steam.GetPlayerSummaryAsync(own, ct).ConfigureAwait(false);
            Record("steam.summary", summary?.RawJson ?? "null");
            if (summary?.GameServerSteamId is { } serverId)
            {
                SetServer(serverId, fromSummary: true);
            }
            else if (summary is not null)
            {
                ClearSummaryServer();
            }
        }
        catch (Exception e) when (e is SteamApiException or HttpRequestException)
        {
            Record("error", "GetPlayerSummaries: " + e.Message);
        }
    }

    private async Task MaybeGetRealtimeAsync(CancellationToken ct)
    {
        ulong serverId;
        lock (_gate)
        {
            if (steam is null || _serverId is null || time.GetUtcNow() < _nextRealtime)
            {
                return;
            }

            serverId = _serverId.Value;
            _nextRealtime = time.GetUtcNow() + RealtimeInterval;
        }

        try
        {
            Record("steam.realtime", await steam.GetRealtimeStatsRawAsync(serverId, ct).ConfigureAwait(false));
        }
        catch (Exception e) when (e is SteamApiException or HttpRequestException)
        {
            Record("error", "GetRealtimeStats: " + e.Message);
        }
    }

    private void SetServer(ulong serverId, bool fromSummary)
    {
        lock (_gate)
        {
            if (_serverId != serverId)
            {
                _serverId = serverId;
                _nextRealtime = DateTimeOffset.MinValue;
            }

            _serverFromSummary = fromSummary;
        }
    }

    /// <summary>
    /// Steam's summary no longer shows a game server, so the match it reported is over: stop asking about it.
    /// A server found in console.log is kept, because the summary may never show one (that is why the console is read).
    /// </summary>
    private void ClearSummaryServer()
    {
        lock (_gate)
        {
            if (_serverFromSummary)
            {
                _serverId = null;
                _serverFromSummary = false;
            }
        }
    }

    private void Record(string source, string payload)
    {
        if (!string.IsNullOrEmpty(steamKeyForRedaction))
        {
            payload = payload.Replace(steamKeyForRedaction, "***", StringComparison.Ordinal);
        }

        recorder.Record(source, payload);
    }

    [GeneratedRegex(@"\[A:1:\d+:\d+\]|lobby|server|steamid", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InterestingLine();

    [GeneratedRegex(@"\[A:1:\d+:\d+\]", RegexOptions.CultureInvariant)]
    private static partial Regex ServerIdText();
}
