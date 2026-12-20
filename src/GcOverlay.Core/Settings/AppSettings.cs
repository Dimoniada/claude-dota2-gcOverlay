using GcOverlay.Core.Gsi;
using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Settings;

public sealed record KeyCombo(bool Ctrl, bool Shift, bool Alt, int Key)
{
    public static KeyCombo ShowDefault { get; } = new(false, true, false, 0x09);
}

public sealed record AppSettings
{
    public const int DefaultDetailsKey = 0x11;

    public string Language { get; init; } = "en";

    public KeyCombo ShowHotkey { get; init; } = KeyCombo.ShowDefault;

    public int DetailsKey { get; init; } = DefaultDetailsKey;

    public bool AutoShow { get; init; }

    public int GamesToAnalyze { get; init; } = 10;

    public int SizePercent { get; init; } = 100;

    public int OpacityPercent { get; init; } = 92;

    public string SteamApiKey { get; init; } = string.Empty;

    public string StratzToken { get; init; } = string.Empty;

    public string OpenDotaKey { get; init; } = string.Empty;

    public HistorySite HistorySite { get; init; } = HistorySite.Dotabuff;

    public bool Autoupdate { get; init; } = true;

    public double? OverlayLeft { get; init; }

    public double? OverlayTop { get; init; }

    public int? OptionsX { get; init; }

    public int? OptionsY { get; init; }

    public int GsiPort { get; init; } = GsiConfig.DefaultPort;

    public string? DotaFolder { get; init; }

    public AppSettings Normalize() => this with
    {
        Language = string.IsNullOrWhiteSpace(Language) ? "en" : Language.Trim(),
        ShowHotkey = ShowHotkey is { Key: > 0 and < 255 } ? ShowHotkey : KeyCombo.ShowDefault,
        DetailsKey = DetailsKey is > 0 and < 255 ? DetailsKey : DefaultDetailsKey,
        GamesToAnalyze = Math.Clamp(GamesToAnalyze, 1, 50),
        SizePercent = Math.Clamp(SizePercent, 70, 150),
        OpacityPercent = Math.Clamp(OpacityPercent, 20, 100),
        SteamApiKey = SteamApiKey?.Trim() ?? string.Empty,
        StratzToken = StratzToken?.Trim() ?? string.Empty,
        OpenDotaKey = OpenDotaKey?.Trim() ?? string.Empty,
        HistorySite = Enum.IsDefined(HistorySite) ? HistorySite : HistorySite.Dotabuff,
        OverlayLeft = OverlayLeft is { } left ? Math.Clamp(left, 0, 1) : null,
        OverlayTop = OverlayTop is { } top ? Math.Clamp(top, 0, 1) : null,
        GsiPort = GsiPort is >= 1024 and <= 65535 ? GsiPort : GsiConfig.DefaultPort,
        DotaFolder = string.IsNullOrWhiteSpace(DotaFolder) ? null : DotaFolder,
    };
}
