using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using GcOverlay.Core.Json;
using GcOverlay.Core.Stats;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Settings;

/// <summary>
/// Reads and writes settings.json (camelCase). Keys are stored only DPAPI-protected. Reading is lenient per field:
/// a broken or out-of-range field falls back or is clamped without losing the others; an unreadable file gives the
/// defaults and is written fresh.
/// </summary>
public sealed class SettingsStore(string path, ISecretProtector protector, ILogger<SettingsStore> logger)
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    public string FilePath => path;

    /// <summary>True when the file existed before the last <see cref="Load"/> (false on first run).</summary>
    public bool Existed { get; private set; }

    public AppSettings Load()
    {
        Existed = File.Exists(path);
        string? text = null;
        try
        {
            text = Existed ? File.ReadAllText(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Settings file can't be read, using defaults: {Message}", e.Message);
        }

        using var doc = text is null ? null : JsonRead.TryParse(text);
        if (doc?.RootElement.ValueKind != JsonValueKind.Object)
        {
            if (Existed)
            {
                logger.LogWarning("Settings file is broken; using defaults and writing a fresh one.");
            }

            var defaults = new AppSettings();
            TrySave(defaults);
            return defaults;
        }

        return Read(doc.RootElement).Normalize();
    }

    public void Save(AppSettings settings)
    {
        var s = settings.Normalize();
        var json = new JsonObject
        {
            ["language"] = s.Language,
            ["showHotkey"] = new JsonObject
            {
                ["ctrl"] = s.ShowHotkey.Ctrl,
                ["shift"] = s.ShowHotkey.Shift,
                ["alt"] = s.ShowHotkey.Alt,
                ["key"] = s.ShowHotkey.Key,
            },
            ["detailsKey"] = s.DetailsKey,
            ["autoShow"] = s.AutoShow,
            ["gamesToAnalyze"] = s.GamesToAnalyze,
            ["sizePercent"] = s.SizePercent,
            ["opacityPercent"] = s.OpacityPercent,
            ["historySite"] = s.HistorySite.ToString(),
            ["autoupdate"] = s.Autoupdate,
            ["overlayLeft"] = s.OverlayLeft,
            ["overlayTop"] = s.OverlayTop,
            ["optionsX"] = s.OptionsX,
            ["optionsY"] = s.OptionsY,
            ["gsiPort"] = s.GsiPort,
            ["dotaFolder"] = s.DotaFolder,
        };
        AddProtected(json, "steamApiKeyProtected", s.SteamApiKey);
        AddProtected(json, "stratzTokenProtected", s.StratzToken);
        AddProtected(json, "openDotaKeyProtected", s.OpenDotaKey);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, json.ToJsonString(WriteOptions), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temp, path, overwrite: true);
    }

    private AppSettings Read(JsonElement root)
    {
        var defaults = new AppSettings();
        var hotkey = JsonRead.Object(root, "showHotkey");
        var showHotkey = JsonRead.Int(hotkey, "key") is { } key
            ? new KeyCombo(JsonRead.Bool(hotkey, "ctrl") ?? false, JsonRead.Bool(hotkey, "shift") ?? false, JsonRead.Bool(hotkey, "alt") ?? false, key)
            : defaults.ShowHotkey;

        return new AppSettings
        {
            Language = JsonRead.String(root, "language") ?? defaults.Language,
            ShowHotkey = showHotkey,
            DetailsKey = JsonRead.Int(root, "detailsKey") ?? defaults.DetailsKey,
            AutoShow = JsonRead.Bool(root, "autoShow") ?? defaults.AutoShow,
            GamesToAnalyze = JsonRead.Int(root, "gamesToAnalyze") ?? defaults.GamesToAnalyze,
            SizePercent = JsonRead.Int(root, "sizePercent") ?? defaults.SizePercent,
            OpacityPercent = JsonRead.Int(root, "opacityPercent") ?? defaults.OpacityPercent,
            SteamApiKey = ReadProtected(root, "steamApiKeyProtected", "Steam Web API key"),
            StratzToken = ReadProtected(root, "stratzTokenProtected", "STRATZ token"),
            OpenDotaKey = ReadProtected(root, "openDotaKeyProtected", "OpenDota key"),
            HistorySite = Enum.TryParse<HistorySite>(JsonRead.String(root, "historySite"), ignoreCase: true, out var site) && Enum.IsDefined(site)
                ? site
                : defaults.HistorySite,
            Autoupdate = JsonRead.Bool(root, "autoupdate") ?? defaults.Autoupdate,
            OverlayLeft = JsonRead.Double(root, "overlayLeft"),
            OverlayTop = JsonRead.Double(root, "overlayTop"),
            OptionsX = JsonRead.Int(root, "optionsX"),
            OptionsY = JsonRead.Int(root, "optionsY"),
            GsiPort = JsonRead.Int(root, "gsiPort") ?? defaults.GsiPort,
            DotaFolder = JsonRead.String(root, "dotaFolder"),
        };
    }

    private string ReadProtected(JsonElement root, string field, string what)
    {
        if (JsonRead.String(root, field) is not { Length: > 0 } stored)
        {
            return string.Empty;
        }

        if (protector.Unprotect(stored) is { } plain)
        {
            return plain;
        }

        logger.LogWarning("The saved {What} can't be read (was it saved by another Windows user?); it was cleared.", what);
        return string.Empty;
    }

    private void AddProtected(JsonObject json, string field, string value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            json[field] = protector.Protect(value);
        }
    }

    private void TrySave(AppSettings settings)
    {
        try
        {
            Save(settings);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Settings file can't be written: {Message}", e.Message);
        }
    }
}
