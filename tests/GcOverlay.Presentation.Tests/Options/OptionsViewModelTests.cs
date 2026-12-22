using GcOverlay.Core.Dota;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Keys;
using GcOverlay.Core.Settings;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Support;
using GcOverlay.Core.Updates;
using GcOverlay.Presentation.Options;
using Microsoft.Extensions.Time.Testing;
using static GcOverlay.Presentation.Tests.TestData;

namespace GcOverlay.Presentation.Tests.Options;

public class OptionsViewModelTests
{
    private readonly FakeSettingsService _settings = new();
    private readonly FakeStartup _startup = new();
    private readonly FakeUpdates _updates = new();
    private readonly FakeFeed _feed = new();
    private readonly FakeKeyChecker _keys = new();
    private readonly FakeDownloader _downloader = new();
    private readonly FakeTimeProvider _time = new(Now);
    private int _closes;
    private readonly List<string> _opened = [];

    private sealed class FakeStartup : IStartupRegistration
    {
        public bool Enabled { get; set; }

        public bool IsEnabled() => Enabled;

        public void SetEnabled(bool enabled) => Enabled = enabled;
    }

    private sealed class FakeFeed : IFeedInstaller
    {
        public int Reinstalls { get; private set; }

        public FeedStatus Current { get; set; } = FeedStatus.NotInstalled;

        public FeedStatus Status() => Current;

        public FeedStatus Reinstall()
        {
            Reinstalls++;
            return Current = FeedStatus.Installed;
        }

        public FeedStatus InstallTo(string dotaFolder) => Current = FeedStatus.Installed;

        public bool? CondebugActive() => false;
    }

    private OptionsViewModel NewVm(SupportLinks? support = null)
    {
        var vm = new OptionsViewModel(_settings, _startup, _updates, _feed, _keys, _downloader,
            support ?? new SupportLinks("https://ing", "https://wise", [1]), English, _time);
        vm.RequestClose += () => _closes++;
        vm.OpenUrl += _opened.Add;
        return vm;
    }

    [Fact]
    public void Knows_the_show_hotkey_so_options_can_skip_its_focus_move()
    {
        var vm = NewVm();

        Assert.True(vm.IsShowHotkey(new KeyCombo(false, true, false, 0x09)));
        Assert.False(vm.IsShowHotkey(new KeyCombo(false, false, false, 0x09)));

        _settings.Apply(_settings.Current with { ShowHotkey = new KeyCombo(true, false, false, 0x4F) });
        Assert.True(vm.IsShowHotkey(new KeyCombo(true, false, false, 0x4F)));
    }

    [Fact]
    public async Task Check_uses_the_typed_key_and_shows_works_in_green()
    {
        var vm = NewVm();
        vm.SteamKeyText = "typed-not-saved";

        await vm.CheckSteamKeyCommand.ExecuteAsync(null);

        Assert.Equal((KeyService.Steam, "typed-not-saved"), Assert.Single(_keys.Calls));
        Assert.Equal(("✓ Works", KeyCheckState.Good), (vm.SteamCheck.Text, vm.SteamCheck.State));
    }

    [Theory]
    [InlineData(KeyCheckResult.Rejected, "✗ STRATZ rejected this token", KeyCheckState.Bad)]
    [InlineData(KeyCheckResult.Limited, "! Limit reached, try again later", KeyCheckState.Warning)]
    [InlineData(KeyCheckResult.Unreachable, "! Couldn't reach STRATZ", KeyCheckState.Warning)]
    [InlineData(KeyCheckResult.Empty, "Enter a token first", KeyCheckState.Muted)]
    public async Task Each_result_has_its_words_and_color(KeyCheckResult result, string text, KeyCheckState state)
    {
        _keys.Answer = (_, _) => Task.FromResult(result);
        var vm = NewVm();

        await vm.CheckStratzTokenCommand.ExecuteAsync(null);

        Assert.Equal((text, state), (vm.StratzCheck.Text, vm.StratzCheck.State));
    }

