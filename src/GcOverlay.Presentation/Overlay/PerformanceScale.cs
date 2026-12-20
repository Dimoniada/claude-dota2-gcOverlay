using System.Globalization;

namespace GcOverlay.Presentation.Overlay;

/// <summary>
/// The color of a "vs same hero" bar (owner, 2026-12-20): one solid color per bar, blended evenly between these
/// anchors — deep red (very bad), the app's red, amber (average), green, vivid green (super good).
/// </summary>
public static class PerformanceScale
{
    private static readonly (int Percent, byte R, byte G, byte B)[] Anchors =
    [
        (0, 0xB0, 0x2A, 0x20),
        (30, 0xE0, 0x52, 0x52),
        (50, 0xD4, 0x93, 0x1F),
        (70, 0x6F, 0xBF, 0x4A),
        (100, 0x1F, 0xAE, 0x4B),
    ];

    /// <summary>"#RRGGBB" for a percentage (clamped to 0–100), or null when it is unknown.</summary>
    public static string? ColorOf(int? percent)
    {
        if (percent is not { } value)
        {
            return null;
        }

        value = Math.Clamp(value, 0, 100);
        for (var i = 1; i < Anchors.Length; i++)
        {
            var (from, to) = (Anchors[i - 1], Anchors[i]);
            if (value <= to.Percent)
            {
                var t = (double)(value - from.Percent) / (to.Percent - from.Percent);
                return string.Create(CultureInfo.InvariantCulture,
                    $"#{Blend(from.R, to.R, t):X2}{Blend(from.G, to.G, t):X2}{Blend(from.B, to.B, t):X2}");
            }
        }

        throw new InvalidOperationException("Unreachable: the last anchor is 100%.");
    }

    private static int Blend(byte from, byte to, double t) => (int)Math.Round(from + ((to - from) * t), MidpointRounding.AwayFromZero);
}
