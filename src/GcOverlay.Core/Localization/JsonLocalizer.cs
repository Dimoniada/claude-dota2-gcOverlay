using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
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

    /// <summary>The text for <paramref name="key"/>, formatted with <paramref name="args"/>; <see cref="TextKey"/> args are localized first.</summary>
    string Get(string key, params object[] args);
}

/// <summary>
/// Reads flat <c>&lt;language&gt;.json</c> files (key → text with <c>{0}</c> placeholders) from one folder. A missing key
/// falls back to English, then shows as <c>[key]</c> and is logged once. An unknown language falls back to "en".
/// </summary>
public sealed class JsonLocalizer : ILocalizer
{
    private const string Fallback = "en";
    private readonly IReadOnlyDictionary<string, string> _texts;
    private readonly IReadOnlyDictionary<string, string> _fallbackTexts;
    private readonly ILogger<JsonLocalizer> _logger;
    private readonly ConcurrentDictionary<string, bool> _reportedMissing = new();

    public JsonLocalizer(string folder, string language, ILogger<JsonLocalizer> logger)
    {
        _logger = logger;
        Languages = Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>().Order(StringComparer.Ordinal).ToList()
            : [];
        Language = Languages.Contains(language) ? language : Fallback;
        _fallbackTexts = Read(Path.Combine(folder, Fallback + ".json"));
        _texts = Language == Fallback ? _fallbackTexts : Read(Path.Combine(folder, Language + ".json"));
        if (Languages.Count == 0)
        {
            Languages = [Fallback];
        }
    }

    public string Language { get; }

    public IReadOnlyList<string> Languages { get; }

    public string Get(string key, params object[] args)
    {
        if (!_texts.TryGetValue(key, out var text) && !_fallbackTexts.TryGetValue(key, out text))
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
            return string.Format(CultureInfo.InvariantCulture, text, resolved);
        }
        catch (FormatException)
        {
            return text;
        }
    }

    private static Dictionary<string, string> Read(string path)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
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
}
