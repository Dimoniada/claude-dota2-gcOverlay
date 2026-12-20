using GcOverlay.Core.Gsi;
using GcOverlay.Core.Steam;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Match;

/// <summary>
/// Turns GSI payloads, the own match's server ID and live-match answers into a roster and match phases.
/// Spectating: the roster comes from GSI alone. Own match: Steam's live-match data is polled every 3 s until the
/// players appear, every 10 s until their heroes appear, then not at all (design 6.1).
/// Not thread-safe: call it from one thread (the UI thread). Its events are raised on that thread, also after an
/// awaited Steam call, because the overlay binds the roster to WPF collections.
/// </summary>
public sealed class MatchTracker(ISteamWebApi steam, TimeProvider time, ILogger<MatchTracker> logger)
{
    private static readonly TimeSpan PlayersInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan HeroesInterval = TimeSpan.FromSeconds(10);

    private string? _matchId;
    private ulong _matchIdNumber;
    private MatchPhase _phase;
    private int? _clock;
    private bool _spectating;
    private ulong? _ownSteamId;
    private int? _ownHeroId;
    private ulong? _serverId;
    private MatchRoster? _roster;
    private RealtimeMatch? _live;
    private DateTimeOffset _nextPoll = DateTimeOffset.MinValue;
    private bool _pollingDone;

    public event Action<MatchRoster>? RosterChanged;

    public event Action<MatchPhase, int?>? PhaseChanged;

    public event Action? MatchEnded;

    public event Action<TrackerStatus>? StatusChanged;

    public TrackerStatus Status { get; private set; } = TrackerStatus.Idle;

    public void OnGsi(GsiSnapshot snapshot)
    {
        var phase = MatchPhases.FromGsi(snapshot.GameState);
        if (phase == MatchPhase.None && _matchId is not null && snapshot.MatchId == _matchId)
        {
            // A loading or unknown state inside the same match (e.g. a reconnect) changes nothing.
            return;
        }

        var inMatch = phase != MatchPhase.None && snapshot.MatchId is not null;
        if (_matchId is not null && (!inMatch || snapshot.MatchId != _matchId))
        {
            Reset();
            MatchEnded?.Invoke();
        }

        if (!inMatch)
        {
            SetStatus(TrackerStatus.Idle);
            return;
        }

        if (_matchId is null)
        {
            _matchId = snapshot.MatchId;
            _matchIdNumber = ulong.TryParse(_matchId, out var n) ? n : 0;
        }

        if (phase != _phase || snapshot.ClockTime != _clock)
        {
            _phase = phase;
            _clock = snapshot.ClockTime;
            PhaseChanged?.Invoke(phase, snapshot.ClockTime);
        }

        _spectating = snapshot.IsSpectating;
        if (_spectating)
        {
            Publish(new MatchRoster(_matchId!, true, null, snapshot.Players
                .Select(p => new RosterPlayer(SteamIds.ToAccountId(p.SteamId64), p.Name, p.Team, p.Slot, p.HeroId is > 0 ? p.HeroId : null, false))
                .ToList()));
            SetStatus(TrackerStatus.Ready);
            return;
        }

        _ownSteamId = snapshot.OwnSteamId64 ?? _ownSteamId;
        if (snapshot.OwnHeroId != _ownHeroId)
        {
            _ownHeroId = snapshot.OwnHeroId;
            RebuildOwnRoster();
        }

        if (_roster is null)
        {
            if (steam.HasKey)
            {
                WaitForPlayers();
            }
            else
            {
                SetStatus(TrackerStatus.NeedsSteamKey);
            }
        }
    }

    /// <summary>The latest known server of the own match (from the reconnect file or console.log), or null.</summary>
    public void OnServerId(ulong? serverId)
    {
        if (serverId == _serverId)
        {
            return;
        }

        _serverId = serverId;
        _nextPoll = DateTimeOffset.MinValue;
        _pollingDone = false;
    }

