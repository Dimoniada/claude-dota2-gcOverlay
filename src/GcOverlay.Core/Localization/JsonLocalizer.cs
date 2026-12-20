using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using GcOverlay.Core.Json;
using GcOverlay.Core.Scoring;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Localization;

/// <summary>All UI text comes through here (design 6.6).</summary>
public interface ILocalizer
{
    /// <summary>The language in use, e.g. "en".</summary>
    string Language { get; }

    /// <summary>The languages found among the resource files.</summary>
    IReadOnlyList<string> Languages { get; }

    /// <summary>Raised after <see cref="Use"/> switched to another language, on the caller's thread.</summary>
    event Action? LanguageChanged;

    /// <summary>Switches the language; an unknown one falls back to English.</summary>
    void Use(string language);

    /// <summary>The language's own name from its file ("language.name"), e.g. "Русский"; the code if it has none.</summary>
    string DisplayName(string language);

    /// <summary>The text for <paramref name="key"/>, formatted with <paramref name="args"/>; <see cref="TextKey"/> args are localized first.</summary>
    string Get(string key, params object[] args);
}

/// <summary>
/// Reads flat <c>&lt;language&gt;.json</c> files (key → text with <c>{0}</c> placeholders) from one folder. A missing key
/// falls back to English, then shows as <c>[key]</c> and is logged once. An unknown language falls back to "en".
/// A plural block <c>{N:p:one|few|many}</c> becomes the form for argument N's number (<see cref="PluralRules"/>).
/// </summary>
public sealed partial class JsonLocalizer : ILocalizer
{
    private const string Fallback = "en";
    private const string NameKey = "language.name";
    private readonly string _folder;
    private readonly IReadOnlyDictionary<string, string> _fallbackTexts;
    private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
    private readonly ILogger<JsonLocalizer> _logger;
    private readonly ConcurrentDictionary<string, bool> _reportedMissing = new();
    private volatile Current _current;

    public JsonLocalizer(string folder, string language, ILogger<JsonLocalizer> logger)
    {
        _folder = folder;
        _logger = logger;
        var found = Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>().Order(StringComparer.Ordinal).ToList()
            : [];
        Languages = found.Count == 0 ? [Fallback] : found;
        _fallbackTexts = Read(Fallback);
        foreach (var code in found)
        {
            var texts = code == Fallback ? _fallbackTexts : Read(code);
            if (texts.TryGetValue(NameKey, out var name) && !string.IsNullOrWhiteSpace(name))
            {
                _names[code] = name;
            }
        }

        _current = Load(language);
    }

    public event Action? LanguageChanged;

    public string Language => _current.Language;

    public IReadOnlyList<string> Languages { get; }

    public void Use(string language)
    {
        var resolved = Resolve(language);
        if (resolved == _current.Language)
        {
            return;
        }

        _current = Load(resolved);
        LanguageChanged?.Invoke();
    }

    public string DisplayName(string language) => _names.TryGetValue(language, out var name) ? name : language;

    public string Get(string key, params object[] args)
    {
        var current = _current;
        string language;
        if (current.Texts.TryGetValue(key, out var text))
        {
            language = current.Language;
        }
        else if (_fallbackTexts.TryGetValue(key, out text))
        {
            language = Fallback;
        }
        else
        {
            if (_reportedMissing.TryAdd(key, true))
            {
                _logger.LogWarning("Missing UI text for key {Key}", key);
            }

            return $"[{key}]";
        }

        if (args.Length == 0)
        {
            return text;
        }

        var resolved = args.Select(a => a is TextKey tk ? Get(tk.Key) : a).ToArray();
        try
        {
            return string.Format(CultureInfo.InvariantCulture, ExpandPlurals(text, language, resolved), resolved);
        }
        catch (FormatException)
        {
            return text;
        }
    }

    private string Resolve(string language) => Languages.Contains(language) ? language : Fallback;

    private Current Load(string language)
    {
        var resolved = Resolve(language);
        return new Current(resolved, resolved == Fallback ? _fallbackTexts : Read(resolved));
    }

    /// <summary>Replaces each <c>{N:p:…}</c> with the form for argument N; too few forms or no number gives the last form.</summary>
    private static string ExpandPlurals(string text, string language, object[] args) =>
        !text.Contains(":p:", StringComparison.Ordinal) ? text : PluralBlock().Replace(text, match =>
        {
            var forms = match.Groups[2].Value.Split('|');
            var index = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (index >= args.Length || WholeNumber(args[index]) is not { } n)
            {
                return forms[^1];
            }

            var position = PluralRules.Categories(language).ToList().IndexOf(PluralRules.Category(language, n));
            return forms[Math.Clamp(position, 0, forms.Length - 1)];
        });

    private static long? WholeNumber(object value) => value switch
    {
        int i => i,
        long l => l,
        short s => s,
        byte b => b,
        uint u => u,
        ushort us => us,
        sbyte sb => sb,
        ulong ul when ul <= long.MaxValue => (long)ul,
        _ => null,
    };

    [GeneratedRegex(@"\{(\d{1,2}):p:([^{}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex PluralBlock();

    private Dictionary<string, string> Read(string language)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var path = Path.Combine(_folder, language + ".json");
        try
        {
            using var doc = File.Exists(path) ? JsonRead.TryParse(File.ReadAllText(path)) : null;
            if (doc?.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in doc.RootElement.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.String))
                {
                    texts[p.Name] = p.Value.GetString()!;
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Unreadable file: every key falls back.
        }

        return texts;
    }

    private sealed record Current(string Language, IReadOnlyDictionary<string, string> Texts);
}
