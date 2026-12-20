using GcOverlay.Core.Dota;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Settings;
using GcOverlay.Core.Tests.TestDoubles;

namespace GcOverlay.Core.Tests.Gsi;

public class FeedInstallerTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly GsiConfig _config = new(52791, "listener-token");
    private readonly SettingsService _settings;

    public FeedInstallerTests() =>
        _settings = new SettingsService(new SettingsStore(_temp.Combine("settings.json"), new ReversingProtector(), new CapturingLogger<SettingsStore>()));

    public void Dispose() => _temp.Dispose();

    private string NewDotaFolder(string name = "dota 2 beta")
    {
        var folder = _temp.Combine(name);
        Directory.CreateDirectory(Path.Combine(folder, "game", "dota"));
        return folder;
    }

    private FeedInstaller NewInstaller() =>
        new(_config, _settings, new DotaInstallLocator(new FakeRegistry()), () => null, () => null);

    [Fact]
    public void Reinstall_writes_the_listener_token()
    {
        var dota = NewDotaFolder();
        _settings.Apply(_settings.Current with { DotaFolder = dota });

        Assert.Equal(FeedStatus.Installed, NewInstaller().Reinstall());

        Assert.Equal("listener-token", GsiConfigWriter.TryReadToken(dota));
        var file = Path.Combine(dota, "game", "dota", "cfg", "gamestate_integration", GsiConfigWriter.FileName);
        Assert.Contains("52791", File.ReadAllText(file));
    }

    [Fact]
    public void Install_to_chosen_folder_saves_it_and_status_uses_it()
    {
        var dota = NewDotaFolder();
        var installer = NewInstaller();
        Assert.Equal(FeedStatus.DotaNotFound, installer.Status());

        Assert.Equal(FeedStatus.Installed, installer.InstallTo(dota));

        Assert.Equal(dota, _settings.Current.DotaFolder);
        Assert.Equal(FeedStatus.Installed, installer.Status());
        var reloaded = new SettingsStore(_temp.Combine("settings.json"), new ReversingProtector(), new CapturingLogger<SettingsStore>()).Load();
        Assert.Equal(dota, reloaded.DotaFolder);
    }

    [Fact]
    public void Install_to_a_folder_that_is_not_dota_is_refused()
    {
        var notDota = _temp.Combine("random");
        Directory.CreateDirectory(notDota);

        Assert.Equal(FeedStatus.DotaNotFound, NewInstaller().InstallTo(notDota));
        Assert.Null(_settings.Current.DotaFolder);
        Assert.False(Directory.Exists(Path.Combine(notDota, "game")));
    }

    [Fact]
    public void Dota_not_found_without_folder()
    {
        var installer = NewInstaller();

        Assert.Equal(FeedStatus.DotaNotFound, installer.Status());
        Assert.Equal(FeedStatus.DotaNotFound, installer.Reinstall());
    }

    [Fact]
    public void Config_with_another_token_counts_as_not_installed()
    {
        var dota = NewDotaFolder();
        _settings.Apply(_settings.Current with { DotaFolder = dota });
        GsiConfigWriter.Install(dota, new GsiConfig(52791, "old-token"));

        Assert.Equal(FeedStatus.NotInstalled, NewInstaller().Status());
    }

    [Fact]
    public void Condebug_unknown_without_steam_folder() =>
        Assert.Null(NewInstaller().CondebugActive());
}
