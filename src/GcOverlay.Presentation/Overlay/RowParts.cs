using CommunityToolkit.Mvvm.ComponentModel;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Scoring;

namespace GcOverlay.Presentation.Overlay;

public enum BadgeLevel
{
    Grey,
    Amber,
    Red,
}

public static class BadgeLevels
{
    public static BadgeLevel For(int percent) => percent switch
    {
        >= 60 => BadgeLevel.Red,
        >= 30 => BadgeLevel.Amber,
        _ => BadgeLevel.Grey,
    };
}

public sealed partial class BadgeViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PercentText))]
    public partial int? Percent { get; set; }

    [ObservableProperty]
    public partial BadgeLevel Level { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; } = true;

    [ObservableProperty]
    public partial bool LimitedData { get; set; }

    public string PercentText => Percent is { } p ? $"{p}%" : string.Empty;

    public void Show(Score? score, bool stillLoading)
    {
        IsLoading = score is null && stillLoading;
        Percent = score?.Percent;
        Level = BadgeLevels.For(score?.Percent ?? 0);
        LimitedData = score?.LimitedData ?? false;
    }
}

public sealed record SiteLinkViewModel(string Site, string Url, bool Locked);

public sealed record GameLineViewModel(
    string When,
    bool IsRanked,
    string Hero,
    bool Won,
    string Kda,
    string Gpm,
    int? PerformancePct,
    string Performance,
    string? PerformanceColor,
    string Party,
    string LinkText,
    string LinkUrl);

public sealed record InvestigationRowViewModel(string Label, string Value);

public static class RelativeTime
{
    public static string Format(DateTimeOffset start, DateTimeOffset now, ILocalizer l)
    {
        var age = now - start;
        return age.TotalMinutes switch
        {
            < 1 => l.Get(StringKeys.TimeJustNow),
            < 60 => l.Get(StringKeys.TimeMinutesAgo, (int)age.TotalMinutes),
            < 48 * 60 => l.Get(StringKeys.TimeHoursAgo, (int)age.TotalHours),
            _ => l.Get(StringKeys.TimeDaysAgo, (int)age.TotalDays),
        };
    }
}
