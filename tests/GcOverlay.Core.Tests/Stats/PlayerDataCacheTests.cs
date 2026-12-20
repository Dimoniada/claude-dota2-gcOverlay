using GcOverlay.Core.Scoring;
using GcOverlay.Core.Stats;
using Microsoft.Extensions.Time.Testing;
using static GcOverlay.Core.Tests.Scoring.ScoringData;

namespace GcOverlay.Core.Tests.Stats;

public class PlayerDataCacheTests
{
    private readonly FakeTimeProvider _time = new(Now);

    [Fact]
    public void History_kept_for_30_minutes_per_provider_and_games()
    {
        var cache = new PlayerDataCache(_time);
        cache.PutHistory(HistoryProvider.OpenDota, 1u, 10, History(1u, []));

        Assert.True(cache.TryGetHistory(HistoryProvider.OpenDota, 1u, 10, out _));
        Assert.False(cache.TryGetHistory(HistoryProvider.Stratz, 1u, 10, out _));
        Assert.False(cache.TryGetHistory(HistoryProvider.OpenDota, 1u, 20, out _));
        _time.Advance(TimeSpan.FromMinutes(30));
        Assert.False(cache.TryGetHistory(HistoryProvider.OpenDota, 1u, 10, out _));
    }

    [Fact]
    public void Steam_facts_expire_and_clear()
    {
        var cache = new PlayerDataCache(_time);
        cache.PutSteam(1u, new SteamFacts(true, null, 3, null, null, null));
        cache.PutSteam(2u, new SteamFacts(true, null, 4, null, null, null));

        Assert.True(cache.TryGetSteam(1u, out var facts));
        Assert.Equal(3, facts.Level);
        cache.Clear();
        Assert.False(cache.TryGetSteam(2u, out _));
    }
}
