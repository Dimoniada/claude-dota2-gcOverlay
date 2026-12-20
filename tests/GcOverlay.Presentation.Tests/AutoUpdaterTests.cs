using GcOverlay.Core.Updates;
using Microsoft.Extensions.Time.Testing;
using static GcOverlay.Presentation.Tests.TestData;

namespace GcOverlay.Presentation.Tests;

public class AutoUpdaterTests
{
    private static readonly InstallerAsset Asset = new("gcOverlay-Setup-1.2.exe", "https://github.com/x/releases/download/v1.2/gcOverlay-Setup-1.2.exe", "ab", 10);
    private readonly FakeSettingsService _settings = new();
    private readonly FakeTimeProvider _time = new(Now);
    private readonly FakeUpdates _updates = new();
    private readonly FakeDownloader _downloader = new();
    private readonly List<(string Path, AppVersion Version)> _installs = [];
    private readonly List<AppVersion> _notices = [];
    private bool _safe = true;

    public AutoUpdaterTests() => _settings.Apply(_settings.Current with { Autoupdate = true });

    private AutoUpdater Start()
    {
        var updater = new AutoUpdater(_updates, _downloader, _settings, _time, () => _safe);
        updater.InstallReady += (path, version) => _installs.Add((path, version));
        updater.UpdateNotInstallable += _notices.Add;
        updater.Start();
        return updater;
    }

    private static UpdateCheck Available(InstallerAsset? installer = null, bool immutable = true) =>
        new(UpdateStatus.Available, new AppVersion(1, 2), "https://github.com/x/releases/tag/v1.2", installer ?? Asset, immutable);

    [Fact]
    public void Checks_at_start_and_every_six_hours()
    {
        using var updater = Start();
        Assert.Equal(1, _updates.Checks);

        _time.Advance(TimeSpan.FromHours(5));
        Assert.Equal(1, _updates.Checks);

        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(2, _updates.Checks);
    }

    [Fact]
    public void No_background_checks_with_autoupdate_off()
    {
        _settings.Apply(_settings.Current with { Autoupdate = false });

        using var updater = Start();
        _time.Advance(TimeSpan.FromHours(13));

        Assert.Equal(0, _updates.Checks);
    }

    [Fact]
    public void Verified_update_installs_when_not_in_a_match()
    {
        _updates.Result = Available();

        using var updater = Start();

        Assert.Equal([(FakeDownloader.Path, new AppVersion(1, 2))], _installs);
    }

    [Fact]
    public void Waits_for_a_safe_moment_then_installs_once()
    {
        _updates.Result = Available();
        _safe = false;

        using var updater = Start();
        _time.Advance(TimeSpan.FromMinutes(3));
        Assert.Empty(_installs);

        _safe = true;
        _time.Advance(TimeSpan.FromMinutes(1));
        _time.Advance(TimeSpan.FromHours(7));

        Assert.Single(_installs);
        Assert.Equal(1, _downloader.Downloads);
    }

    [Fact]
    public void Failed_download_is_tried_again_at_the_next_check()
    {
        _updates.Result = Available();
        _downloader.FailNext = true;

        using var updater = Start();
        Assert.Empty(_installs);

        _time.Advance(TimeSpan.FromHours(6));

        Assert.Single(_installs);
    }

    [Fact]
    public void Release_that_cannot_be_verified_is_only_announced_once()
    {
        _updates.Result = Available(immutable: false);

        using var updater = Start();
        _time.Advance(TimeSpan.FromHours(6));

        Assert.Empty(_installs);
        Assert.Equal(0, _downloader.Downloads);
        Assert.Equal([new AppVersion(1, 2)], _notices);
    }

    [Fact]
    public void Up_to_date_does_nothing()
    {
        _updates.Result = new UpdateCheck(UpdateStatus.UpToDate, new AppVersion(1, 1), null);

        using var updater = Start();

        Assert.Empty(_installs);
        Assert.Empty(_notices);
        Assert.Equal(0, _downloader.Downloads);
    }

    private sealed class FakeUpdates : IUpdateService
    {
        public UpdateCheck Result { get; set; } = new(UpdateStatus.UpToDate, new AppVersion(1, 1), null);

        public int Checks { get; private set; }

        public Task<UpdateCheck> CheckAsync(CancellationToken ct)
        {
            Checks++;
            return Task.FromResult(Result);
        }
    }
}
