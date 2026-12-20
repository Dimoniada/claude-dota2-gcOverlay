using System.Net;
using GcOverlay.Core.Keys;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Keys;

public class KeyCheckerTests
{
    private readonly RoutingHttpHandler _handler = new();

    private Task<KeyCheckResult> Check(KeyService service, string key) =>
        new KeyChecker(new HttpClient(_handler)).CheckAsync(service, key, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(KeyService.Steam, HttpStatusCode.OK, KeyCheckResult.Works)]
    [InlineData(KeyService.Steam, HttpStatusCode.Forbidden, KeyCheckResult.Rejected)]
    [InlineData(KeyService.Steam, HttpStatusCode.Unauthorized, KeyCheckResult.Rejected)]
    [InlineData(KeyService.Steam, HttpStatusCode.TooManyRequests, KeyCheckResult.Limited)]
    [InlineData(KeyService.Steam, HttpStatusCode.ServiceUnavailable, KeyCheckResult.Unreachable)]
    [InlineData(KeyService.Stratz, HttpStatusCode.OK, KeyCheckResult.Works)]
    [InlineData(KeyService.Stratz, HttpStatusCode.Forbidden, KeyCheckResult.Rejected)]
    [InlineData(KeyService.Stratz, HttpStatusCode.TooManyRequests, KeyCheckResult.Limited)]
    [InlineData(KeyService.OpenDota, HttpStatusCode.OK, KeyCheckResult.Works)]
    [InlineData(KeyService.OpenDota, HttpStatusCode.BadRequest, KeyCheckResult.Rejected)]
    [InlineData(KeyService.OpenDota, HttpStatusCode.TooManyRequests, KeyCheckResult.Limited)]
    public async Task Answers_map_to_results(KeyService service, HttpStatusCode status, KeyCheckResult expected)
    {
        _handler.On(_ => true, _ => RoutingHttpHandler.Response(status, "{}"));

        Assert.Equal(expected, await Check(service, "the-key"));
    }

    [Theory]
    [InlineData(KeyService.Steam)]
    [InlineData(KeyService.Stratz)]
    [InlineData(KeyService.OpenDota)]
    public async Task Empty_key_makes_no_request(KeyService service)
    {
        Assert.Equal(KeyCheckResult.Empty, await Check(service, "  "));
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Each_key_goes_only_to_its_own_service()
    {
        _handler.On(_ => true, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, "{}"));

        await Check(KeyService.Steam, "steam-key");
        await Check(KeyService.Stratz, "stratz-token");
        await Check(KeyService.OpenDota, "od-key");

        var (steam, stratz, openDota) = (_handler.Requests[0], _handler.Requests[1], _handler.Requests[2]);
        Assert.StartsWith("https://api.steampowered.com/", steam.RequestUri!.ToString());
        Assert.Contains("key=steam-key", steam.RequestUri!.Query);
        Assert.Equal("https://api.stratz.com/graphql", stratz.RequestUri!.ToString());
        Assert.Equal("Bearer stratz-token", stratz.Headers.Authorization!.ToString());
        Assert.StartsWith("https://api.opendota.com/", openDota.RequestUri!.ToString());
        Assert.Contains("api_key=od-key", openDota.RequestUri!.Query);
    }

    [Fact]
    public async Task No_network_means_unreachable()
    {
        _handler.On(_ => true, _ => throw new HttpRequestException("No such host is known."));

        Assert.Equal(KeyCheckResult.Unreachable, await Check(KeyService.Steam, "the-key"));
    }
}
