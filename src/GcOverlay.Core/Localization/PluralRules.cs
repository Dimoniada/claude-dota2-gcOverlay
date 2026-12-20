namespace GcOverlay.Core.Localization;

/// <summary>
/// CLDR plural categories of whole numbers for the app's languages. A text's plural block <c>{N:p:…|…}</c> lists one
/// form per category, in the order of <see cref="Categories"/>. Languages not listed here follow English.
/// </summary>
public static class PluralRules
{
    private static readonly string[] OneOther = ["one", "other"];
    private static readonly string[] OneFewMany = ["one", "few", "many"];
    private static readonly string[] OtherOnly = ["other"];

    /// <summary>The categories a plural block gives forms for, in order.</summary>
    public static IReadOnlyList<string> Categories(string language) => Family(language) switch
    {
        "ru" or "uk" => OneFewMany,
        "zh" => OtherOnly,
        _ => OneOther,
    };

    public static int FormCount(string language) => Categories(language).Count;

    public static string Category(string language, long n)
    {
        var size = n < 0 ? (ulong)(-(n + 1)) + 1 : (ulong)n;
        return Family(language) switch
        {
            "ru" or "uk" when size % 10 == 1 && size % 100 != 11 => "one",
            "ru" or "uk" when size % 10 is >= 2 and <= 4 && size % 100 is not (>= 12 and <= 14) => "few",
            "ru" or "uk" => "many",
            "zh" => "other",
            // Brazilian Portuguese (CLDR "pt"): 0 and 1 are singular.
            "pt" => size <= 1 ? "one" : "other",
            _ => size == 1 ? "one" : "other",
        };
    }

    private static string Family(string language) => language.Split('-')[0].ToLowerInvariant();
}
