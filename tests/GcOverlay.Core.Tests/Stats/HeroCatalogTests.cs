using GcOverlay.Core.Stats;

namespace GcOverlay.Core.Tests.Stats;

public class HeroCatalogTests
{
    [Fact]
    public void Bundled_catalog_has_long_names()
    {
        var catalog = HeroCatalog.LoadBundled();

        Assert.Equal("Keeper of the Light", catalog.NameOf(90));
        Assert.Equal("Phantom Assassin", catalog.NameOf(44));
        Assert.Equal("Anti-Mage", catalog.NameOf(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(9999)]
    public void Unknown_hero_returns_null(int id) =>
        Assert.Null(HeroCatalog.LoadBundled().NameOf(id));

    [Fact]
    public void Parses_opendota_constants()
    {
        const string json = "{\"1\":{\"id\":1,\"localized_name\":\"Anti-Mage\"},\"2\":{\"id\":2,\"localized_name\":\"Axe\"},"
            + "\"x\":{\"localized_name\":\"bad key\"},\"3\":{\"id\":3},\"4\":\"oops\"}";

        var names = HeroCatalog.ParseOpenDotaConstants(json);

        Assert.Equal(new Dictionary<int, string> { [1] = "Anti-Mage", [2] = "Axe" }, names);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("not json")]
    public void Unreadable_constants_give_empty_map(string json) =>
        Assert.Empty(HeroCatalog.ParseOpenDotaConstants(json));

    [Fact]
    public void Replace_updates_names()
    {
        var catalog = HeroCatalog.LoadBundled();

        catalog.Replace(new Dictionary<int, string> { [1] = "Anti-Mage Renamed", [200] = "New Hero" });

        Assert.Equal("Anti-Mage Renamed", catalog.NameOf(1));
        Assert.Equal("New Hero", catalog.NameOf(200));
        Assert.Equal("Axe", catalog.NameOf(2));
    }

    [Fact]
    public void Replace_with_empty_map_keeps_names()
    {
        var catalog = HeroCatalog.LoadBundled();

        catalog.Replace(new Dictionary<int, string>());

        Assert.Equal("Axe", catalog.NameOf(2));
    }
}
