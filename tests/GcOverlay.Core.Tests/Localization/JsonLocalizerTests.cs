using GcOverlay.Core.Localization;
using GcOverlay.Core.Scoring;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Localization;

public class JsonLocalizerTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly CapturingLogger<JsonLocalizer> _logger = new();

    public JsonLocalizerTests()
    {
        File.WriteAllText(_temp.Combine("en.json"),
            "{\"header.lastGames\":\"Last {0} games\",\"rank.ancient\":\"Ancient\",\"reason.lowMatches\":\"Only {0} matches at {1}\",\"broken\":\"{0\"}");
        File.WriteAllText(_temp.Combine("de.json"), "{\"header.lastGames\":\"Letzte {0} Spiele\"}");
    }

    public void Dispose() => _temp.Dispose();

    private JsonLocalizer NewLocalizer(string language = "en") => new(_temp.Path, language, _logger);

    [Fact]
    public void Localizer_formats_args() =>
        Assert.Equal("Last 10 games", NewLocalizer().Get("header.lastGames", 10));

    [Fact]
    public void Localizer_localizes_text_key_args() =>
        Assert.Equal("Only 300 matches at Ancient", NewLocalizer().Get("reason.lowMatches", 300, new TextKey("rank.ancient")));

    [Fact]
    public void Localizer_missing_key_shows_bracketed_key()
    {
        var localizer = NewLocalizer();

        Assert.Equal("[nope.key]", localizer.Get("nope.key"));
        Assert.Equal("[nope.key]", localizer.Get("nope.key"));
        Assert.Single(_logger.Entries, e => e.Message.Contains("nope.key", StringComparison.Ordinal));
    }

    [Fact]
    public void Localizer_lists_languages_from_files()
    {
        var localizer = NewLocalizer("de");

        Assert.Equal(["de", "en"], localizer.Languages);
        Assert.Equal("de", localizer.Language);
        Assert.Equal("Letzte 3 Spiele", localizer.Get("header.lastGames", 3));
    }

    [Fact]
    public void Missing_key_in_other_language_falls_back_to_en() =>
        Assert.Equal("Ancient", NewLocalizer("de").Get("rank.ancient"));

    [Fact]
    public void Localizer_unknown_language_falls_back_to_en()
    {
        var localizer = NewLocalizer("xx");

        Assert.Equal("en", localizer.Language);
        Assert.Equal("Last 5 games", localizer.Get("header.lastGames", 5));
    }

    [Fact]
    public void Bad_format_text_is_returned_as_is() =>
        Assert.Equal("{0", NewLocalizer().Get("broken", 1));

    private void WritePluralFiles()
    {
        File.WriteAllText(_temp.Combine("en.json"),
            "{\"language.name\":\"English\",\"games\":\"{0} {0:p:game|games}\",\"pool\":\"{0} {0:p:hero|heroes} in {1} {1:p:game|games}\",\"short\":\"{0} {0:p:game}\"}");
        File.WriteAllText(_temp.Combine("ru.json"),
            "{\"language.name\":\"Русский\",\"games\":\"{0} {0:p:игра|игры|игр}\"}");
    }

    [Theory]
    [InlineData(1, "1 игра")]
    [InlineData(2, "2 игры")]
    [InlineData(5, "5 игр")]
    [InlineData(11, "11 игр")]
    [InlineData(21, "21 игра")]
    public void Plural_form_follows_the_count(int n, string expected)
    {
        WritePluralFiles();

        Assert.Equal(expected, NewLocalizer("ru").Get("games", n));
    }

    [Fact]
    public void Each_plural_block_follows_its_own_argument()
    {
        WritePluralFiles();

        Assert.Equal("1 hero in 5 games", NewLocalizer().Get("pool", 1, 5));
        Assert.Equal("3 heroes in 1 game", NewLocalizer().Get("pool", 3, 1));
    }

    [Fact]
    public void Plural_with_too_few_forms_uses_the_last_one()
    {
        WritePluralFiles();

        Assert.Equal("2 game", NewLocalizer().Get("short", 2));
    }

    [Fact]
    public void Plural_on_a_non_number_uses_the_last_form()
    {
        WritePluralFiles();

        Assert.Equal("x games", NewLocalizer().Get("games", "x"));
    }

    [Fact]
    public void Use_switches_language_and_raises_the_event_once()
    {
        WritePluralFiles();
        var localizer = NewLocalizer();
        var raised = 0;
        localizer.LanguageChanged += () => raised++;

        localizer.Use("ru");
        localizer.Use("ru");

        Assert.Equal("ru", localizer.Language);
        Assert.Equal("5 игр", localizer.Get("games", 5));
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Use_of_an_unknown_language_falls_back_to_english()
    {
        WritePluralFiles();
        var localizer = NewLocalizer("ru");

        localizer.Use("xx");

        Assert.Equal("en", localizer.Language);
        Assert.Equal("5 games", localizer.Get("games", 5));
    }

    [Fact]
    public void Display_name_comes_from_the_language_file()
    {
        WritePluralFiles();
        var localizer = NewLocalizer();

        Assert.Equal("Русский", localizer.DisplayName("ru"));
        Assert.Equal("English", localizer.DisplayName("en"));
        Assert.Equal("de", localizer.DisplayName("de"));
    }
}
