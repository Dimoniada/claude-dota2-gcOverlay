using System.Collections.Concurrent;
using GcOverlay.Core.Scoring;

namespace GcOverlay.Core.Stats;

/// <summary>
/// Player data kept in memory only, for 30 minutes (design 9). Reopening the overlay or meeting the same player again
/// soon costs no calls; restarting the app clears it.
/// </summary>
public sealed class PlayerDataCache(TimeProvider time)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    private readonly ConcurrentDictionary<(HistoryProvider, uint, int), (PlayerHistory Value, DateTimeOffset Expires)> _histories = new();
    private readonly ConcurrentDictionary<uint, (SteamFacts Value, DateTimeOffset Expires)> _steam = new();

    /// <param name="provider">The provider the settings resolved to, also when a fallback supplied the history.</param>
    public bool TryGetHistory(HistoryProvider provider, uint accountId, int games, out PlayerHistory history) =>
        TryGet(_histories, (provider, accountId, games), out history);

    public void PutHistory(HistoryProvider provider, uint accountId, int games, PlayerHistory history) =>
        _histories[(provider, accountId, games)] = (history, time.GetUtcNow() + Lifetime);

    public bool TryGetSteam(uint accountId, out SteamFacts facts) => TryGet(_steam, accountId, out facts);

    public void PutSteam(uint accountId, SteamFacts facts) => _steam[accountId] = (facts, time.GetUtcNow() + Lifetime);

    public void Clear()
    {
        _histories.Clear();
        _steam.Clear();
    }

    private bool TryGet<TKey, TValue>(ConcurrentDictionary<TKey, (TValue Value, DateTimeOffset Expires)> map, TKey key, out TValue value)
        where TKey : notnull
    {
        if (map.TryGetValue(key, out var entry) && entry.Expires > time.GetUtcNow())
        {
            value = entry.Value;
            return true;
        }

        map.TryRemove(key, out _);
        value = default!;
        return false;
    }
}
