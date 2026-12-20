using System.Globalization;
using GcOverlay.Core.Localization;

namespace GcOverlay.Core.Tests.Localization;

public class UiLanguageTests
{
    private static readonly string[] Available = ["en", "es", "pt-BR", "ru", "uk", "zh-CN"];

    [Theory]
    [InlineData("ru-RU", "ru")]
    [InlineData("ru-KZ", "ru")]
    [InlineData("uk-UA", "uk")]
    [InlineData("es-MX", "es")]
    [InlineData("es-ES", "es")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("zh-CN", "zh-CN")]
    [InlineData("zh-TW", "zh-CN")]
    [InlineData("en-US", "en")]
    [InlineData("de-DE", "en")]
    [InlineData("", "en")]
    public void Windows_language_picks_the_closest_app_language(string culture, string expected) =>
        Assert.Equal(expected, UiLanguage.Pick(CultureInfo.GetCultureInfo(culture), Available));

    [Fact]
    public void Missing_file_falls_back_to_english() =>
        Assert.Equal("en", UiLanguage.Pick(CultureInfo.GetCultureInfo("ru-RU"), ["en"]));
}
