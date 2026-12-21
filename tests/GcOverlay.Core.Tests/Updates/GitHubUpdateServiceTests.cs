using System.Net;
using GcOverlay.Core.Tests.TestDoubles;
using GcOverlay.Core.Updates;

namespace GcOverlay.Core.Tests.Updates;

public class GitHubUpdateServiceTests
{
    private const string LatestUrl = "https://api.github.com/repos/Dimoniada/claude-dota2-gcOverlay/releases/latest";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Release() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "github", "release-latest.json"));

    private const string PageUrl = "https://github.com/Dimoniada/claude-dota2-gcOverlay/releases/latest";

    private static GitHubUpdateService NewService(RoutingHttpHandler handler, AppVersion current) =>
        new(new HttpClient(handler), current, LatestUrl, latestPageUrl: null);

    [Fact]
    public async Task Update_404_means_no_releases()
    {
        var handler = new RoutingHttpHandler().On("releases/latest", HttpStatusCode.NotFound, "{\"message\":\"Not Found\"}");

        var check = await NewService(handler, new AppVersion(1, 0)).CheckAsync(Ct);

        Assert.Equal(UpdateStatus.NoReleases, check.Status);
        Assert.Equal(LatestUrl, handler.Urls.Single());
        Assert.StartsWith("gcOverlay/", handler.Requests.Single().Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task Update_newer_tag_is_available_with_url()
    {
        var handler = new RoutingHttpHandler().On("releases/latest", HttpStatusCode.OK, Release());

        var check = await NewService(handler, new AppVersion(1, 0)).CheckAsync(Ct);

        Assert.Equal(UpdateStatus.Available, check.Status);
        Assert.Equal(new AppVersion(1, 10), check.Latest);
        Assert.Equal("https://github.com/Dimoniada/claude-dota2-gcOverlay/releases/tag/v1.10", check.ReleaseUrl);
    }

    [Fact]
    public async Task Update_same_tag_is_up_to_date()
    {
        var handler = new RoutingHttpHandler().On("releases/latest", HttpStatusCode.OK, Release());

        var check = await NewService(handler, new AppVersion(1, 10)).CheckAsync(Ct);

        Assert.Equal(UpdateStatus.UpToDate, check.Status);
    }

    [Fact]
    public async Task Update_network_error_is_failed()
    {
        var throwing = new RoutingHttpHandler().On(_ => true, _ => throw new HttpRequestException("offline"));
        var serverError = new RoutingHttpHandler().On("releases/latest", HttpStatusCode.InternalServerError, "");
        var garbage = new RoutingHttpHandler().On("releases/latest", HttpStatusCode.OK, "{\"tag_name\":\"latest\"}");

        Assert.Equal(UpdateStatus.Failed, (await NewService(throwing, new AppVersion(1, 0)).CheckAsync(Ct)).Status);
        Assert.Equal(UpdateStatus.Failed, (await NewService(serverError, new AppVersion(1, 0)).CheckAsync(Ct)).Status);
        Assert.Equal(UpdateStatus.Failed, (await NewService(garbage, new AppVersion(1, 0)).CheckAsync(Ct)).Status);
    }

    [Fact]
    public async Task Release_gives_its_installer_with_digest_and_immutability()
    {
        var handler = new RoutingHttpHandler().On("releases/latest", HttpStatusCode.OK, Release());

        var check = await NewService(handler, new AppVersion(1, 0)).CheckAsync(Ct);

        Assert.True(check.Immutable);
        Assert.Equal(
            new InstallerAsset("gcOverlay-Setup-1.10.exe",
                "https://github.com/Dimoniada/claude-dota2-gcOverlay/releases/download/v1.10/gcOverlay-Setup-1.10.exe",
                "dd78f8df6370cb80389e136616ac51962a08d622a8dd78af57cd957ac377d9d0", 50000000),
            check.Installer);
    }

    [Theory]
    [InlineData("""{"tag_name":"v1.10","assets":[]}""")]
    [InlineData("""{"tag_name":"v1.10","assets":[{"name":"gcOverlay-Setup-1.10.exe","browser_download_url":"https://x/a.exe","size":1}]}""")]
    [InlineData("""{"tag_name":"v1.10","assets":[{"name":"gcOverlay-Setup-1.9.exe","browser_download_url":"https://x/a.exe","size":1,"digest":"sha256:dd78f8df6370cb80389e136616ac51962a08d622a8dd78af57cd957ac377d9d0"}]}""")]
    [InlineData("""{"tag_name":"v1.10","assets":[{"name":"gcOverlay-Setup-1.10.exe","browser_download_url":"https://x/a.exe","size":1,"digest":"md5:abc"}]}""")]
    public async Task Release_without_a_verifiable_installer_has_none(string json)
    {
        var handler = new RoutingHttpHandler().On("releases/latest", HttpStatusCode.OK, json);

        var check = await NewService(handler, new AppVersion(1, 0)).CheckAsync(Ct);

        Assert.Equal(UpdateStatus.Available, check.Status);
        Assert.Null(check.Installer);
        Assert.False(check.Immutable);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task Github_limit_reached_says_until_when(HttpStatusCode status)
    {
        var handler = new RoutingHttpHandler().On(_ => true, _ =>
        {
            var response = RoutingHttpHandler.Response(status, "{\"message\":\"API rate limit exceeded\"}");
            response.Headers.TryAddWithoutValidation("X-RateLimit-Remaining", "0");
            response.Headers.TryAddWithoutValidation("X-RateLimit-Reset", "1797818581");
            return response;
        });

        var check = await NewService(handler, new AppVersion(1, 0)).CheckAsync(Ct);

        Assert.Equal(UpdateStatus.RateLimited, check.Status);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1797818581), check.RetryAt);
    }

    [Fact]
    public async Task Forbidden_without_the_limit_is_a_plain_failure()
    {
        var handler = new RoutingHttpHandler().On("releases/latest", HttpStatusCode.Forbidden, "{}");

        Assert.Equal(UpdateStatus.Failed, (await NewService(handler, new AppVersion(1, 0)).CheckAsync(Ct)).Status);
    }


    [Fact]
    public async Task Release_page_shows_no_newer_version_so_the_limited_api_is_not_asked()
    {
        var handler = PageRedirectingTo("https://github.com/Dimoniada/claude-dota2-gcOverlay/releases/tag/v1.3");

        var check = await new GitHubUpdateService(new HttpClient(handler), new AppVersion(1, 3)).CheckAsync(Ct);

        Assert.Equal(UpdateStatus.UpToDate, check.Status);
        Assert.Equal(new AppVersion(1, 3), check.Latest);
        Assert.Equal("https://github.com/Dimoniada/claude-dota2-gcOverlay/releases/tag/v1.3", check.ReleaseUrl);
        Assert.Equal([PageUrl], handler.Urls);
        Assert.Equal(HttpMethod.Head, handler.Requests.Single().Method);
    }

    [Fact]
    public async Task Newer_version_on_the_page_asks_the_api_for_the_installer()
    {
        var handler = PageRedirectingTo("https://github.com/Dimoniada/claude-dota2-gcOverlay/releases/tag/v1.10");

        var check = await new GitHubUpdateService(new HttpClient(handler), new AppVersion(1, 3)).CheckAsync(Ct);

        Assert.Equal(UpdateStatus.Available, check.Status);
        Assert.Equal(new AppVersion(1, 10), check.Latest);
        Assert.Equal([PageUrl, LatestUrl], handler.Urls);
    }

    [Fact]
    public async Task Page_without_a_release_means_no_releases()
    {
        var handler = PageRedirectingTo("https://github.com/Dimoniada/claude-dota2-gcOverlay/releases");

        var check = await new GitHubUpdateService(new HttpClient(handler), new AppVersion(1, 0)).CheckAsync(Ct);

        Assert.Equal(UpdateStatus.NoReleases, check.Status);
        Assert.Equal([PageUrl], handler.Urls);
    }

    [Fact]
    public async Task Page_failure_falls_back_to_the_api()
    {
        var handler = new RoutingHttpHandler()
            .On(u => u.Host == "github.com", _ => RoutingHttpHandler.Response(HttpStatusCode.InternalServerError, ""))
            .On(u => u.Host == "api.github.com", _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Release()));

        var check = await new GitHubUpdateService(new HttpClient(handler), new AppVersion(1, 3)).CheckAsync(Ct);

        Assert.Equal(UpdateStatus.Available, check.Status);
        Assert.Equal([PageUrl, LatestUrl], handler.Urls);
    }

    private static RoutingHttpHandler PageRedirectingTo(string finalUrl) => new RoutingHttpHandler()
        .On(u => u.Host == "github.com", request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = new HttpRequestMessage(request.Method, finalUrl),
        })
        .On(u => u.Host == "api.github.com", _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Release()));
}
