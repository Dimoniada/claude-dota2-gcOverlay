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

    [Theory]
    [InlineData("ru", "ru")]
    [InlineData("pt-BR\r\n", "pt-BR")]
    [InlineData("ZH-cn", "zh-CN")]
    [InlineData("en", "en")]
    public void First_start_uses_the_language_chosen_in_the_installer(string saved, string expected) =>
        WithChoiceFile(saved, file => Assert.Equal(expected, UiLanguage.PickAtFirstStart(file, CultureInfo.GetCultureInfo("es-ES"), Available)));

    [Theory]
    [InlineData("")]
    [InlineData("klingon")]
    public void Unusable_installer_choice_falls_back_to_the_windows_language(string saved) =>
        WithChoiceFile(saved, file => Assert.Equal("es", UiLanguage.PickAtFirstStart(file, CultureInfo.GetCultureInfo("es-ES"), Available)));

    [Fact]
    public void Without_an_installer_choice_the_windows_language_is_used()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "install_language.txt");

        Assert.Equal("ru", UiLanguage.PickAtFirstStart(missing, CultureInfo.GetCultureInfo("ru-RU"), Available));
    }

    private static void WithChoiceFile(string content, Action<string> check)
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, content);
            check(file);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
