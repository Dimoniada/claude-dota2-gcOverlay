using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GcOverlay.Core.Steam;

/// <summary>Steam Web API client. The key travels only in request URLs to api.steampowered.com and is scrubbed from errors.</summary>
public sealed partial class SteamWebApiClient(HttpClient http, string apiKey) : ISteamWebApi
{
    private const string BaseUrl = "https://api.steampowered.com";

    public async Task<PlayerSummary?> GetPlayerSummaryAsync(ulong steamId64, CancellationToken ct)
    {
        var id = steamId64.ToString(CultureInfo.InvariantCulture);
        var body = await GetAsync($"/ISteamUser/GetPlayerSummaries/v2/?key={apiKey}&steamids={id}", "GetPlayerSummaries", ct)
            .ConfigureAwait(false);

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("response", out var response)
                || !response.TryGetProperty("players", out var players)
                || players.ValueKind != JsonValueKind.Array
                || players.GetArrayLength() == 0)
            {
                return null;
            }

            var p = players[0];
            return new PlayerSummary(
                SteamId64: ParseULong(p, "steamid") ?? steamId64,
                PersonaName: ReadString(p, "personaname") ?? string.Empty,
                CommunityVisibilityState: p.TryGetProperty("communityvisibilitystate", out var vis) && vis.TryGetInt32(out var v) ? v : 0,
                TimeCreated: p.TryGetProperty("timecreated", out var created) && created.TryGetInt64(out var t) ? t : null,
                GameId: ReadString(p, "gameid"),
                GameServerSteamId: ParseULong(p, "gameserversteamid"),
                LobbySteamId: ReadString(p, "lobbysteamid"),
                RawJson: body);
        }
        catch (JsonException)
        {
            throw new SteamApiException(null, "GetPlayerSummaries returned an answer that isn't valid JSON.");
        }
    }

    public Task<string> GetRealtimeStatsRawAsync(ulong serverSteamId, CancellationToken ct)
    {
        var id = serverSteamId.ToString(CultureInfo.InvariantCulture);
        return GetAsync($"/IDOTA2MatchStats_570/GetRealtimeStats/v1/?key={apiKey}&server_steam_id={id}", "GetRealtimeStats", ct);
    }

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
        return string.IsNullOrEmpty(apiKey) ? scrubbed : scrubbed.Replace(apiKey, "***", StringComparison.Ordinal);
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static ulong? ParseULong(JsonElement element, string name) =>
        ulong.TryParse(ReadString(element, name), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n != 0 ? n : null;

    [GeneratedRegex(@"key=[^&\s]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeyParameter();
}
