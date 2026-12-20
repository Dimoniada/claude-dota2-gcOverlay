namespace GcOverlay.Core.Stats;

public enum HistorySite
{
    Dotabuff,
    OpenDota,
    Stratz,
}

public enum HistoryProvider
{
    OpenDota,
    Stratz,
}

public enum PerformanceBasis
{
    SameHeroAndRank,
    SameHero,
}

public sealed record HistorySource(HistoryProvider Provider, PerformanceBasis Basis, bool StratzTokenMissing);

public static class HistorySourcePolicy
{
    public static HistorySource Resolve(HistorySite site, bool hasStratzToken)
    {
        var provider = site switch
        {
            HistorySite.OpenDota => HistoryProvider.OpenDota,
            _ => hasStratzToken ? HistoryProvider.Stratz : HistoryProvider.OpenDota,
        };
        var basis = provider == HistoryProvider.Stratz ? PerformanceBasis.SameHeroAndRank : PerformanceBasis.SameHero;
        return new HistorySource(provider, basis, site == HistorySite.Stratz && !hasStratzToken);
    }
}
