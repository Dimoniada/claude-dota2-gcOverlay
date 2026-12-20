namespace GcOverlay.Core.Steam;

/// <summary>The Steam Web API calls the app makes.</summary>
public interface ISteamWebApi
{
    /// <summary>True when a key is set right now. Callers check it before each call; the key can change at any time.</summary>
    bool HasKey { get; }

    /// <summary>Summaries for many players, up to 100 per call (larger sets are split). Players Steam doesn't return are left out.</summary>
    /// <exception cref="SteamApiException">HTTP error or network failure.</exception>
    Task<IReadOnlyList<PlayerSummary>> GetPlayerSummariesAsync(IReadOnlyCollection<ulong> steamIds, CancellationToken ct);

    /// <summary>The Steam level, or null when the answer has none.</summary>
    /// <exception cref="SteamApiException">HTTP error or network failure.</exception>
    Task<int?> GetSteamLevelAsync(ulong steamId64, CancellationToken ct);

    /// <summary>Game count and Dota play time, or null when the game list is private.</summary>
    /// <exception cref="SteamApiException">HTTP error or network failure.</exception>
    Task<OwnedGames?> GetOwnedGamesAsync(ulong steamId64, CancellationToken ct);

    /// <summary>Number of Steam friends, or null when the friend list is private (HTTP 401).</summary>
    /// <exception cref="SteamApiException">Other HTTP errors or network failure.</exception>
    Task<int?> GetFriendCountAsync(ulong steamId64, CancellationToken ct);

    /// <summary>The parsed live match for a game server, or null when the answer has no match.</summary>
    /// <exception cref="SteamApiException">HTTP error or network failure.</exception>
    Task<RealtimeMatch?> GetRealtimeStatsAsync(ulong serverSteamId, CancellationToken ct);
}
