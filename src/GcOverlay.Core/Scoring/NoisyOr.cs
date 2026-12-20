namespace GcOverlay.Core.Scoring;

/// <summary>
/// Combines signals like independent chances: 100 × (1 − Π(1 − weight × strength)). One strong sign or several
/// weaker ones push the score up, and it never passes 100.
/// </summary>
public static class NoisyOr
{
    public static int Combine(IEnumerable<(double Weight, double Strength)> parts)
    {
        var none = parts.Aggregate(1.0, (acc, p) => acc * (1 - (p.Weight * Signal.Clamp(p.Strength))));
        return (int)Math.Round(100 * (1 - none), MidpointRounding.AwayFromZero);
    }

    /// <summary>The score and its top 3 reasons (strongest first) from the signals that fired.</summary>
    internal static Score Build(List<(Reason Reason, double Weight, double Strength)> signals, bool limitedData)
    {
        var percent = Combine(signals.Select(s => (s.Weight, s.Strength)));
        var reasons = signals
            .Select(s => s.Reason with { Strength = s.Weight * Signal.Clamp(s.Strength) })
            .Where(r => r.Strength > 0)
            .OrderByDescending(r => r.Strength)
            .Take(3)
            .ToList();
        return new Score(percent, reasons, limitedData);
    }
}

/// <summary>Rank medal names from OpenDota/STRATZ rank tiers (tens digit 1–8).</summary>
public static class RankTiers
{
    private static readonly string[] Keys =
        ["rank.herald", "rank.guardian", "rank.crusader", "rank.archon", "rank.legend", "rank.ancient", "rank.divine", "rank.immortal"];

    public static string? MedalKey(int? rankTier) =>
        rankTier is { } t && t / 10 is >= 1 and <= 8 ? Keys[(t / 10) - 1] : null;
}
