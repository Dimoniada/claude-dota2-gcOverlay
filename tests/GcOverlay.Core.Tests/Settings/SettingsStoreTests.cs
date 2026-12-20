using GcOverlay.Core.Settings;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Settings;

public class SettingsStoreTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly CapturingLogger<SettingsStore> _logger = new();

    private string FilePath => _temp.Combine("GcOverlay", "settings.json");

    private SettingsStore NewStore() => new(FilePath, new ReversingProtector(), _logger);

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Missing_file_gives_defaults_and_writes_file()
    {
        var settings = NewStore().Load();

        Assert.Equal(new AppSettings(), settings);
        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void Defaults_match_the_design()
    {
        var s = new AppSettings();

        Assert.Equal("en", s.Language);
        Assert.Equal(new KeyCombo(false, true, false, 0x09), s.ShowHotkey);
        Assert.Equal(0x11, s.DetailsKey);
        Assert.False(s.AutoShow);
        Assert.Equal((10, 100, 92), (s.GamesToAnalyze, s.SizePercent, s.OpacityPercent));
        Assert.Equal(HistorySite.Dotabuff, s.HistorySite);
        Assert.True(s.Autoupdate);
        Assert.Equal(52790, s.GsiPort);
        Assert.Null(s.DotaFolder);
        Assert.Null(s.OverlayLeft);
    }

    [Fact]
    public void Round_trip_keeps_every_field()
    {
        var settings = new AppSettings
        {
            Language = "en",
            ShowHotkey = new KeyCombo(true, false, true, 0x4F),
            DetailsKey = 0x12,
            AutoShow = false,
            GamesToAnalyze = 25,
            SizePercent = 120,
            OpacityPercent = 70,
            SteamApiKey = "steam-key",
            StratzToken = "stratz-token",
            OpenDotaKey = "od-key",
            HistorySite = HistorySite.Stratz,
            Autoupdate = false,
            OverlayLeft = 0.25,
            OverlayTop = 0.1,
            OptionsX = -1200,
            OptionsY = 340,
            GsiPort = 52800,
            DotaFolder = @"D:\Games\dota 2 beta",
        };

        NewStore().Save(settings);

        Assert.Equal(settings, NewStore().Load());
    }

    [Fact]
    public void Broken_json_gives_defaults_and_rewrites()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ this is not json");

        var settings = NewStore().Load();

        Assert.Equal(new AppSettings(), settings);
        Assert.Contains("\"gamesToAnalyze\"", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Out_of_range_values_are_clamped()
    {
        Write("{\"gamesToAnalyze\":0,\"opacityPercent\":5,\"sizePercent\":500,\"gsiPort\":5,\"overlayLeft\":3.5}");
        var low = NewStore().Load();
        Write("{\"gamesToAnalyze\":99, \"sizePercent\":10}");
        var high = NewStore().Load();

        Assert.Equal((1, 20, 150), (low.GamesToAnalyze, low.OpacityPercent, low.SizePercent));
        Assert.Equal(52790, low.GsiPort);
        Assert.Equal(1.0, low.OverlayLeft);
        Assert.Equal(50, high.GamesToAnalyze);
        Assert.Equal(70, high.SizePercent);
    }

    [Fact]
    public void Unknown_enum_text_falls_back_to_default()
    {
        Write("{\"historySite\":\"Dotabuffz\",\"gamesToAnalyze\":\"twelve\",\"autoShow\":\"yes\",\"steamApiKeyProtected\":\"enc:yek\"}");

        var settings = NewStore().Load();

        Assert.Equal(HistorySite.Dotabuff, settings.HistorySite);
        Assert.Equal(10, settings.GamesToAnalyze);
        Assert.False(settings.AutoShow);
        Assert.Equal("key", settings.SteamApiKey);
    }

    [Fact]
    public void Keys_never_written_in_plain_text()
    {
        NewStore().Save(new AppSettings { SteamApiKey = "PLAIN-STEAM", StratzToken = "PLAIN-STRATZ", OpenDotaKey = "PLAIN-OD" });

        var text = File.ReadAllText(FilePath);

        Assert.DoesNotContain("PLAIN-", text);
        Assert.Contains("steamApiKeyProtected", text);
    }

    [Fact]
    public void Empty_keys_are_not_written()
    {
        NewStore().Save(new AppSettings());

        Assert.DoesNotContain("Protected", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Unreadable_protected_key_becomes_empty()
    {
        Write("{\"steamApiKeyProtected\":\"made-by-another-user\",\"gamesToAnalyze\":20}");

        var settings = NewStore().Load();

        Assert.Equal(string.Empty, settings.SteamApiKey);
        Assert.Equal(20, settings.GamesToAnalyze);
        Assert.Contains(_logger.Entries, e => e.Message.Contains("Steam", StringComparison.Ordinal));
        Assert.DoesNotContain(_logger.Entries, e => e.Message.Contains("made-by-another-user", StringComparison.Ordinal));
    }

    private void Write(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, json);
    }
}
