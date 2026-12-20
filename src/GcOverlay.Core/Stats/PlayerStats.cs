using GcOverlay.Core.Match;
using GcOverlay.Core.Scoring;
using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Stats;

public enum LoadStage
{
    Known,

    GamesLoaded,

    Complete,

    Failed,
}

public sealed record PlayerStats(
    uint AccountId,
    LoadStage Stage,
    PlayerHistory? History,
    SteamFacts? Steam,
    Score? Booster,
    Score? Carried,
    IReadOnlyList<PartyLink> Party,
    string? ErrorKey,
    string? ErrorSource,
    DateTimeOffset? RetryAt)
{
    public static PlayerStats Known(uint accountId) => new(accountId, LoadStage.Known, null, null, null, null, [], null, null, null);

    public SteamIssue SteamIssue { get; init; }
}

public sealed record LoadRequest(MatchRoster Roster, int Games, HistorySite Site, bool HasStratzToken);
