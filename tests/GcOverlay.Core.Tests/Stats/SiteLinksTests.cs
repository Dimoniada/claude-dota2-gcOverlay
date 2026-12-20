using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Tests.Stats;

public class SiteLinksTests
{
    [Fact]
    public void Links_match_design_urls()
    {
        Assert.Equal("https://steamcommunity.com/profiles/76561197960287930", SiteLinks.SteamProfile(76561197960287930UL));
        Assert.Equal("https://www.dotabuff.com/players/22202", SiteLinks.DotabuffPlayer(22202u));
        Assert.Equal("https://www.opendota.com/players/22202", SiteLinks.OpenDotaPlayer(22202u));
        Assert.Equal("https://www.dotabuff.com/matches/8000000001", SiteLinks.Match(HistorySite.Dotabuff, 8000000001UL));
        Assert.Equal("https://www.opendota.com/matches/8000000001", SiteLinks.Match(HistorySite.OpenDota, 8000000001UL));
        Assert.Equal("https://stratz.com/matches/8000000001", SiteLinks.Match(HistorySite.Stratz, 8000000001UL));
    }

    [Theory]
    [InlineData(HistorySite.Dotabuff, "Dotabuff")]
    [InlineData(HistorySite.OpenDota, "OpenDota")]
    [InlineData(HistorySite.Stratz, "STRATZ")]
    public void Site_names_are_brand_names(HistorySite site, string name) =>
        Assert.Equal(name, SiteLinks.SiteName(site));
}
