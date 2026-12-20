using System.Text.Json;

namespace GcOverlay.Core.Scoring;

/// <summary>
/// One signal's settings. <see cref="Weight"/> is the most the signal can add on its own (0–1); strength ramps
/// from <see cref="From"/> over <see cref="Span"/>. The other fields are thresholds some signals use.
/// </summary>
public sealed record Signal(
    double Weight,
    double From = 0,
    double Span = 1,
    int MinValues = 0,
    int MinGames = 0,
    int MinRankTier = 0,
    double MinGapDays = 0,
    int MinGamesAfter = 0,
    double MinWinRate = 0,
    int FullAtGames = 0)
{
    /// <summary>Strength for "higher is more suspicious": clamp((x − From) / Span).</summary>
    public double Up(double x) => Clamp((x - From) / Span);

    /// <summary>Strength for "lower is more suspicious": clamp((From − x) / Span).</summary>
    public double Down(double x) => Clamp((From - x) / Span);

    public static double Clamp(double v) => double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 1);
}

public sealed record BoosterSignals(
    Signal WinRate,
    Signal Performance,
    Signal HeroPool,
    Signal LowMatchCount,
    Signal ReturnAfterBreak,
    Signal Kda,
    Signal PartyShare,
    Signal SteamNew,
    Signal SteamLevel,
    Signal FewGames,
    Signal FewFriends,
    Signal LowDotaHours,
    Signal PartnerOfPublic);

public sealed record CarriedSignals(Signal QueuesWithBooster, Signal WinsWithPartner, Signal PerformanceLow);

/// <summary>
/// Score weights, read from <c>score-weights.json</c> next to the app so they can be tuned without rebuilding.
/// A missing or broken file gives <see cref="Default"/>, which equals the shipped file.
/// </summary>
public sealed record ScoreWeights(int MinGames, double StratzImpScale, BoosterSignals Booster, CarriedSignals Carried)
{
    public const string FileName = "score-weights.json";

    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static ScoreWeights Default { get; } = new(
        MinGames: 5,
        StratzImpScale: 12,
        Booster: new BoosterSignals(
            WinRate: new Signal(0.45, From: 0.55, Span: 0.30),
            Performance: new Signal(0.45, From: 60, Span: 25, MinValues: 3),
            HeroPool: new Signal(0.20, From: 0.5, Span: 0.3, MinGames: 8),
            LowMatchCount: new Signal(0.30, From: 1500, Span: 1200, MinRankTier: 50),
            ReturnAfterBreak: new Signal(0.35, MinGapDays: 45, MinGamesAfter: 4, MinWinRate: 0.75),
            Kda: new Signal(0.20, From: 4, Span: 4),
            PartyShare: new Signal(0.15, From: 0.5, Span: 0.4),
            SteamNew: new Signal(0.20, From: 730, Span: 670),
            SteamLevel: new Signal(0.10, From: 10, Span: 10),
            FewGames: new Signal(0.10, From: 5, Span: 4),
            FewFriends: new Signal(0.10, From: 10, Span: 10),
            LowDotaHours: new Signal(0.25, From: 1500, Span: 1200, MinRankTier: 60),
            PartnerOfPublic: new Signal(0.20)),
        Carried: new CarriedSignals(
            QueuesWithBooster: new Signal(0.60, FullAtGames: 3),
            WinsWithPartner: new Signal(0.30, From: 0.1, Span: 0.3, MinGames: 3),
            PerformanceLow: new Signal(0.25, From: 45, Span: 25, MinValues: 3)));

    public static ScoreWeights Load(string path)
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<ScoreWeights>(File.ReadAllText(path), Options)?.Repaired() ?? Default
                : Default;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return Default;
        }
    }

    /// <summary>
    /// The file is edited by hand: a missing or misspelled part (JSON gives null) falls back to its default, and
    /// values that would break the scorers are raised to the smallest that works.
    /// </summary>
    private ScoreWeights Repaired()
    {
        var d = Default;
        var b = Booster ?? d.Booster;
        var c = Carried ?? d.Carried;
        return new ScoreWeights(
            MinGames: Math.Max(1, MinGames),
            StratzImpScale: StratzImpScale > 0 ? StratzImpScale : d.StratzImpScale,
            Booster: new BoosterSignals(
                b.WinRate ?? d.Booster.WinRate,
                b.Performance ?? d.Booster.Performance,
                b.HeroPool ?? d.Booster.HeroPool,
                b.LowMatchCount ?? d.Booster.LowMatchCount,
                b.ReturnAfterBreak ?? d.Booster.ReturnAfterBreak,
                b.Kda ?? d.Booster.Kda,
                b.PartyShare ?? d.Booster.PartyShare,
                b.SteamNew ?? d.Booster.SteamNew,
                b.SteamLevel ?? d.Booster.SteamLevel,
                b.FewGames ?? d.Booster.FewGames,
                b.FewFriends ?? d.Booster.FewFriends,
                b.LowDotaHours ?? d.Booster.LowDotaHours,
                b.PartnerOfPublic ?? d.Booster.PartnerOfPublic),
            Carried: new CarriedSignals(
                c.QueuesWithBooster ?? d.Carried.QueuesWithBooster,
                c.WinsWithPartner ?? d.Carried.WinsWithPartner,
                c.PerformanceLow ?? d.Carried.PerformanceLow));
    }
}
