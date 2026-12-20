namespace GcOverlay.Core.Stats.OpenDota;

/// <summary>OpenDota: games and numbers, plus the calls only OpenDota offers.</summary>
public interface IOpenDotaApi : IHistoryClient
{
    /// <summary>Who the player played with in their last <paramref name="games"/> games.</summary>
    /// <exception cref="StatsApiException">HTTP error, rate limit or network failure.</exception>
    Task<IReadOnlyList<Peer>> GetPeersAsync(uint accountId, int games, CancellationToken ct);

    /// <summary>Current hero names by ID.</summary>
    /// <exception cref="StatsApiException">HTTP error, rate limit or network failure.</exception>
    Task<IReadOnlyDictionary<int, string>> GetHeroNamesAsync(CancellationToken ct);
}
