using System.Globalization;

namespace GcOverlay.Core.Localization;

/// <summary>The app language closest to Windows' display language, for the first run (design 6.8).</summary>
public static class UiLanguage
{
    /// <summary>
    /// The exact culture name if a file has it (e.g. "pt-BR"), else the first file of the same language
    /// (es-MX → "es", pt-PT → "pt-BR", zh-TW → "zh-CN"), else "en".
    /// </summary>
    public static string Pick(CultureInfo culture, IReadOnlyList<string> available)
    {
        if (available.Contains(culture.Name, StringComparer.OrdinalIgnoreCase))
        {
            return available.First(a => string.Equals(a, culture.Name, StringComparison.OrdinalIgnoreCase));
        }

        var family = culture.TwoLetterISOLanguageName;
        return available.FirstOrDefault(a => string.Equals(a.Split('-')[0], family, StringComparison.OrdinalIgnoreCase)) ?? "en";
    }
}
