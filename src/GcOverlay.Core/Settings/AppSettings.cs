using GcOverlay.Core.Gsi;
using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Settings;

/// <summary>A key combination. <see cref="Key"/> is a Windows virtual-key code.</summary>
public sealed record KeyCombo(bool Ctrl, bool Shift, bool Alt, int Key)
{
    /// <summary>Shift+Tab, the same keys as the Steam overlay (design goal 1).</summary>
    public static KeyCombo ShowDefault { get; } = new(false, true, false, 0x09);
}

/// <summary>
/// Every option (design goal 4) plus the overlay position. "Start with Windows" isn't here: the Run entry itself is
/// the only record of it, so the installer task and the options checkbox can never disagree.
/// </summary>
public sealed record AppSettings
{
    public const int DefaultDetailsKey = 0x11;

    public string Language { get; init; } = "en";

    public KeyCombo ShowHotkey { get; init; } = KeyCombo.ShowDefault;

    public int DetailsKey { get; init; } = DefaultDetailsKey;

    public bool AutoShow { get; init; } = true;

    public int GamesToAnalyze { get; init; } = 10;

    public int SizePercent { get; init; } = 100;

    public int OpacityPercent { get; init; } = 92;

    public string SteamApiKey { get; init; } = string.Empty;

    public string StratzToken { get; init; } = string.Empty;

    public string OpenDotaKey { get; init; } = string.Empty;

    public HistorySite HistorySite { get; init; } = HistorySite.Dotabuff;

    public bool Autoupdate { get; init; } = true;

    /// <summary>The overlay's left edge as a fraction (0–1) of the monitor's work area; null for the default spot.</summary>
    public double? OverlayLeft { get; init; }

    public double? OverlayTop { get; init; }

    /// <summary>
    /// The options window's top-left corner in screen pixels (any monitor; negative left of the main one), kept on Save;
    /// null to place it next to the overlay. Kept on screen when it is restored.
    /// </summary>
    public int? OptionsX { get; init; }

    public int? OptionsY { get; init; }

    public int GsiPort { get; init; } = GsiConfig.DefaultPort;

    /// <summary>The Dota folder the user chose by hand when it wasn't found; used before the automatic lookup.</summary>
    public string? DotaFolder { get; init; }

    /// <summary>Every number clamped to its range, and blank or invalid values replaced by their defaults.</summary>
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
