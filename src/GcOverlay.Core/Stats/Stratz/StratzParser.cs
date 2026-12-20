using System.Text.Json;
using GcOverlay.Core.Json;

namespace GcOverlay.Core.Stats.Stratz;

/// <summary>
/// Reads STRATZ's GraphQL answer. The field names follow STRATZ's public schema and are not yet checked against a
/// real answer (design 6.2); odd parts are skipped, and a missing (null) player gives null, which the client turns into an error for that player.
/// </summary>
internal static class StratzParser
{
    /// <summary>One history per requested account, in the requested order; null where STRATZ gave nothing for it.</summary>
    /// <exception cref="StatsApiException">The answer has GraphQL errors and no data, or isn't JSON.</exception>
    public static List<PlayerHistory?> Parse(string json, IReadOnlyList<uint> accountIds, double impScale)
    {
        using var doc = JsonRead.TryParse(json) ?? throw new StatsApiException("STRATZ answer isn't valid JSON.", null);
        var data = JsonRead.Object(doc.RootElement, "data");
        if (data is null && JsonRead.Array(doc.RootElement, "errors") is { } errors && errors.GetArrayLength() > 0)
        {
            var message = JsonRead.String(errors[0], "message") ?? "unknown error";
            throw new StatsApiException($"STRATZ returned an error: {Truncate(message, 200)}", null);
        }

        var histories = new List<PlayerHistory?>();
        for (var i = 0; i < accountIds.Count; i++)
        {
            histories.Add(JsonRead.Object(data, $"p{i}") is { } player ? ParsePlayer(player, accountIds[i], impScale) : null);
        }

        return histories;
    }

    private static PlayerHistory ParsePlayer(JsonElement? player, uint accountId, double impScale)
    {
        var account = JsonRead.Object(player, "steamAccount");
        var games = new List<GameRecord>();
        if (JsonRead.Array(player, "matches") is { } matches)
        {
            foreach (var m in matches.EnumerateArray())
            {
                if (ParseGame(m, impScale) is { } game)
                {
                    games.Add(game);
                }
            }
        }

        return new PlayerHistory(
            accountId,
            JsonRead.String(account, "name"),
            JsonRead.Int(account, "seasonRank"),
            JsonRead.Child(account, "isAnonymous")?.ValueKind != JsonValueKind.True,
            JsonRead.Int(player, "matchCount"),
            games.OrderByDescending(g => g.StartTime).ToList(),
            HistoryProvider.Stratz);
    }

    private static GameRecord? ParseGame(JsonElement m, double impScale)
    {
        if (JsonRead.ULong(m, "id") is not { } matchId
            || JsonRead.Array(m, "players") is not { } players
            || players.GetArrayLength() == 0)
        {
            return null;
        }

        var p = players[0];
        var isRadiant = JsonRead.Child(p, "isRadiant")?.ValueKind == JsonValueKind.True;
        var won = JsonRead.Child(p, "isVictory")?.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => isRadiant == (JsonRead.Child(m, "didRadiantWin")?.ValueKind == JsonValueKind.True),
        };
        var lobby = JsonRead.Child(m, "lobbyType");
        var ranked = lobby?.ValueKind == JsonValueKind.String
            ? string.Equals(lobby.Value.GetString(), "RANKED", StringComparison.OrdinalIgnoreCase)
            : JsonRead.Int(m, "lobbyType") == 7;
        int? performance = JsonRead.Child(p, "imp")?.ValueKind == JsonValueKind.Number && JsonRead.Int(p, "imp") is { } imp
            ? (int)Math.Round(100 / (1 + Math.Exp(-imp / impScale)), MidpointRounding.AwayFromZero)
            : null;

        return new GameRecord(
            matchId,
            DateTimeOffset.FromUnixTimeSeconds(JsonRead.Long(m, "startDateTime") ?? 0),
            JsonRead.Int(p, "heroId") ?? 0,
            isRadiant,
            won,
            ranked,
            JsonRead.Int(p, "kills") ?? 0,
            JsonRead.Int(p, "deaths") ?? 0,
            JsonRead.Int(p, "assists") ?? 0,
            JsonRead.Int(p, "goldPerMinute") ?? 0,
            performance,
            null,
            JsonRead.Long(p, "partyId"));
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];
}