    /// <summary>Called about once a second; polls Steam when a poll is due.</summary>
    public async Task TickAsync(CancellationToken ct)
    {
        if (_matchId is null || _spectating || _pollingDone)
        {
            return;
        }

        if (!steam.HasKey)
        {
            SetStatus(TrackerStatus.NeedsSteamKey);
            return;
        }

        if (_roster is null)
        {
            WaitForPlayers();
        }

        var now = time.GetUtcNow();
        if (_serverId is not { } server || now < _nextPoll)
        {
            return;
        }

        var interval = _live is { Players.Count: > 0 } ? HeroesInterval : PlayersInterval;
        _nextPoll = now + interval;
        RealtimeMatch? live;
        try
        {
            // No ConfigureAwait(false): continue on the caller's thread (see the class summary).
            live = await steam.GetRealtimeStatsAsync(server, ct);
        }
        catch (SteamApiException e)
        {
            logger.LogDebug("Live match data not available yet: {Message}", e.Message);
            switch (SteamIssues.Of(e))
            {
                case SteamIssue.KeyRejected when _roster is null:
                    SetStatus(TrackerStatus.SteamKeyRejected);
                    break;
                case SteamIssue.Limited when _roster is null:
                    SetStatus(TrackerStatus.SteamLimited);
                    break;
            }

            return;
        }

        // Steam answered, so it accepts the key again, even if it lists no players yet.
        if (Status is TrackerStatus.SteamKeyRejected or TrackerStatus.SteamLimited)
        {
            SetStatus(TrackerStatus.WaitingForPlayers);
        }

        // The match or its server may have changed while waiting for Steam.
        if (_matchId is null || _spectating || _serverId != server)
        {
            return;
        }

        if (live is null || live.MatchId != _matchIdNumber || live.Players.Count == 0)
        {
            return;
        }

        _live = live;
        _nextPoll = now + HeroesInterval;
        RebuildOwnRoster();
        if (_roster is not null)
        {
            SetStatus(TrackerStatus.Ready);
            _pollingDone = _roster.Players.All(p => p.HeroId is not null);
        }
    }

    private void RebuildOwnRoster()
    {
        if (_live is null || _matchId is null)
        {
            return;
        }

        var ownAccount = _ownSteamId is { } id ? SteamIds.ToAccountId(id) : (uint?)null;
        var players = _live.Players
            .OrderBy(p => p.TeamNumber).ThenBy(p => p.TeamSlot)
            .Select(p =>
            {
                var isOwn = p.AccountId == ownAccount;
                var hero = isOwn && _ownHeroId is not null ? _ownHeroId : (p.HeroId > 0 ? p.HeroId : null);
                return new RosterPlayer(p.AccountId, p.Name, p.TeamNumber, p.TeamSlot, hero, isOwn);
            })
            .ToList();
        var ownTeam = players.FirstOrDefault(p => p.IsOwn)?.Team;
        Publish(new MatchRoster(_matchId, false, ownTeam, players));
    }

    private void Publish(MatchRoster roster)
    {
        if (roster.SameAs(_roster))
        {
            return;
        }

        _roster = roster;
        RosterChanged?.Invoke(roster);
    }

    /// <summary>"Waiting for players", unless a Steam problem the user must see is still unresolved.</summary>
    private void WaitForPlayers()
    {
        if (Status is not (TrackerStatus.SteamKeyRejected or TrackerStatus.SteamLimited))
        {
            SetStatus(TrackerStatus.WaitingForPlayers);
        }
    }

    private void SetStatus(TrackerStatus status)
    {
        if (status == Status)
        {
            return;
        }

        Status = status;
        StatusChanged?.Invoke(status);
    }

    private void Reset()
    {
        _matchId = null;
        _matchIdNumber = 0;
        _phase = MatchPhase.None;
        _clock = null;
        _spectating = false;
        _ownHeroId = null;
        _roster = null;
        _live = null;
        _nextPoll = DateTimeOffset.MinValue;
        _pollingDone = false;
    }
}
