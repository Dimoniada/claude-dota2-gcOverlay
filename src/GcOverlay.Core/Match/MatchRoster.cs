namespace GcOverlay.Core.Match;

public sealed record RosterPlayer(uint AccountId, string Name, int Team, int Slot, int? HeroId, bool IsOwn);

public sealed record MatchRoster(string MatchId, bool IsSpectating, int? OwnTeam, IReadOnlyList<RosterPlayer> Players)
{
    public bool SameAs(MatchRoster? other) =>
        other is not null
        && MatchId == other.MatchId
        && IsSpectating == other.IsSpectating
        && OwnTeam == other.OwnTeam
        && Players.SequenceEqual(other.Players);
}

public enum TrackerStatus
{
    Idle,
    WaitingForPlayers,
    NeedsSteamKey,
    Ready,

    SteamKeyRejected,

    SteamLimited,

    CustomGameNoPlayers,
}
