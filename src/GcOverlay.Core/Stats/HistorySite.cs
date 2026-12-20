namespace GcOverlay.Core.Stats;

/// <summary>The "Game history data source" option: where match links open.</summary>
public enum HistorySite
{
    Dotabuff,
    OpenDota,
    Stratz,
}

/// <summary>The service that actually supplies games and numbers.</summary>
public enum HistoryProvider
{
    OpenDota,
    Stratz,
}

/// <summary>What the performance percentage compares against.</summary>
public enum PerformanceBasis
{
    SameHeroAndRank,
    SameHero,
}

/// <summary>Which service supplies the games for the chosen site.</summary>
/// <param name="StratzTokenMissing">STRATZ was chosen but no token is set, so OpenDota is used.</param>
public sealed record HistorySource(HistoryProvider Provider, PerformanceBasis Basis, bool StratzTokenMissing);

/// <summary>Design goal 4's table: what each "Game history data source" choice means.</summary>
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
