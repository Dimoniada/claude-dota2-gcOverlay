using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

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
    [InlineData("reason.smurfFlag")]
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

    [Fact]
    public void Every_key_in_the_window_layouts_exists_in_en_json()
    {
        var app = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "src", "GcOverlay.App"));
        var keys = Directory.GetFiles(app, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"Binding \[([a-zA-Z]+\.[a-zA-Z.]+)\]").Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();

        Assert.True(keys.Count > 50, $"only {keys.Count} keys found under {app}");
        Assert.All(keys, key => Assert.Contains(key, EnglishKeys));
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;
}