    [Fact]
    public async Task Keys_and_tokens_are_named_right()
    {
        _keys.Answer = (_, _) => Task.FromResult(KeyCheckResult.Rejected);
        var vm = NewVm();

        await vm.CheckOpenDotaKeyCommand.ExecuteAsync(null);
        await vm.CheckSteamKeyCommand.ExecuteAsync(null);

        Assert.Equal("✗ OpenDota rejected this key", vm.OpenDotaCheck.Text);
        Assert.Equal("✗ Steam rejected this key", vm.SteamCheck.Text);
    }

    [Fact]
    public async Task Shows_checking_while_it_runs_and_drops_a_result_for_an_old_key()
    {
        var answer = new TaskCompletionSource<KeyCheckResult>();
        _keys.Answer = (_, _) => answer.Task;
        var vm = NewVm();
        vm.SteamKeyText = "first";

        var check = vm.CheckSteamKeyCommand.ExecuteAsync(null);
        Assert.Equal(("Checking...", KeyCheckState.Checking), (vm.SteamCheck.Text, vm.SteamCheck.State));

        vm.SteamKeyText = "second";
        answer.SetResult(KeyCheckResult.Works);
        await check;

        Assert.Equal(KeyCheckState.None, vm.SteamCheck.State);
        Assert.Equal(string.Empty, vm.SteamCheck.Text);
    }

    [Fact]
    public async Task Editing_a_key_clears_its_result()
    {
        var vm = NewVm();
        vm.OpenDotaKeyText = "od";
        await vm.CheckOpenDotaKeyCommand.ExecuteAsync(null);
        Assert.Equal(KeyCheckState.Good, vm.OpenDotaCheck.State);

        vm.OpenDotaKeyText = "od2";

        Assert.Equal(KeyCheckState.None, vm.OpenDotaCheck.State);
    }

    [Fact]
    public void Feed_section_says_when_the_port_is_taken()
    {
        var vm = NewVm();
        Assert.Null(vm.FeedProblemText);

        vm.FeedPortTaken = 52790;

        Assert.Equal("Port 52790 is blocked by another program or by Windows: close that program and restart gcOverlay, or restart Windows", vm.FeedProblemText);
    }

    [Fact]
    public void Size_and_transparency_apply_immediately()
    {
        var vm = NewVm();
        Assert.Equal(8, vm.TransparencyPercent);

        vm.SizePercent = 130;
        vm.TransparencyPercent = 30;

        Assert.Equal((130, 70), (_settings.Current.SizePercent, _settings.Current.OpacityPercent));
    }

    [Fact]
    public void Checkbox_applies_immediately_and_startup_follows()
    {
        var vm = NewVm();

        vm.AutoShow = false;
        vm.Autoupdate = false;
        vm.StartWithWindows = true;

        Assert.False(_settings.Current.AutoShow);
        Assert.False(_settings.Current.Autoupdate);
        Assert.True(_startup.Enabled);
    }

    [Fact]
    public void Hotkey_capture_applies_new_combo()
    {
        var vm = NewVm();
        Assert.Equal("Shift+Tab", vm.ShowHotkeyText);

        vm.BeginCaptureShowHotkeyCommand.Execute(null);
        Assert.True(vm.CapturingShowHotkey);
        Assert.Equal("Press keys...", vm.ShowHotkeyText);
        vm.OnKeyCaptured(new KeyCombo(true, false, true, 0x4F));

        Assert.False(vm.CapturingShowHotkey);
        Assert.Equal(new KeyCombo(true, false, true, 0x4F), _settings.Current.ShowHotkey);
        Assert.Equal("Ctrl+Alt+O", vm.ShowHotkeyText);
    }

    [Fact]
    public void Details_key_capture_takes_one_key()
    {
        var vm = NewVm();
        Assert.Equal("Ctrl", vm.DetailsKeyText);

        vm.BeginCaptureDetailsKeyCommand.Execute(null);
        vm.OnKeyCaptured(new KeyCombo(false, false, false, 0x12));

        Assert.Equal(0x12, _settings.Current.DetailsKey);
        Assert.Equal("Alt", vm.DetailsKeyText);
    }

