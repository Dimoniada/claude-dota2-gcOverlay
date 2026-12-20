using System.Text.Json;
using GcOverlay.Core.Json;

namespace GcOverlay.Core.Stats.OpenDota;

/// <summary>One row of <c>/players/{id}/matches</c> with the projected fields.</summary>
internal sealed record OpenDotaMatchRow(
    ulong MatchId,
    DateTimeOffset StartTime,
    int HeroId,
    bool IsRadiant,
    bool Won,
    int LobbyType,
    int GameMode,
    int Kills,
    int Deaths,
    int Assists,
    int Gpm,
    int Xpm,
    int LastHits,
    int HeroDamage,
    int DurationSeconds,
    int? PartySize)
{
    public GameRecord ToGame(int? performancePct) => new(
        MatchId, StartTime, HeroId, IsRadiant, Won, LobbyType == 7, Kills, Deaths, Assists, Gpm, performancePct, PartySize, null);
}

/// <summary>Lenient readers for OpenDota answers: odd parts are skipped, never thrown on.</summary>
internal static class OpenDotaParser
{
    public static (string? Name, int? RankTier, bool IsMatchDataPublic) ParseProfile(string json)
    {
        using var doc = JsonRead.TryParse(json);
        var root = doc?.RootElement;
        var profile = JsonRead.Object(root, "profile");
        var hidden = JsonRead.Child(profile, "fh_unavailable")?.ValueKind == JsonValueKind.True;
        return (JsonRead.String(profile, "personaname"), JsonRead.Int(root, "rank_tier"), !hidden);
    }

    public static int? ParseWinLoss(string json)
    {
        using var doc = JsonRead.TryParse(json);
        var win = JsonRead.Int(doc?.RootElement, "win");
        var lose = JsonRead.Int(doc?.RootElement, "lose");
        return win is null && lose is null ? null : (win ?? 0) + (lose ?? 0);
    }

    /// <summary>Rows in the order OpenDota sent them (newest first); unfinished games without a winner are skipped.</summary>
    public static List<OpenDotaMatchRow> ParseMatches(string json)
    {
        var rows = new List<OpenDotaMatchRow>();
        using var doc = JsonRead.TryParse(json);
        if (doc?.RootElement.ValueKind != JsonValueKind.Array)
        {
            return rows;
        }

        foreach (var m in doc.RootElement.EnumerateArray())
        {
            var radiantWin = JsonRead.Child(m, "radiant_win")?.ValueKind;
            if (JsonRead.ULong(m, "match_id") is not { } matchId
                || JsonRead.Int(m, "player_slot") is not { } slot
                || radiantWin is not (JsonValueKind.True or JsonValueKind.False))
            {
                continue;
            }

            var isRadiant = slot < 128;
            rows.Add(new OpenDotaMatchRow(
                MatchId: matchId,
                StartTime: DateTimeOffset.FromUnixTimeSeconds(JsonRead.Long(m, "start_time") ?? 0),
                HeroId: JsonRead.Int(m, "hero_id") ?? 0,
                IsRadiant: isRadiant,
                Won: isRadiant == (radiantWin == JsonValueKind.True),
                LobbyType: JsonRead.Int(m, "lobby_type") ?? -1,
                GameMode: JsonRead.Int(m, "game_mode") ?? -1,
                Kills: JsonRead.Int(m, "kills") ?? 0,
                Deaths: JsonRead.Int(m, "deaths") ?? 0,
                Assists: JsonRead.Int(m, "assists") ?? 0,
                Gpm: JsonRead.Int(m, "gold_per_min") ?? 0,
                Xpm: JsonRead.Int(m, "xp_per_min") ?? 0,
                LastHits: JsonRead.Int(m, "last_hits") ?? 0,
                HeroDamage: JsonRead.Int(m, "hero_damage") ?? 0,
                DurationSeconds: JsonRead.Int(m, "duration") ?? 0,
                PartySize: JsonRead.Int(m, "party_size")));
        }

        return rows;
    }

    public static List<Peer> ParsePeers(string json)
    {
        var peers = new List<Peer>();
        using var doc = JsonRead.TryParse(json);
        if (doc?.RootElement.ValueKind != JsonValueKind.Array)
        {
            return peers;
        }

        foreach (var p in doc.RootElement.EnumerateArray())
        {
            if (JsonRead.Long(p, "account_id") is { } id and > 0 and <= uint.MaxValue)
            {
                peers.Add(new Peer((uint)id, JsonRead.Int(p, "with_games") ?? 0, JsonRead.Int(p, "with_win") ?? 0));
            }
        }

        return peers;
    }
}
