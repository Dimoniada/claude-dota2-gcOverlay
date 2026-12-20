using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Tests.Stats;

public class HistorySourcePolicyTests
{
    [Theory]
    [InlineData(HistorySite.Dotabuff, true, HistoryProvider.Stratz, PerformanceBasis.SameHeroAndRank, false)]
    [InlineData(HistorySite.Dotabuff, false, HistoryProvider.OpenDota, PerformanceBasis.SameHero, false)]
    [InlineData(HistorySite.OpenDota, true, HistoryProvider.OpenDota, PerformanceBasis.SameHero, false)]
    [InlineData(HistorySite.OpenDota, false, HistoryProvider.OpenDota, PerformanceBasis.SameHero, false)]
    [InlineData(HistorySite.Stratz, true, HistoryProvider.Stratz, PerformanceBasis.SameHeroAndRank, false)]
    [InlineData(HistorySite.Stratz, false, HistoryProvider.OpenDota, PerformanceBasis.SameHero, true)]
    public void Policy_follows_design_table(HistorySite site, bool hasToken, HistoryProvider provider, PerformanceBasis basis, bool tokenMissing) =>
        Assert.Equal(new HistorySource(provider, basis, tokenMissing), HistorySourcePolicy.Resolve(site, hasToken));
}
