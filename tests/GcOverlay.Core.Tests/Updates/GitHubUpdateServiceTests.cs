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

    private static GitHubUpdateService NewService(RoutingHttpHandler handler, AppVersion current) =>
        new(new HttpClient(handler), current);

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

        Assert.Equal(new UpdateCheck(UpdateStatus.Available, new AppVersion(1, 10), "https://github.com/Dimoniada/claude-dota2-gcOverlay/releases/tag/v1.10"), check);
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
    public async Task Install_not_supported_in_v1()
    {
        var service = NewService(new RoutingHttpHandler(), new AppVersion(1, 0));

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            service.InstallAsync(new UpdateCheck(UpdateStatus.Available, new AppVersion(1, 1), "https://x"), Ct));
    }
}
