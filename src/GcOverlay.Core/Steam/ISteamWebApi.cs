namespace GcOverlay.Core.Steam;

/// <summary>The Steam Web API calls the app makes.</summary>
public interface ISteamWebApi
{
    /// <summary>The player's summary, or null when Steam returns no player for that ID.</summary>
    /// <exception cref="SteamApiException">HTTP error, network failure or an unreadable answer.</exception>
    Task<PlayerSummary?> GetPlayerSummaryAsync(ulong steamId64, CancellationToken ct);

    /// <summary>The raw JSON of IDOTA2MatchStats_570/GetRealtimeStats for a game server.</summary>
    /// <exception cref="SteamApiException">HTTP error or network failure.</exception>
    Task<string> GetRealtimeStatsRawAsync(ulong serverSteamId, CancellationToken ct);
}
