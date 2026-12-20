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
}
