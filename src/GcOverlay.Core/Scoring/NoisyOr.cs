namespace GcOverlay.Core.Scoring;

public static class NoisyOr
{
    public static int Combine(IEnumerable<(double Weight, double Strength)> parts)
    {
        var none = parts.Aggregate(1.0, (acc, p) => acc * (1 - (p.Weight * Signal.Clamp(p.Strength))));
        return (int)Math.Round(100 * (1 - none), MidpointRounding.AwayFromZero);
    }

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

public static class RankTiers
{
    private static readonly string[] Keys =
        ["rank.herald", "rank.guardian", "rank.crusader", "rank.archon", "rank.legend", "rank.ancient", "rank.divine", "rank.immortal"];

    public static string? MedalKey(int? rankTier) =>
        rankTier is { } t && t / 10 is >= 1 and <= 8 ? Keys[(t / 10) - 1] : null;

    public static MmrEstimate? Estimate(int? rankTier)
    {
        if (rankTier == 80)
        {
            return new MmrEstimate(5620, null);
        }

        if (rankTier is not { } t || t / 10 is < 1 or > 7 || t % 10 is < 1 or > 5)
        {
            return null;
        }

        var (medal, star) = (t / 10, t % 10);
        var step = medal == 7 ? 200 : 154;
        var low = (medal == 7 ? 4620 : (medal - 1) * 770) + ((star - 1) * step);
        return new MmrEstimate(low, low + step - 1);
    }

    public static string IconName(int? rankTier, int? leaderboardPlace) => rankTier switch
    {
        80 when leaderboardPlace is >= 1 and <= 10 => "rank_icon_8c.png",
        80 when leaderboardPlace is >= 11 and <= 100 => "rank_icon_8b.png",
        80 => "rank_icon_8.png",
        _ when Estimate(rankTier) is not null => $"rank_icon_{rankTier / 10}.png",
        _ => "rank_icon_0.png",
    };

    public static string? StarName(int? rankTier) =>
        rankTier is { } t && t != 80 && Estimate(t) is not null ? $"rank_star_{t % 10}.png" : null;
}

public sealed record MmrEstimate(int Low, int? High)
{
    public int Middle => High is { } high ? (int)Math.Round((Low + high) / 20.0, MidpointRounding.AwayFromZero) * 10 : Low;
}
