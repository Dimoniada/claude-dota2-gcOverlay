using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Stats.OpenDota;

/// <summary>
/// OpenDota client. Three calls per player (profile, win/loss, matches) plus one benchmark table per hero, cached in
/// memory for the app's lifetime and only after it loaded. The optional key is read on every request.
/// </summary>
public sealed partial class OpenDotaClient(HttpClient http, Func<string?> apiKey, ILogger<OpenDotaClient> logger) : IOpenDotaApi
{
    private const string Service = "OpenDota";
    private const string BaseUrl = "https://api.opendota.com/api/";
    private const int MaxParallelPlayers = 3;
    private const int MaxMatchRows = 150;
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(30);

    private const string Projection =
        "project=hero_id&project=kills&project=deaths&project=assists&project=gold_per_min&project=xp_per_min"
        + "&project=last_hits&project=hero_damage&project=duration&project=start_time&project=radiant_win"
        + "&project=player_slot&project=lobby_type&project=game_mode&project=party_size";

    private readonly ConcurrentDictionary<int, Lazy<Task<HeroBenchmarks>>> _benchmarks = new();

    public HistoryProvider Provider => HistoryProvider.OpenDota;

    public async IAsyncEnumerable<HistoryResult> GetHistoriesAsync(
        IReadOnlyList<uint> accountIds, int games, [EnumeratorCancellation] CancellationToken ct)
    {
        var gate = new SemaphoreSlim(MaxParallelPlayers);
        var tasks = accountIds.Select(id => LoadGatedAsync(id, games, gate, ct)).ToList();
        await foreach (var task in Task.WhenEach(tasks).WithCancellation(ct).ConfigureAwait(false))
        {
            yield return await task.ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<Peer>> GetPeersAsync(uint accountId, int games, CancellationToken ct) =>
        OpenDotaParser.ParsePeers(await GetStringAsync($"players/{Id(accountId)}/peers?limit={Id(games)}", ct).ConfigureAwait(false));

    public async Task<IReadOnlyDictionary<int, string>> GetHeroNamesAsync(CancellationToken ct) =>
        HeroCatalog.ParseOpenDotaConstants(await GetStringAsync("constants/heroes", ct).ConfigureAwait(false));

    private async Task<HistoryResult> LoadGatedAsync(uint accountId, int games, SemaphoreSlim gate, CancellationToken ct)
    {
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return new HistoryResult(accountId, await LoadAsync(accountId, games, ct).ConfigureAwait(false), null);
        }
        catch (StatsApiException e)
        {
            logger.LogInformation("OpenDota history for {AccountId} failed: {Message}", accountId, e.Message);
            return new HistoryResult(accountId, null, e);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<PlayerHistory> LoadAsync(uint accountId, int games, CancellationToken ct)
    {
        var id = Id(accountId);
        var limit = Math.Min(games * 3, MaxMatchRows);
        var profileTask = GetStringAsync($"players/{id}", ct);
        var winLossTask = GetStringAsync($"players/{id}/wl", ct);
        var matchesTask = GetStringAsync($"players/{id}/matches?limit={Id(limit)}&{Projection}", ct);
        await Task.WhenAll(profileTask, winLossTask, matchesTask).ConfigureAwait(false);

        var (name, rankTier, isPublic) = OpenDotaParser.ParseProfile(await profileTask.ConfigureAwait(false));
        var rows = OpenDotaParser.ParseMatches(await matchesTask.ConfigureAwait(false))
            .Where(r => NormalMatchFilter.IsNormal(r.LobbyType, r.GameMode))
            .Take(games)
            .ToList();
        var tables = await LoadBenchmarksAsync(rows.Select(r => r.HeroId).Distinct(), ct).ConfigureAwait(false);
        var gameRecords = rows.Select(r => r.ToGame(Performance(r, tables.GetValueOrDefault(r.HeroId)))).ToList();

        return new PlayerHistory(
            accountId,
            name,
            rankTier,
            isPublic,
            OpenDotaParser.ParseWinLoss(await winLossTask.ConfigureAwait(false)),
            gameRecords,
            HistoryProvider.OpenDota);
    }

    /// <summary>Average of five benchmark percentiles, as a whole percent; null when no metric could be placed.</summary>
    private static int? Performance(OpenDotaMatchRow row, HeroBenchmarks? table)
    {
        if (table is null || row.DurationSeconds <= 0)
        {
            return null;
        }

        var minutes = row.DurationSeconds / 60.0;
        double?[] percentiles =
        [
            table.PercentileOf("gold_per_min", row.Gpm),
            table.PercentileOf("xp_per_min", row.Xpm),
            table.PercentileOf("kills_per_min", row.Kills / minutes),
            table.PercentileOf("last_hits_per_min", row.LastHits / minutes),
            table.PercentileOf("hero_damage_per_min", row.HeroDamage / minutes),
        ];
        var known = percentiles.OfType<double>().ToList();
        return known.Count == 0 ? null : (int)Math.Round(100 * known.Average(), MidpointRounding.AwayFromZero);
    }

    private async Task<Dictionary<int, HeroBenchmarks>> LoadBenchmarksAsync(IEnumerable<int> heroIds, CancellationToken ct)
    {
        var loaded = await Task.WhenAll(heroIds.Select(async hero => (hero, table: await GetBenchmarksAsync(hero, ct).ConfigureAwait(false))))
            .ConfigureAwait(false);
        return loaded.ToDictionary(x => x.hero, x => x.table);
    }

    /// <summary>A cached table, fetched once per hero; a failed fetch is removed so the next request tries again.</summary>
    private async Task<HeroBenchmarks> GetBenchmarksAsync(int heroId, CancellationToken ct)
    {
        var entry = _benchmarks.GetOrAdd(heroId, h => new Lazy<Task<HeroBenchmarks>>(() => FetchBenchmarksAsync(h)));
        try
        {
            return await entry.Value.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (Exception) when (entry.Value.IsFaulted || entry.Value.IsCanceled)
        {
            _benchmarks.TryRemove(new KeyValuePair<int, Lazy<Task<HeroBenchmarks>>>(heroId, entry));
            throw;
        }
    }

    private async Task<HeroBenchmarks> FetchBenchmarksAsync(int heroId)
    {
        var body = await GetStringAsync($"benchmarks?hero_id={Id(heroId)}", CancellationToken.None).ConfigureAwait(false);
        return HeroBenchmarks.Parse(body) ?? throw new StatsApiException("OpenDota benchmarks answer is unreadable.", null);
    }

    private async Task<string> GetStringAsync(string pathAndQuery, CancellationToken ct)
    {
        var key = apiKey();
        var url = BaseUrl + pathAndQuery;
        if (!string.IsNullOrWhiteSpace(key))
        {
            url += (pathAndQuery.Contains('?') ? "&" : "?") + "api_key=" + Uri.EscapeDataString(key);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", AppInfo.UserAgent);
        try
        {
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                // OpenDota reports the calls left today with every answer; none left means only tomorrow helps.
                var daily = response.Headers.TryGetValues("X-Rate-Limit-Remaining-Day", out var left) && left.FirstOrDefault() == "0";
                throw new RateLimitedException(Service, RetryAfter(response), daily);
            }

            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                throw new StatsApiException($"OpenDota request failed with HTTP {code} {response.ReasonPhrase}.", code);
            }

            return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }
        catch (HttpRequestException e)
        {
            throw new StatsApiException($"OpenDota request failed: {Redact(e.Message, key)}", null);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new StatsApiException("OpenDota request timed out.", null);
        }
    }

    private static TimeSpan RetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta && delta > TimeSpan.Zero)
        {
            return delta;
        }

        if (header?.Date is { } date && date > DateTimeOffset.UtcNow)
        {
            return date - DateTimeOffset.UtcNow;
        }

        return DefaultRetryAfter;
    }

    private static string Redact(string text, string? key)
    {
        var scrubbed = KeyParameter().Replace(text, "api_key=***");
        return string.IsNullOrEmpty(key) ? scrubbed : scrubbed.Replace(key, "***", StringComparison.Ordinal);
    }

    private static string Id(long value) => value.ToString(CultureInfo.InvariantCulture);

    [GeneratedRegex(@"api_key=[^&\s]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeyParameter();
}
