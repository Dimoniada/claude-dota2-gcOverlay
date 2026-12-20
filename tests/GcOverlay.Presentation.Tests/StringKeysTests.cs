using System.Reflection;
using System.Text.Json;

namespace GcOverlay.Presentation.Tests;

public class StringKeysTests
{
    private static readonly HashSet<string> EnglishKeys = LoadKeys();

    private static HashSet<string> LoadKeys()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Strings", "en.json")));
        return doc.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
    }

    [Fact]
    public void Every_string_key_exists_in_en_json()
    {
        var keys = typeof(StringKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        Assert.NotEmpty(keys);
        Assert.All(keys, key => Assert.Contains(key, EnglishKeys));
    }

    [Theory]
    [InlineData("reason.record")]
    [InlineData("reason.performanceHigh")]
    [InlineData("reason.heroPool")]
    [InlineData("reason.lowMatches")]
    [InlineData("reason.returnAfterBreak")]
    [InlineData("reason.kda")]
    [InlineData("reason.partyShare")]
    [InlineData("reason.steamAge")]
    [InlineData("reason.steamLevel")]
    [InlineData("reason.steamGames")]
    [InlineData("reason.steamFriends")]
    [InlineData("reason.dotaHours")]
    [InlineData("reason.partnerOf")]
    [InlineData("reason.queuesWith")]
    [InlineData("reason.winsWith")]
    [InlineData("reason.performanceLow")]
    [InlineData("error.rateLimited")]
    [InlineData("error.loadFailed")]
    [InlineData("rank.herald")]
    [InlineData("rank.guardian")]
    [InlineData("rank.crusader")]
    [InlineData("rank.archon")]
    [InlineData("rank.legend")]
    [InlineData("rank.ancient")]
    [InlineData("rank.divine")]
    [InlineData("rank.immortal")]
    public void Every_reason_and_error_key_used_by_core_exists(string key) => Assert.Contains(key, EnglishKeys);
}
