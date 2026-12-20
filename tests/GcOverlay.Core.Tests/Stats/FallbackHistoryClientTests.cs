using GcOverlay.Core.Stats;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Stats;

public class FallbackHistoryClientTests
{
    private readonly FakeHistoryClient _stratz = new(HistoryProvider.Stratz);
    private readonly FakeHistoryClient _openDota = new(HistoryProvider.OpenDota);

    private async Task<List<HistoryResult>> Load()
    {
        var client = new FallbackHistoryClient(_stratz, _openDota, new CapturingLogger<FallbackHistoryClient>());
        Assert.Equal(HistoryProvider.Stratz, client.Provider);
        var results = new List<HistoryResult>();
        await foreach (var r in client.GetHistoriesAsync([1002u, 1003u], 10, TestContext.Current.CancellationToken))
        {
            results.Add(r);
        }

        return results;
    }

    [Fact]
    public async Task Fallback_used_when_primary_throws()
    {
        _stratz.ThrowWholeBatch = new StatsApiException("down", 503);

        var results = await Load();

        Assert.Equal(2, results.Count);
        Assert.Single(_openDota.Calls);
        Assert.All(results, r => Assert.NotNull(r.History));
        Assert.All(results, r => Assert.False(r.History!.FallbackAfterLimit));
    }

    [Fact]
    public async Task Fallback_after_a_stratz_limit_says_so()
    {
        _stratz.ThrowWholeBatch = new RateLimitedException("STRATZ", TimeSpan.FromMinutes(20));

        var results = await Load();

        Assert.All(results, r => Assert.True(r.History!.FallbackAfterLimit));
    }

    [Fact]
    public async Task Fallback_used_when_all_results_are_errors()
    {
        _stratz.Answers[1002u] = () => new HistoryResult(1002u, null, new StatsApiException("x", 500));
        _stratz.Answers[1003u] = () => new HistoryResult(1003u, null, new StatsApiException("x", 500));

        var results = await Load();

        Assert.Single(_openDota.Calls);
        Assert.All(results, r => Assert.Null(r.Error));
    }

    [Fact]
    public async Task No_fallback_when_primary_succeeds()
    {
        var results = await Load();

        Assert.Empty(_openDota.Calls);
        Assert.All(results, r => Assert.Equal(HistoryProvider.Stratz, r.History!.Provider));
    }

    [Fact]
    public async Task No_fallback_when_only_some_players_fail()
    {
        _stratz.Answers[1003u] = () => new HistoryResult(1003u, null, new StatsApiException("x", 500));

        var results = await Load();

        Assert.Empty(_openDota.Calls);
        Assert.NotNull(results.Single(r => r.AccountId == 1003u).Error);
    }

    [Fact]
    public async Task Fallback_histories_report_opendota_provider()
    {
        _stratz.ThrowWholeBatch = new HttpRequestException("network");

        var results = await Load();

        Assert.All(results, r => Assert.Equal(HistoryProvider.OpenDota, r.History!.Provider));
    }

    [Fact]
    public async Task Cancellation_is_not_a_fallback()
    {
        _stratz.ThrowWholeBatch = new OperationCanceledException();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(Load);
        Assert.Empty(_openDota.Calls);
    }
}
