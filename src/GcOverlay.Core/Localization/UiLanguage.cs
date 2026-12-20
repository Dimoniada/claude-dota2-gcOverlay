using System.Globalization;

namespace GcOverlay.Core.Localization;

public static class UiLanguage
{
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