    [Fact]
    public void Esc_cancels_capture()
    {
        var vm = NewVm();
        vm.BeginCaptureShowHotkeyCommand.Execute(null);

        vm.OnKeyCaptured(new KeyCombo(false, false, false, 0x1B));

        Assert.False(vm.CapturingShowHotkey);
        Assert.Equal(KeyCombo.ShowDefault, _settings.Current.ShowHotkey);
        Assert.Equal("Shift+Tab", vm.ShowHotkeyText);
    }

    [Fact]
    public void Games_change_applies_after_one_quiet_second()
    {
        var vm = NewVm();

        vm.GamesText = "20";
        _time.Advance(TimeSpan.FromMilliseconds(900));
        Assert.Equal(10, _settings.Current.GamesToAnalyze);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(20, _settings.Current.GamesToAnalyze);
    }

    [Fact]
    public void Fast_games_changes_cause_one_apply()
    {
        var vm = NewVm();

        for (var i = 0; i < 10; i++)
        {
            vm.GamesUpCommand.Execute(null);
            _time.Advance(TimeSpan.FromMilliseconds(100));
        }

        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal("20", vm.GamesText);
        Assert.Single(_settings.Applied, s => s.GamesToAnalyze != 10);
        Assert.Equal(20, _settings.Current.GamesToAnalyze);
    }

    [Fact]
    public void History_site_change_debounced()
    {
        var vm = NewVm();

        vm.HistorySite = HistorySite.OpenDota;
        Assert.Equal(HistorySite.Dotabuff, _settings.Current.HistorySite);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(HistorySite.OpenDota, _settings.Current.HistorySite);
    }

    [Theory]
    [InlineData("0", true)]
    [InlineData("51", true)]
    [InlineData("abc", true)]
    [InlineData("", true)]
    [InlineData("1", false)]
    [InlineData("50", false)]
    [InlineData("25", false)]
    public void Games_text_invalid_outside_1_to_50(string text, bool invalid)
    {
        var vm = NewVm();

        vm.GamesText = text;

        Assert.Equal(invalid, vm.GamesInvalid);
    }

    [Theory]
    [InlineData("99", "50")]
    [InlineData("0", "1")]
    [InlineData("abc", "10")]
    [InlineData(" 7 ", "7")]
    public void Commit_games_clamps_or_resets_to_10(string typed, string committed)
    {
        var vm = NewVm();
        vm.GamesText = typed;

        vm.CommitGamesCommand.Execute(null);
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(committed, vm.GamesText);
        Assert.False(vm.GamesInvalid);
        Assert.Equal(int.Parse(committed), _settings.Current.GamesToAnalyze);
    }

    [Fact]
    public void Keys_apply_only_on_commit()
    {
        var vm = NewVm();

        vm.SteamKeyText = "abc";
        vm.OpenDotaKeyText = "od";
        Assert.Equal(string.Empty, _settings.Current.SteamApiKey);

        vm.CommitKeysCommand.Execute(null);
        Assert.Equal("abc", _settings.Current.SteamApiKey);
        Assert.Equal("od", _settings.Current.OpenDotaKey);
    }

    [Fact]
    public void Cancel_restores_every_option_and_startup_and_never_saves()
    {
        _settings.Apply(_settings.Current with { SteamApiKey = "old-key" });
        var before = _settings.Current;
        var vm = NewVm();

        vm.SizePercent = 140;
        vm.TransparencyPercent = 45;
        vm.AutoShow = false;
        vm.StartWithWindows = true;
        vm.Language = "en";
        vm.BeginCaptureShowHotkeyCommand.Execute(null);
        vm.OnKeyCaptured(new KeyCombo(true, false, false, 0x4F));
        vm.HistorySite = HistorySite.Stratz;
        vm.GamesText = "30";
        _time.Advance(TimeSpan.FromSeconds(1));
        vm.SteamKeyText = "new-key";
        vm.CommitKeysCommand.Execute(null);
        vm.GamesText = "40";

        vm.CancelCommand.Execute(null);
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(before, _settings.Current);
        Assert.False(_startup.Enabled);
        Assert.Equal(0, _settings.Saves);
        Assert.Equal(1, _closes);
    }

