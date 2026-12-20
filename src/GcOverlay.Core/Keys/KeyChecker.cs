using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace GcOverlay.Core.Keys;

public enum KeyService
{
    Steam,
    Stratz,
    OpenDota,
}

public enum KeyCheckResult
{
    Empty,
    Works,

    Rejected,

    Limited,

    Unreachable,
}

public interface IKeyChecker
{
    Task<KeyCheckResult> CheckAsync(KeyService service, string key, CancellationToken ct);
}

public sealed class KeyChecker(HttpClient http) : IKeyChecker
{
    private const string PublicSteamId = "76561197960287930";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public async Task<KeyCheckResult> CheckAsync(KeyService service, string key, CancellationToken ct)
    {
        key = key.Trim();
        if (key.Length == 0)
        {
            return KeyCheckResult.Empty;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        try
        {
            using var request = Request(service, key);
            using var response = await http.SendAsync(request, timeout.Token).ConfigureAwait(false);
            return Result(service, response.StatusCode);
        }
        catch (HttpRequestException)
        {
            return KeyCheckResult.Unreachable;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return KeyCheckResult.Unreachable;
        }
    }

    private static HttpRequestMessage Request(KeyService service, string key)
    {
        switch (service)
        {
            case KeyService.Steam:
                return new HttpRequestMessage(HttpMethod.Get,
                    $"https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v2/?key={Uri.EscapeDataString(key)}&steamids={PublicSteamId}");
            case KeyService.Stratz:
                var stratz = new HttpRequestMessage(HttpMethod.Post, "https://api.stratz.com/graphql")
                {
                    Content = new StringContent("{\"query\":\"{ constants { gameVersions { id } } }\"}", Encoding.UTF8, "application/json"),
                };
                stratz.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                stratz.Headers.TryAddWithoutValidation("User-Agent", "STRATZ_API");
                return stratz;
            case KeyService.OpenDota:
                return new HttpRequestMessage(HttpMethod.Get, $"https://api.opendota.com/api/heroes?api_key={Uri.EscapeDataString(key)}");
            default:
                throw new ArgumentOutOfRangeException(nameof(service), service, null);
        }
    }

    private static KeyCheckResult Result(KeyService service, HttpStatusCode status) => (int)status switch
    {
        >= 200 and < 300 => KeyCheckResult.Works,
        401 or 403 => KeyCheckResult.Rejected,
        400 when service == KeyService.OpenDota => KeyCheckResult.Rejected,
        429 => KeyCheckResult.Limited,
        _ => KeyCheckResult.Unreachable,
    };
}
