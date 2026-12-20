using System.Text.Json;
using System.Text.RegularExpressions;
using GcOverlay.Core.Localization;
using Microsoft.Extensions.Logging.Abstractions;

namespace GcOverlay.Presentation.Tests;

/// <summary>Every language file says the same things as English, with the same numbers and valid plural forms (design 6.8).</summary>
public partial class TranslationFileTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Strings");

    public static TheoryData<string> AllLanguages => [.. Codes()];

    public static TheoryData<string> Translations => [.. Codes().Where(c => c != "en")];

    private static IEnumerable<string> Codes() =>
        Directory.GetFiles(Folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).Order(StringComparer.Ordinal);

    private static Dictionary<string, string> Read(string code) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Folder, code + ".json")))!;

    [GeneratedRegex(@"\{(\d+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\{(\d+):p:([^{}]*)\}")]
    private static partial Regex PluralBlock();

    private static SortedSet<int> Placeholders(string text) =>
        [.. Placeholder().Matches(text).Select(m => int.Parse(m.Groups[1].Value))];

    [Fact]
    public void The_v1_1_languages_are_there() =>
        Assert.Equal(["en", "es", "pt-BR", "ru", "uk", "zh-CN"], Codes());

    [Theory]
    [MemberData(nameof(Translations))]
    public void Has_exactly_the_english_keys(string code)
    {
        var english = Read("en").Keys.ToHashSet();
        var translated = Read(code).Keys.ToHashSet();

        Assert.Empty(english.Except(translated));
        Assert.Empty(translated.Except(english));
    }

    [Theory]
    [MemberData(nameof(Translations))]
    public void Uses_the_same_numbers_as_english(string code)
    {
        var english = Read("en");
        foreach (var (key, text) in Read(code))
        {
            Assert.True(Placeholders(english[key]).SetEquals(Placeholders(text)), $"{code} {key}: \"{text}\" vs \"{english[key]}\"");
        }
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Plural_blocks_have_the_forms_of_the_language(string code)
    {
        var english = Read("en");
        foreach (var (key, text) in Read(code))
        {
            foreach (Match block in PluralBlock().Matches(text))
            {
                var index = int.Parse(block.Groups[1].Value);
                Assert.True(Placeholders(english[key]).Contains(index), $"{code} {key}: plural on {{{index}}}, which English doesn't have");
                Assert.True(block.Groups[2].Value.Split('|').Length == PluralRules.FormCount(code),
                    $"{code} {key}: \"{block.Value}\" needs {PluralRules.FormCount(code)} forms");
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Every_text_formats(string code)
    {
        var l = new JsonLocalizer(Folder, code, NullLogger<JsonLocalizer>.Instance);
        foreach (var (key, text) in Read(code))
        {
            var count = Placeholders(Read("en")[key]).DefaultIfEmpty(-1).Max() + 1;
            var result = l.Get(key, [.. Enumerable.Range(2, count).Cast<object>()]);
            Assert.DoesNotContain('{', result);
            Assert.False(count > 0 && result == text, $"{code} {key} did not format");
        }
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Has_a_native_name(string code)
    {
        var name = Read(code).GetValueOrDefault("language.name");

        Assert.False(string.IsNullOrWhiteSpace(name));
        Assert.NotEqual(code, name);
    }
}
