using System.Net;
using GcOverlay.Core.Ranks;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Ranks;

public sealed class RankIconCacheTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private static RoutingHttpHandler Serving(byte[] bytes, HttpStatusCode status = HttpStatusCode.OK) =>
        new RoutingHttpHandler().On(_ => true, _ => new HttpResponseMessage(status) { Content = new ByteArrayContent(bytes) });

    private RankIconCache NewCache(RoutingHttpHandler handler) => new(new HttpClient(handler), _temp.Path);

    [Fact]
    public async Task Downloads_an_image_from_opendota_once_and_keeps_it()
    {
        var handler = Serving(Png);
        var cache = NewCache(handler);

        var first = await cache.GetAsync("rank_icon_5.png", TestContext.Current.CancellationToken);
        var second = await NewCache(handler).GetAsync("rank_icon_5.png", TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(_temp.Path, "rank_icon_5.png"), first);
        Assert.Equal(first, second);
        Assert.Equal(Png, File.ReadAllBytes(first!));
        Assert.Equal(["https://www.opendota.com/assets/images/dota2/rank_icons/rank_icon_5.png"], handler.Urls);
    }

    [Fact]
    public async Task Same_image_asked_at_once_is_downloaded_once()
    {
        var handler = Serving(Png);
        var cache = NewCache(handler);

        var all = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => cache.GetAsync("rank_star_3.png", TestContext.Current.CancellationToken)));

        Assert.All(all, Assert.NotNull);
        Assert.Single(handler.Urls);
    }

    [Theory]
    [InlineData("../settings.json")]
    [InlineData("rank_icon_5.exe")]
    [InlineData("other.png")]
    public async Task Only_medal_names_are_accepted(string name)
    {
        var handler = Serving(Png);

        Assert.Null(await NewCache(handler).GetAsync(name, TestContext.Current.CancellationToken));
        Assert.Empty(handler.Urls);
    }

    [Fact]
    public async Task Something_other_than_a_png_is_not_kept()
    {
        var cache = NewCache(Serving("<html>"u8.ToArray()));

        Assert.Null(await cache.GetAsync("rank_icon_1.png", TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_temp.Path));
    }

    [Fact]
    public async Task A_failed_download_is_tried_again_later()
    {
        var handler = Serving([], HttpStatusCode.InternalServerError);
        var cache = NewCache(handler);
        Assert.Null(await cache.GetAsync("rank_icon_2.png", TestContext.Current.CancellationToken));

        handler.ClearRoutes();
        handler.On(_ => true, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Png) });

        Assert.NotNull(await cache.GetAsync("rank_icon_2.png", TestContext.Current.CancellationToken));
    }
}
