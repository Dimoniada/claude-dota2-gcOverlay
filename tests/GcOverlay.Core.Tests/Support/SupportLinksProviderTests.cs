using System.Net;
using GcOverlay.Core.Support;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Support;

public class SupportLinksProviderTests : IDisposable
{
    private const string Raw = "https://raw.githubusercontent.com/Dimoniada/claude-dota2-gcOverlay/main/assets/support/";
    private readonly TempDirectory _temp = new();

    public SupportLinksProviderTests()
    {
        File.WriteAllText(_temp.Combine("support-link-ing.txt"), "https://www.ing.nl/payreq/m/bundled\n");
        File.WriteAllText(_temp.Combine("support-link-wise.txt"), "https://wise.com/pay/me/bundled");
        File.WriteAllBytes(_temp.Combine("support-qr-ing.jpg"), [1, 2, 3]);
    }

    public void Dispose() => _temp.Dispose();

    private SupportLinksProvider NewProvider(RoutingHttpHandler? handler = null) =>
        new(new HttpClient(handler ?? new RoutingHttpHandler()), _temp.Path);

    [Fact]
    public void Support_bundled_files_loaded()
    {
        var links = NewProvider().LoadBundled();

        Assert.Equal("https://www.ing.nl/payreq/m/bundled", links.IngUrl);
        Assert.Equal("https://wise.com/pay/me/bundled", links.WiseUrl);
        Assert.Equal([1, 2, 3], links.IngQr);
    }

    [Fact]
    public void Support_empty_link_hidden()
    {
        File.WriteAllText(_temp.Combine("support-link-wise.txt"), "   \n");
        File.Delete(_temp.Combine("support-link-ing.txt"));

        var links = NewProvider().LoadBundled();

        Assert.Null(links.WiseUrl);
        Assert.Null(links.IngUrl);
    }

    [Fact]
    public void Support_qr_hidden_without_ing_link()
    {
        File.Delete(_temp.Combine("support-link-ing.txt"));

        Assert.Null(NewProvider().LoadBundled().IngQr);
    }

    [Fact]
    public async Task Support_refresh_uses_remote_when_available()
    {
        var handler = new RoutingHttpHandler()
            .On(Raw + "support-link-ing.txt", HttpStatusCode.OK, "https://www.ing.nl/payreq/m/remote")
            .On(Raw + "support-link-wise.txt", HttpStatusCode.OK, "https://wise.com/pay/me/remote")
            .On(Raw + "support-qr-ing.jpg", HttpStatusCode.OK, "QR");
        var provider = NewProvider(handler);

        var links = await provider.RefreshAsync(provider.LoadBundled(), TestContext.Current.CancellationToken);

        Assert.Equal("https://www.ing.nl/payreq/m/remote", links.IngUrl);
        Assert.Equal("https://wise.com/pay/me/remote", links.WiseUrl);
        Assert.Equal("QR"u8.ToArray(), links.IngQr);
    }

    [Fact]
    public async Task Support_refresh_falls_back_per_file()
    {
        var handler = new RoutingHttpHandler()
            .On(Raw + "support-link-ing.txt", HttpStatusCode.NotFound, "")
            .On(Raw + "support-link-wise.txt", HttpStatusCode.OK, "https://wise.com/pay/me/remote")
            .On(u => u.ToString().EndsWith(".jpg", StringComparison.Ordinal), _ => throw new HttpRequestException("offline"));
        var provider = NewProvider(handler);

        var links = await provider.RefreshAsync(provider.LoadBundled(), TestContext.Current.CancellationToken);

        Assert.Equal("https://www.ing.nl/payreq/m/bundled", links.IngUrl);
        Assert.Equal("https://wise.com/pay/me/remote", links.WiseUrl);
        Assert.Equal([1, 2, 3], links.IngQr);
    }

    [Fact]
    public async Task New_ing_link_is_used_only_with_its_new_qr()
    {
        // ING payment requests can expire: a new link with the old QR would send people to a dead request.
        var handler = new RoutingHttpHandler()
            .On(Raw + "support-link-ing.txt", HttpStatusCode.OK, "https://www.ing.nl/payreq/m/remote")
            .On(Raw + "support-link-wise.txt", HttpStatusCode.OK, "https://wise.com/pay/me/remote")
            .On(u => u.ToString().EndsWith(".jpg", StringComparison.Ordinal), _ => throw new HttpRequestException("offline"));
        var provider = NewProvider(handler);

        var links = await provider.RefreshAsync(provider.LoadBundled(), TestContext.Current.CancellationToken);

        Assert.Equal("https://www.ing.nl/payreq/m/bundled", links.IngUrl);
        Assert.Equal([1, 2, 3], links.IngQr);
    }

    [Fact]
    public async Task Remote_empty_link_hides_it()
    {
        var handler = new RoutingHttpHandler()
            .On(Raw + "support-link-ing.txt", HttpStatusCode.OK, "  ")
            .On(Raw + "support-link-wise.txt", HttpStatusCode.OK, "https://wise.com/pay/me/remote");
        var provider = NewProvider(handler);

        var links = await provider.RefreshAsync(provider.LoadBundled(), TestContext.Current.CancellationToken);

        Assert.Null(links.IngUrl);
        Assert.Null(links.IngQr);
    }
}