    [Fact]
    public void Save_keeps_where_both_windows_are()
    {
        var vm = NewVm();
        _settings.Apply(_settings.Current with { OverlayLeft = 0.2, OverlayTop = 0.1 });
        vm.OnWindowMoved(640, 480);

        vm.SaveCommand.Execute(null);

        Assert.Equal((640, 480), (_settings.Current.OptionsX, _settings.Current.OptionsY));
        Assert.Equal((0.2, 0.1), (_settings.Current.OverlayLeft, _settings.Current.OverlayTop));
        Assert.Equal(1, _settings.Saves);
    }

    [Fact]
    public void Cancel_puts_both_windows_back()
    {
        _settings.Apply(_settings.Current with { OverlayLeft = 0.5, OverlayTop = 0.5, OptionsX = 10, OptionsY = 20 });
        var vm = NewVm();
        _settings.Apply(_settings.Current with { OverlayLeft = 0.2, OverlayTop = 0.1 });
        vm.OnWindowMoved(640, 480);

        vm.CancelCommand.Execute(null);

        Assert.Equal((0.5, 0.5), (_settings.Current.OverlayLeft, _settings.Current.OverlayTop));
        Assert.Equal((10, 20), (_settings.Current.OptionsX, _settings.Current.OptionsY));
        Assert.Equal(0, _settings.Saves);
    }

    [Fact]
    public void Save_writes_once_including_pending_debounce()
    {
        var vm = NewVm();
        vm.GamesText = "20";
        vm.HistorySite = HistorySite.OpenDota;

        vm.SaveCommand.Execute(null);

        Assert.Equal(20, _settings.Current.GamesToAnalyze);
        Assert.Equal(HistorySite.OpenDota, _settings.Current.HistorySite);
        Assert.Equal(1, _settings.Saves);
        Assert.Equal(1, _closes);
    }

    [Fact]
    public void Save_commits_typed_keys()
    {
        var vm = NewVm();
        vm.StratzTokenText = "typed";

        vm.SaveCommand.Execute(null);

        Assert.Equal("typed", _settings.Current.StratzToken);
    }

    [Fact]
    public void Stratz_warning_when_stratz_without_token()
    {
        var vm = NewVm();
        Assert.False(vm.StratzWarningVisible);

        vm.HistorySite = HistorySite.Stratz;
        Assert.True(vm.StratzWarningVisible);

        vm.StratzTokenText = "t";
        vm.CommitKeysCommand.Execute(null);
        Assert.False(vm.StratzWarningVisible);
    }

    [Fact]
    public async Task Github_limit_says_when_to_try_again()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _updates.Result = new UpdateCheck(UpdateStatus.RateLimited, null, null, RetryAt: new DateTimeOffset(2026, 12, 21, 3, 3, 0, TimeSpan.Zero));
        using var vm = NewVm();

        await vm.CheckUpdatesCommand.ExecuteAsync(null);

