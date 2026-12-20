namespace GcOverlay.Core.Steam;

public interface ISteamWebApi
{
    bool HasKey { get; }

    Task<IReadOnlyList<PlayerSummary>> GetPlayerSummariesAsync(IReadOnlyCollection<ulong> steamIds, CancellationToken ct);

    Task<int?> GetSteamLevelAsync(ulong steamId64, CancellationToken ct);

    Task<OwnedGames?> GetOwnedGamesAsync(ulong steamId64, CancellationToken ct);

    Task<int?> GetFriendCountAsync(ulong steamId64, CancellationToken ct);

    Task<RealtimeMatch?> GetRealtimeStatsAsync(ulong serverSteamId, CancellationToken ct);
}
