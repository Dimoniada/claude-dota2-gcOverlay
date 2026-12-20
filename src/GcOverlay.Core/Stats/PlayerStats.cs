using GcOverlay.Core.Match;
using GcOverlay.Core.Scoring;
using GcOverlay.Core.Steam;

namespace GcOverlay.Core.Stats;

/// <summary>How far one player's row has loaded (design 6.4, loading stages).</summary>
public enum LoadStage
{
    /// <summary>The player is known; games are loading.</summary>
    Known,

    /// <summary>Games and the booster score are in; the carried score waits for the other players.</summary>
    GamesLoaded,

    /// <summary>Everything is in, including carried score and party links.</summary>
    Complete,

    /// <summary>Loading failed; <see cref="PlayerStats.RetryAt"/> says when it tries again, or null when it gave up.</summary>
    Failed,
}

/// <summary>Everything known about one player of the current match.</summary>
/// <param name="Steam">Null when no Steam key is set.</param>
/// <param name="Booster">Null for the user's own row and until games load.</param>
/// <param name="ErrorKey">A localization key under <c>error.*</c> while <see cref="Stage"/> is Failed.</param>
/// <param name="ErrorSource">The service named in the error text, e.g. "OpenDota".</param>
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

    /// <summary>A Steam problem the user can act on (rejected key or limit) met while loading Steam facts.</summary>
    public SteamIssue SteamIssue { get; init; }
}

/// <summary>What to load: the roster plus the options that decide where games come from.</summary>
public sealed record LoadRequest(MatchRoster Roster, int Games, HistorySite Site, bool HasStratzToken);