        Assert.Equal("GitHub's limit reached, try again after 03:03", vm.UpdateHint);
        Assert.False(vm.UpdateAvailable);
    }

    [Fact]
    public async Task Check_from_the_tray_opens_the_update_section_and_checks_once()
    {
        _updates.Result = new UpdateCheck(UpdateStatus.UpToDate, new AppVersion(1, 1), null);
        using var vm = NewVm();
        vm.Section = OptionsSection.General;

        await vm.ShowUpdateAndCheckAsync();

        Assert.Equal(OptionsSection.Update, vm.Section);
        Assert.Equal(1, _updates.Checks);
        Assert.Equal("You have the latest version", vm.UpdateHint);
    }

    [Theory]
    [InlineData(UpdateStatus.UpToDate, "You have the latest version", false)]
    [InlineData(UpdateStatus.Available, "Version 1.1 is available", true)]
    [InlineData(UpdateStatus.NoReleases, "No releases yet", false)]
    [InlineData(UpdateStatus.Failed, "Couldn't check for updates", false)]
    public async Task Check_updates_shows_each_result(UpdateStatus status, string hint, bool available)
    {
        _updates.Result = new UpdateCheck(status, status == UpdateStatus.Available ? new AppVersion(1, 1) : null,
            status == UpdateStatus.Available ? "https://github.com/release" : null);
        var vm = NewVm();

        await vm.CheckUpdatesCommand.ExecuteAsync(null);

        Assert.Equal(hint, vm.UpdateHint);
        Assert.Equal(available, vm.UpdateAvailable);
        if (available)
        {
            vm.OpenReleaseCommand.Execute(null);
            Assert.Equal(["https://github.com/release"], _opened);
        }
    }

    [Fact]
    public void Reinstall_not_undone_by_cancel()
    {
        var vm = NewVm();
        Assert.Equal("Not installed", vm.FeedStatusText);

        Assert.Equal(FeedStatus.NotInstalled, vm.FeedState);
        vm.ReinstallFeedCommand.Execute(null);
        Assert.Equal("Installed", vm.FeedStatusText);
        Assert.Equal(FeedStatus.Installed, vm.FeedState);
        vm.CancelCommand.Execute(null);

        Assert.Equal(1, _feed.Reinstalls);
        Assert.Equal(FeedStatus.Installed, _feed.Current);
    }

    [Fact]
    public void Condebug_text_shown()
    {
        Assert.Equal("Dota2 launch option -condebug: not needed", NewVm().CondebugText);
    }

    [Fact]
    public void Qr_hidden_without_ing_link()
    {
        var withQr = NewVm();
        var withoutQr = NewVm(new SupportLinks(null, "https://wise", null));

        Assert.True(withQr.ShowQr);
        Assert.False(withoutQr.ShowQr);
        Assert.False(withoutQr.ShowIngLink);
        Assert.True(withoutQr.ShowWiseLink);
    }

    [Fact]
    public void Links_open_through_event()
    {
        var vm = NewVm();

        vm.OpenLinkCommand.Execute("https://wise");

        Assert.Equal(["https://wise"], _opened);
    }

    [Fact]
    public void Languages_are_sorted_by_native_name()
    {
        var l = OwnLocalizer(
            ("zh-CN", """{"language.name":"简体中文"}"""),
            ("uk", """{"language.name":"Українська"}"""),
            ("ru", """{"language.name":"Русский"}"""),
            ("pt-BR", """{"language.name":"Português (Brasil)"}"""),
            ("es", """{"language.name":"Español (Latinoamérica)"}"""));
        var vm = new OptionsViewModel(_settings, _startup, _updates, _feed, _keys, _downloader, new SupportLinks(null, null, null), l, _time);

        Assert.Equal(
            ["English", "Español (Latinoamérica)", "Português (Brasil)", "Русский", "Українська", "简体中文"],
            vm.Languages.Select(x => x.Name));
        Assert.Equal("en", vm.Languages[0].Code);
        Assert.Equal("Русский", vm.Languages[3].ToString());
    }

    [Fact]
    public void Options_texts_follow_a_language_switch()
    {
        var l = EnglishAndRussian();
        _updates.Result = new UpdateCheck(UpdateStatus.UpToDate, new AppVersion(1, 1), null);
        using var vm = new OptionsViewModel(_settings, _startup, _updates, _feed, _keys, _downloader, new SupportLinks(null, null, null), l, _time);
        vm.SteamCheck.Show(KeyCheckResult.Works);
        vm.CheckUpdatesCommand.Execute(null);
        Assert.Equal("Not installed", vm.FeedStatusText);

        l.Use("ru");

        Assert.Equal("Не установлен", vm.FeedStatusText);
        Assert.Equal("✓ Работает", vm.SteamCheck.Text);
        Assert.Equal("У вас последняя версия", vm.UpdateHint);
    }

    [Fact]
    public void Disposed_options_no_longer_follow_the_language()
    {
        var l = EnglishAndRussian();
        var vm = new OptionsViewModel(_settings, _startup, _updates, _feed, _keys, _downloader, new SupportLinks(null, null, null), l, _time);

        vm.Dispose();
        l.Use("ru");

        Assert.Equal("Not installed", vm.FeedStatusText);
    }

    private static UpdateCheck Installable(bool immutable = true) =>
        new(UpdateStatus.Available, new AppVersion(1, 2), "https://github.com/release",
            new InstallerAsset("gcOverlay-Setup-1.2.exe", "https://github.com/x/gcOverlay-Setup-1.2.exe", "ab", 10), immutable);

    [Fact]
    public async Task Install_now_downloads_then_asks_the_app_to_install()
    {
        _updates.Result = Installable();
        var vm = NewVm();
        var requested = new List<(string, AppVersion)>();
        vm.InstallRequested += (path, version) => requested.Add((path, version));
        var hints = new List<string>();
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.UpdateHint))
            {
                hints.Add(vm.UpdateHint);
            }
        };

        await vm.CheckUpdatesCommand.ExecuteAsync(null);
        Assert.True(vm.CanInstallUpdate);
        Assert.Equal("Install 1.2", vm.InstallUpdateText);

        await vm.InstallUpdateCommand.ExecuteAsync(null);

        Assert.Contains("Downloading 45%", hints);
        Assert.Equal("Installing...", vm.UpdateHint);
        Assert.Equal([(FakeDownloader.Path, new AppVersion(1, 2))], requested);
    }

    [Fact]
    public async Task Failed_download_says_so_and_can_be_retried()
    {
        _updates.Result = Installable();
        _downloader.FailNext = true;
        var vm = NewVm();
        await vm.CheckUpdatesCommand.ExecuteAsync(null);

        await vm.InstallUpdateCommand.ExecuteAsync(null);

        Assert.Equal("Couldn't download the update", vm.UpdateHint);
        Assert.True(vm.CanInstallUpdate);
        Assert.True(vm.InstallUpdateCommand.CanExecute(null));
    }

    [Fact]
    public async Task Release_that_cannot_be_verified_offers_only_the_release_page()
    {
        _updates.Result = Installable(immutable: false);
        var vm = NewVm();

        await vm.CheckUpdatesCommand.ExecuteAsync(null);

        Assert.False(vm.CanInstallUpdate);
        Assert.True(vm.UpdateAvailable);
    }

    [Fact]
    public void Overlay_section_warns_while_dota2_is_in_exclusive_fullscreen()
    {
        var mode = DisplayMode.ExclusiveFullscreen;
        using var vm = new OptionsViewModel(_settings, _startup, _updates, _feed, _keys, _downloader,
            new SupportLinks(null, null, null), English, _time, displayMode: () => mode);

        Assert.True(vm.ExclusiveFullscreen);
        Assert.Equal("Dota2 is in Exclusive Fullscreen: the overlay can't show", vm.ExclusiveFullscreenText);

        mode = DisplayMode.Borderless;
        vm.Section = OptionsSection.General;
        vm.Section = OptionsSection.Overlay;

        Assert.False(vm.ExclusiveFullscreen);
    }

    [Theory]
    [InlineData(DisplayMode.Borderless)]
    [InlineData(DisplayMode.Windowed)]
    [InlineData(DisplayMode.Unknown)]
    public void Overlay_section_has_no_warning_in_other_modes(DisplayMode mode)
    {
        using var vm = new OptionsViewModel(_settings, _startup, _updates, _feed, _keys, _downloader,
            new SupportLinks(null, null, null), English, _time, displayMode: () => mode);

        Assert.False(vm.ExclusiveFullscreen);
    }
}
