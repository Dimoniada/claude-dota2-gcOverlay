using System.Globalization;
using System.Text.Json;

namespace GcOverlay.Core.Gsi;

/// <summary>
/// Lenient reader for Dota GSI payloads. Unknown or missing parts become null or empty; it never throws
/// for an unexpected shape, only reports false for text that isn't JSON.
/// </summary>
public static class GsiParser
{
    private const string TeamPrefix = "team";
    private const string PlayerPrefix = "player";

    public static bool TryParse(string json, out GsiSnapshot snapshot)
    {
        snapshot = GsiSnapshot.Empty;
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return false;
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return true;
            }

            var map = Child(root, "map");
            var player = Child(root, "player");
            var hero = Child(root, "hero");
            var players = ReadSpectatorPlayers(player, hero);

            snapshot = new GsiSnapshot(
                MatchId: String(map, "matchid"),
                GameState: String(map, "game_state"),
                ClockTime: Int(map, "clock_time"),
                OwnSteamId64: ULong(player, "steamid"),
                OwnHeroId: players.Count == 0 && Int(hero, "id") is > 0 and var heroId ? heroId : null,
                IsSpectating: players.Count > 0,
                Players: players);
            return true;
        }
    }

    private static List<GsiPlayer> ReadSpectatorPlayers(JsonElement? player, JsonElement? hero)
    {
        var result = new List<GsiPlayer>();
        if (player is not { ValueKind: JsonValueKind.Object } players)
        {
            return result;
        }

        foreach (var team in players.EnumerateObject())
        {
            if (!TryNumberAfter(team.Name, TeamPrefix, out var teamNumber) || team.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var slot in team.Value.EnumerateObject())
            {
                if (!TryNumberAfter(slot.Name, PlayerPrefix, out var slotNumber)
                    || ULong(slot.Value, "steamid") is not { } steamId)
                {
                    continue;
                }

                var heroInfo = Child(Child(hero, team.Name), slot.Name);
                result.Add(new GsiPlayer(
                    slotNumber,
                    teamNumber,
                    steamId,
                    String(slot.Value, "name") ?? string.Empty,
                    Int(heroInfo, "id"),
                    String(heroInfo, "name")));
            }
        }

        result.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        return result;
    }

    private static bool TryNumberAfter(string name, string prefix, out int number)
    {
        number = 0;
        return name.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(name.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    private static JsonElement? Child(JsonElement? parent, string name) =>
        parent is { ValueKind: JsonValueKind.Object } p && p.TryGetProperty(name, out var value) ? value : null;

    private static string? String(JsonElement? parent, string name) =>
        Child(parent, name) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;

    private static int? Int(JsonElement? parent, string name) =>
        Child(parent, name) switch
        {
            { ValueKind: JsonValueKind.Number } v when v.TryGetInt32(out var n) => n,
            { ValueKind: JsonValueKind.String } v when int.TryParse(v.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) => n,
            _ => null,
        };

    private static ulong? ULong(JsonElement? parent, string name) =>
        Child(parent, name) switch
        {
            { ValueKind: JsonValueKind.String } v when ulong.TryParse(v.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n != 0 => n,
            { ValueKind: JsonValueKind.Number } v when v.TryGetUInt64(out var n) && n != 0 => n,
            _ => null,
        };
}
