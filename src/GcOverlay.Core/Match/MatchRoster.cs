namespace GcOverlay.Core.Match;

/// <summary>One player in the current match. <paramref name="Team"/> is 2 for Radiant, 3 for Dire.</summary>
/// <param name="HeroId">Null until the hero is known.</param>
/// <param name="IsOwn">True for the app's user in their own match.</param>
public sealed record RosterPlayer(uint AccountId, string Name, int Team, int Slot, int? HeroId, bool IsOwn);

/// <summary>The players of the current match.</summary>
/// <param name="OwnTeam">The user's team in their own match; null when spectating.</param>
public sealed record MatchRoster(string MatchId, bool IsSpectating, int? OwnTeam, IReadOnlyList<RosterPlayer> Players)
{
    /// <summary>Value comparison, including the players in order (records compare lists by reference).</summary>
    public bool SameAs(MatchRoster? other) =>
        other is not null
        && MatchId == other.MatchId
        && IsSpectating == other.IsSpectating
        && OwnTeam == other.OwnTeam
        && Players.SequenceEqual(other.Players);
}

/// <summary>What the tracker is doing, for the overlay's notices.</summary>
public enum TrackerStatus
{
    Idle,
    WaitingForPlayers,
    NeedsSteamKey,
    Ready,

    /// <summary>Steam refused the Web API key (401/403); the next successful call clears it.</summary>
    SteamKeyRejected,

    /// <summary>Steam's limit for the key was reached (429); polling goes on and the next successful call clears it.</summary>
    SteamLimited,
}
