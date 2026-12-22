using System.Globalization;

namespace GcOverlay.Core.Localization;

public static class UiLanguage
{
    public const string InstallerChoiceFile = "install_language.txt";

    public static string PickAtFirstStart(string installerChoicePath, CultureInfo windows, IReadOnlyList<string> available)
    {
        var chosen = ReadChoice(installerChoicePath);
        return available.FirstOrDefault(a => string.Equals(a, chosen, StringComparison.OrdinalIgnoreCase)) ?? Pick(windows, available);
    }

    public static string Pick(CultureInfo culture, IReadOnlyList<string> available)
    {
        if (available.Contains(culture.Name, StringComparer.OrdinalIgnoreCase))
        {
            return available.First(a => string.Equals(a, culture.Name, StringComparison.OrdinalIgnoreCase));
        }

        var family = culture.TwoLetterISOLanguageName;
        return available.FirstOrDefault(a => string.Equals(a.Split('-')[0], family, StringComparison.OrdinalIgnoreCase)) ?? "en";
    }

    private static string? ReadChoice(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
