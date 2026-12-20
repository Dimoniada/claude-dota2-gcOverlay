using GcOverlay.Core.Stats;
using GcOverlay.Core.Stats.OpenDota;

namespace GcOverlay.Core.Tests.TestDoubles;

/// <summary>OpenDota's extra calls for the loader: peers lists by account. Histories come from the factory's client instead.</summary>
public sealed class FakeOpenDotaApi : IOpenDotaApi
{
    private readonly Lock _gate = new();
    private readonly List<uint> _peerCalls = [];

    public Dictionary<uint, IReadOnlyList<Peer>> Peers { get; } = [];

    public IReadOnlyList<uint> PeerCalls
    {
        get
        {
            lock (_gate)
            {
                return [.. _peerCalls];
            }
        }
    }

    public HistoryProvider Provider => HistoryProvider.OpenDota;

    public IAsyncEnumerable<HistoryResult> GetHistoriesAsync(IReadOnlyList<uint> accountIds, int games, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<Peer>> GetPeersAsync(uint accountId, int games, CancellationToken ct)
    {
        lock (_gate)
        {
            _peerCalls.Add(accountId);
        }

        return Task.FromResult(Peers.GetValueOrDefault(accountId) ?? []);
    }

    public Task<IReadOnlyDictionary<int, string>> GetHeroNamesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<int, string>>(new Dictionary<int, string>());
}

/// <summary>Hands out one scripted client per provider and records which sources were asked for.</summary>
public sealed class FakeHistoryClientFactory : IHistoryClientFactory
{
    public FakeHistoryClient OpenDota { get; } = new(HistoryProvider.OpenDota);

    public FakeHistoryClient Stratz { get; } = new(HistoryProvider.Stratz);

    public List<HistorySource> Sources { get; } = [];

    public IHistoryClient Create(HistorySource source)
    {
        Sources.Add(source);
        return source.Provider == HistoryProvider.Stratz ? Stratz : OpenDota;
    }
}
