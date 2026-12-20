using static GcOverlay.Presentation.Tests.TestData;

namespace GcOverlay.Presentation.Tests;

public class LanguageSyncTests
{
    [Fact]
    public void Language_setting_switches_the_texts_and_cancel_switches_back()
    {
        var settings = new FakeSettingsService();
        var l = EnglishAndRussian();
        using var sync = new LanguageSync(settings, l);

        settings.Apply(settings.Current with { Language = "ru" });
        Assert.Equal("ru", l.Language);

        settings.Apply(settings.Current with { Language = "en" });
        Assert.Equal("en", l.Language);
    }

    [Fact]
    public void Starts_with_the_saved_language()
    {
        var settings = new FakeSettingsService();
        settings.Apply(settings.Current with { Language = "ru" });
        var l = EnglishAndRussian();

        using var sync = new LanguageSync(settings, l);

        Assert.Equal("ru", l.Language);
    }
}
