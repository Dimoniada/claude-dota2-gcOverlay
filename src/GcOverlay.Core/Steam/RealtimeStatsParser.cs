using System.Text.Json;
using GcOverlay.Core.Json;

namespace GcOverlay.Core.Steam;

/// <summary>Reads GetRealtimeStats answers. Lenient: odd shapes give null or skip the odd part, never an exception.</summary>
public static class RealtimeStatsParser
{
    public static RealtimeMatch? Parse(string json)
    {
        using var doc = JsonRead.TryParse(json);
        if (doc is null || JsonRead.Object(doc.RootElement, "match") is not { } match)
        {
            return null;
        }

        var players = new List<RealtimePlayer>();
        if (JsonRead.Array(doc.RootElement, "teams") is { } teams)
        {
            foreach (var team in teams.EnumerateArray())
            {
                if (team.ValueKind != JsonValueKind.Object || JsonRead.Array(team, "players") is not { } list)
                {
                    continue;
                }

                var teamNumber = JsonRead.Int(team, "team_number") ?? 0;
                foreach (var p in list.EnumerateArray())
                {
                    if (JsonRead.Long(p, "accountid") is not ({ } id and > 0 and <= uint.MaxValue))
                    {
                        continue;
                    }

                    players.Add(new RealtimePlayer(
                        AccountId: (uint)id,
                        Name: JsonRead.String(p, "name") ?? string.Empty,
                        TeamNumber: JsonRead.Int(p, "team") ?? teamNumber,
                        TeamSlot: JsonRead.Int(p, "team_slot") ?? 0,
                        HeroId: JsonRead.Int(p, "heroid") ?? 0));
                }
            }
        }

        return new RealtimeMatch(
            MatchId: JsonRead.ULong(match, "match_id") ?? 0,
            GameState: JsonRead.Int(match, "game_state") ?? 0,
            Players: players);
    }
}
