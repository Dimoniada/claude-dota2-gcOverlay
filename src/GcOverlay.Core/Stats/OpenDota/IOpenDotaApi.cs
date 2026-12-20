namespace GcOverlay.Core.Stats.OpenDota;

public interface IOpenDotaApi : IHistoryClient
{
    Task<IReadOnlyList<Peer>> GetPeersAsync(uint accountId, int games, CancellationToken ct);

    Task<IReadOnlyDictionary<int, string>> GetHeroNamesAsync(CancellationToken ct);
}
