using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using GcOverlay.Core.Json;

namespace GcOverlay.Core.Steam;

/// <summary>
/// Steam Web API client. The key is read on every request, travels only in request URLs to api.steampowered.com,
/// and is scrubbed from errors.
/// </summary>
public sealed partial class SteamWebApiClient(HttpClient http, Func<string?> apiKey) : ISteamWebApi
{
    private const string BaseUrl = "https://api.steampowered.com";
    private const int MaxIdsPerCall = 100;
    private const uint DotaAppId = 570;

    public SteamWebApiClient(HttpClient http, string apiKey)
        : this(http, () => apiKey)
    {
    }

    public bool HasKey => !string.IsNullOrWhiteSpace(apiKey());

    private string Key => Uri.EscapeDataString(apiKey() ?? string.Empty);

    public async Task<PlayerSummary?> GetPlayerSummaryAsync(ulong steamId64, CancellationToken ct)
    {
        var body = await GetSummariesBodyAsync([steamId64], ct).ConfigureAwait(false);
        using var doc = ParseOrThrow(body, "GetPlayerSummaries");
        return SummaryElements(doc).FirstOrDefault() is { ValueKind: JsonValueKind.Object } p
            ? ToSummary(p, steamId64, body)
            : null;
    }

    public async Task<IReadOnlyList<PlayerSummary>> GetPlayerSummariesAsync(IReadOnlyCollection<ulong> steamIds, CancellationToken ct)
    {
        var result = new List<PlayerSummary>();
        foreach (var chunk in steamIds.Chunk(MaxIdsPerCall))
        {
            var body = await GetSummariesBodyAsync(chunk, ct).ConfigureAwait(false);
            using var doc = ParseOrThrow(body, "GetPlayerSummaries");
            foreach (var p in SummaryElements(doc).Where(p => p.ValueKind == JsonValueKind.Object))
            {
                if (ParseIdString(p, "steamid") is { } id)
                {
                    result.Add(ToSummary(p, id, p.GetRawText()));
                }
            }
        }

        return result;
    }

    public async Task<int?> GetSteamLevelAsync(ulong steamId64, CancellationToken ct)
    {
        var body = await GetAsync($"/IPlayerService/GetSteamLevel/v1/?key={Key}&steamid={Id(steamId64)}", "GetSteamLevel", ct)
            .ConfigureAwait(false);
        using var doc = ParseOrThrow(body, "GetSteamLevel");
        return JsonRead.Int(JsonRead.Object(doc.RootElement, "response"), "player_level");
    }

    public async Task<OwnedGames?> GetOwnedGamesAsync(ulong steamId64, CancellationToken ct)
    {
        var body = await GetAsync(
            $"/IPlayerService/GetOwnedGames/v1/?key={Key}&steamid={Id(steamId64)}&include_played_free_games=1&include_appinfo=0",
            "GetOwnedGames",
            ct).ConfigureAwait(false);
        using var doc = ParseOrThrow(body, "GetOwnedGames");
        var response = JsonRead.Object(doc.RootElement, "response");
        if (JsonRead.Int(response, "game_count") is not { } count)
        {
            return null;
        }

        int? dotaMinutes = null;
        if (JsonRead.Array(response, "games") is { } games)
        {
            dotaMinutes = games.EnumerateArray()
                .Where(g => JsonRead.Long(g, "appid") == DotaAppId)
                .Select(g => JsonRead.Int(g, "playtime_forever"))
                .FirstOrDefault();
        }

        return new OwnedGames(count, dotaMinutes);
    }

    public async Task<int?> GetFriendCountAsync(ulong steamId64, CancellationToken ct)
    {
        string body;
        try
        {
            body = await GetAsync(
                $"/ISteamUser/GetFriendList/v1/?key={Key}&steamid={Id(steamId64)}&relationship=friend",
                "GetFriendList",
                ct).ConfigureAwait(false);
        }
        catch (SteamApiException e) when (e.StatusCode == 401)
        {
            return null;
        }

        using var doc = ParseOrThrow(body, "GetFriendList");
        return JsonRead.Array(JsonRead.Object(doc.RootElement, "friendslist"), "friends")?.GetArrayLength();
    }

    public Task<string> GetRealtimeStatsRawAsync(ulong serverSteamId, CancellationToken ct) =>
        GetAsync($"/IDOTA2MatchStats_570/GetRealtimeStats/v1/?key={Key}&server_steam_id={Id(serverSteamId)}", "GetRealtimeStats", ct);

    public async Task<RealtimeMatch?> GetRealtimeStatsAsync(ulong serverSteamId, CancellationToken ct) =>
        RealtimeStatsParser.Parse(await GetRealtimeStatsRawAsync(serverSteamId, ct).ConfigureAwait(false));

    private Task<string> GetSummariesBodyAsync(IEnumerable<ulong> ids, CancellationToken ct) =>
        GetAsync($"/ISteamUser/GetPlayerSummaries/v2/?key={Key}&steamids={string.Join(',', ids.Select(Id))}", "GetPlayerSummaries", ct);

    private static IEnumerable<JsonElement> SummaryElements(JsonDocument doc) =>
        JsonRead.Array(JsonRead.Object(doc.RootElement, "response"), "players") is { } players
            ? players.EnumerateArray()
            : [];

    /// <summary>Summary fields are read strictly: a field of the wrong type counts as missing.</summary>
    private static PlayerSummary ToSummary(JsonElement p, ulong fallbackId, string raw) => new(
        SteamId64: ParseIdString(p, "steamid") ?? fallbackId,
        PersonaName: JsonRead.String(p, "personaname") ?? string.Empty,
        CommunityVisibilityState: JsonRead.Child(p, "communityvisibilitystate") is { ValueKind: JsonValueKind.Number } vis && vis.TryGetInt32(out var v) ? v : 0,
        TimeCreated: JsonRead.Child(p, "timecreated") is { ValueKind: JsonValueKind.Number } created && created.TryGetInt64(out var t) ? t : null,
        GameId: JsonRead.String(p, "gameid"),
        GameServerSteamId: ParseIdString(p, "gameserversteamid"),
        RawJson: raw);

    private static ulong? ParseIdString(JsonElement element, string name) =>
        ulong.TryParse(JsonRead.String(element, name), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n != 0 ? n : null;

    private static string Id(ulong id) => id.ToString(CultureInfo.InvariantCulture);

    private static JsonDocument ParseOrThrow(string body, string callName) =>
        JsonRead.TryParse(body) ?? throw new SteamApiException(null, $"{callName} returned an answer that isn't valid JSON.");

    private async Task<string> GetAsync(string pathAndQuery, string callName, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(BaseUrl + pathAndQuery, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                throw new SteamApiException(code, $"{callName} failed with HTTP {code} {response.ReasonPhrase}.");
            }

            return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }
        catch (HttpRequestException e)
        {
            throw new SteamApiException(null, $"{callName} failed: {Redact(e.Message)}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new SteamApiException(null, $"{callName} timed out.");
        }
    }

    private string Redact(string text)
    {
        var scrubbed = KeyParameter().Replace(text, "key=***");
        var key = apiKey();
        return string.IsNullOrEmpty(key) ? scrubbed : scrubbed.Replace(key, "***", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"key=[^&\s]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeyParameter();
}
