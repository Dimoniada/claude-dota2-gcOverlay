using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace GcOverlay.Core.Stats.Stratz;

/// <summary>
/// STRATZ GraphQL client: one request for all players. A failure fails every player alike, which lets
/// <see cref="FallbackHistoryClient"/> switch to OpenDota. The token never appears in errors.
/// </summary>
public sealed class StratzClient(HttpClient http, string token, double impScale) : IHistoryClient
{
    private const string Service = "STRATZ";
    private const string Endpoint = "https://api.stratz.com/graphql";
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(30);

    public HistoryProvider Provider => HistoryProvider.Stratz;

    public async IAsyncEnumerable<HistoryResult> GetHistoriesAsync(
        IReadOnlyList<uint> accountIds, int games, [EnumeratorCancellation] CancellationToken ct)
    {
        List<PlayerHistory?>? histories = null;
        StatsApiException? error = null;
        try
        {
            histories = StratzParser.Parse(await PostAsync(StratzQuery.Build(accountIds, games), ct).ConfigureAwait(false), accountIds, impScale);
        }
        catch (StatsApiException e)
        {
            error = e;
        }

        for (var i = 0; i < accountIds.Count; i++)
        {
            var history = histories?[i];
            yield return new HistoryResult(accountIds[i], history,
                error ?? (history is null ? new StatsApiException("STRATZ returned nothing for this player.", null) : null));
        }
    }

    private async Task<string> PostAsync(string query, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { query }), Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.TryAddWithoutValidation("User-Agent", "STRATZ_API");
        try
        {
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new RateLimitedException(Service, response.Headers.RetryAfter?.Delta is { } d && d > TimeSpan.Zero ? d : DefaultRetryAfter);
            }

            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                throw new StatsApiException($"STRATZ request failed with HTTP {code} {response.ReasonPhrase}.", code);
            }

            return body.Replace(token, "***", StringComparison.Ordinal);
        }
        catch (HttpRequestException e)
        {
            throw new StatsApiException($"STRATZ request failed: {Redact(e.Message)}", null);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new StatsApiException("STRATZ request timed out.", null);
        }
    }

    private string Redact(string text) =>
        string.IsNullOrEmpty(token) ? text : text.Replace(token, "***", StringComparison.Ordinal);
}
