using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Keys;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Settings;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Support;
using GcOverlay.Core.Updates;

namespace GcOverlay.Presentation.Options;

public enum OptionsSection
{
    General,
    Overlay,
    DataSources,
    Update,
}

/// <summary>
/// The options window (design goal 4). Every option takes effect at once; "Games to analyze" and the data source wait
/// for 1 quiet second so fast changes cause one reload; keys apply when committed. Save writes everything, Cancel
/// (also × and Esc) puts every option back, the startup entry included, and writes nothing.
/// </summary>
public sealed partial class OptionsViewModel : ObservableObject, IDisposable
{
    private const int EscapeKey = 0x1B;
    private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(1);

    private readonly ISettingsService _settings;
    private readonly IKeyChecker _keys;
    private readonly IStartupRegistration _startup;
    private readonly IUpdateService _updates;
    private readonly IFeedInstaller _feed;
    private readonly ILocalizer _l;
    private readonly Action<Action> _dispatch;
    private readonly AppSettings _snapshot;
    private (int X, int Y)? _windowSpot;
    private readonly bool _startupSnapshot;
    private readonly ITimer _debounceTimer;
    private readonly bool _ready;
    private int? _pendingGames;
    private HistorySite? _pendingSite;
    private string? _releaseUrl;
    private readonly bool _condebugActive;
    private UpdateCheck? _lastCheck;
    private UpdateStep _updateStep;
    private int _downloadPercent;
    private bool _installing;
    private readonly IUpdateDownloader _downloads;

    private enum UpdateStep
    {
        None,
        Checking,
        Checked,
        Downloading,
        Installing,
        DownloadFailed,
    }

    /// <summary>Reports on the caller's thread, unlike <see cref="Progress{T}"/>, which posts.</summary>
    private sealed class InlineProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }

    /// <param name="dispatch">Runs debounced changes on the UI thread; inline by default.</param>
    public OptionsViewModel(
        ISettingsService settings,
        IStartupRegistration startup,
        IUpdateService updates,
        IFeedInstaller feed,
        IKeyChecker keys,
        IUpdateDownloader downloads,
        SupportLinks support,
        ILocalizer l,
        TimeProvider time,
        Action<Action>? dispatch = null)
    {
        _settings = settings;
        _startup = startup;
        _updates = updates;
        _feed = feed;
        _keys = keys;
        _downloads = downloads;
        SteamCheck = new KeyCheckViewModel("Steam", isToken: false, l);
        StratzCheck = new KeyCheckViewModel("STRATZ", isToken: true, l);
        OpenDotaCheck = new KeyCheckViewModel("OpenDota", isToken: false, l);
        _l = l;
        _dispatch = dispatch ?? (action => action());
        _snapshot = settings.Current;
        _startupSnapshot = startup.IsEnabled();
        _debounceTimer = time.CreateTimer(_ => _dispatch(FlushPending), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        var current = settings.Current;
        StartWithWindows = _startupSnapshot;
        Language = current.Language;
        AutoShow = current.AutoShow;
        SizePercent = current.SizePercent;
        TransparencyPercent = 100 - current.OpacityPercent;
        HistorySite = current.HistorySite;
        Autoupdate = current.Autoupdate;
        GamesText = current.GamesToAnalyze.ToString(CultureInfo.InvariantCulture);
        SteamKeyText = current.SteamApiKey;
        StratzTokenText = current.StratzToken;
        OpenDotaKeyText = current.OpenDotaKey;
        Support = support;
        UpdateHint = string.Empty;
        FeedState = feed.Status();
        FeedStatusText = FeedText(FeedState);
        _condebugActive = feed.CondebugActive() == true;
        // Native names, alphabetically (owner, 2026-12-20): English, Español, Português, Русский, Українська, 简体中文.
        var byName = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase);
        Languages = [.. l.Languages.Select(code => new LanguageItem(code, l.DisplayName(code))).OrderBy(x => x.Name, byName)];
        _l.LanguageChanged += OnLanguageChanged;
        _ready = true;
    }

    public event Action? RequestClose;

    public event Action<string>? OpenUrl;

    /// <summary>The picker's languages: code and native name, sorted by name.</summary>
    public IReadOnlyList<LanguageItem> Languages { get; }

    public IReadOnlyList<HistorySite> Sites { get; } = Enum.GetValues<HistorySite>();

    public string VersionText => AppVersion.Current.ToString();

    [ObservableProperty]
    public partial OptionsSection Section { get; set; }

    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    [ObservableProperty]
    public partial string Language { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHotkeyText))]
    public partial bool CapturingShowHotkey { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DetailsKeyText))]
    public partial bool CapturingDetailsKey { get; set; }

    /// <summary>True for the current show hotkey: Options lets the overlay toggle and skips its own focus move (Shift+Tab).</summary>
    public bool IsShowHotkey(KeyCombo pressed) => pressed == _settings.Current.ShowHotkey;

    public string ShowHotkeyText => CapturingShowHotkey ? _l.Get(StringKeys.OptionsPressKeys) : KeyNames.Format(_settings.Current.ShowHotkey);

    public string DetailsKeyText => CapturingDetailsKey ? _l.Get(StringKeys.OptionsPressKeys) : KeyNames.Key(_settings.Current.DetailsKey);

    [ObservableProperty]
    public partial bool AutoShow { get; set; }

    [ObservableProperty]
    public partial int SizePercent { get; set; }

    /// <summary>
    /// The overlay's transparency, 0 to 80 % (owner, 2026-12-20: "Transparency" is the common word in other languages).
    /// The settings keep its opposite, the opacity (100 - transparency), so saved settings carry over unchanged.
    /// </summary>
    [ObservableProperty]
    public partial int TransparencyPercent { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StratzWarningVisible))]
    public partial HistorySite HistorySite { get; set; }

    [ObservableProperty]
    public partial bool Autoupdate { get; set; }

    [ObservableProperty]
    public partial string GamesText { get; set; }

    [ObservableProperty]
    public partial bool GamesInvalid { get; set; }

    [ObservableProperty]
    public partial string SteamKeyText { get; set; }

    [ObservableProperty]
    public partial string StratzTokenText { get; set; }

    [ObservableProperty]
    public partial string OpenDotaKeyText { get; set; }

    /// <summary>Results of the Check buttons, one per key (owner, 2026-12-20).</summary>
    public KeyCheckViewModel SteamCheck { get; }

    public KeyCheckViewModel StratzCheck { get; }

    public KeyCheckViewModel OpenDotaCheck { get; }

    [RelayCommand]
    private Task CheckSteamKey() => RunCheck(KeyService.Steam, SteamCheck, () => SteamKeyText);

    [RelayCommand]
    private Task CheckStratzToken() => RunCheck(KeyService.Stratz, StratzCheck, () => StratzTokenText);

    [RelayCommand]
    private Task CheckOpenDotaKey() => RunCheck(KeyService.OpenDota, OpenDotaCheck, () => OpenDotaKeyText);

    /// <summary>Checks the key as typed (also before Save). A result that arrives after the key was edited is dropped.</summary>
    private async Task RunCheck(KeyService service, KeyCheckViewModel check, Func<string> typed)
    {
        var key = typed() ?? string.Empty;
        check.Start();
        var result = await _keys.CheckAsync(service, key, CancellationToken.None);
        if ((typed() ?? string.Empty) == key)
        {
            check.Show(result);
        }
    }

    partial void OnSteamKeyTextChanged(string value) => SteamCheck?.Clear();

    partial void OnStratzTokenTextChanged(string value) => StratzCheck?.Clear();

    partial void OnOpenDotaKeyTextChanged(string value) => OpenDotaCheck?.Clear();

    public bool StratzWarningVisible => HistorySite == HistorySite.Stratz && string.IsNullOrWhiteSpace(_settings.Current.StratzToken);

    [ObservableProperty]
    public partial string FeedStatusText { get; set; }

    /// <summary>Colors the status: installed green, not installed amber, Dota not found red.</summary>
    [ObservableProperty]
    public partial FeedStatus FeedState { get; set; }

    public string CondebugText => _l.Get(_condebugActive ? StringKeys.OptionsCondebugActive : StringKeys.OptionsCondebugNotNeeded);

    /// <summary>Set when the game data feed could not listen because another program has its port.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FeedProblemText))]
    public partial int? FeedPortTaken { get; set; }

    public string? FeedProblemText => FeedPortTaken is { } port ? _l.Get(StringKeys.NoticeFeedPortTaken, port) : null;

    [ObservableProperty]
    public partial string UpdateHint { get; set; }

    [ObservableProperty]
    public partial bool UpdateAvailable { get; set; }

    /// <summary>A verified release was found: the wide button turns into "Install &lt;version&gt;".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InstallUpdateText))]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand))]
    public partial bool CanInstallUpdate { get; set; }

    public string InstallUpdateText => _lastCheck?.Latest is { } version ? _l.Get(StringKeys.UpdateInstall, version.ToString()) : string.Empty;

    /// <summary>The verified installer is downloaded: the app starts it and quits.</summary>
    public event Action<string, AppVersion>? InstallRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowQr), nameof(ShowIngLink), nameof(ShowWiseLink))]
    public partial SupportLinks Support { get; set; }

    public bool ShowQr => Support.IngUrl is not null && Support.IngQr is not null;

    public bool ShowIngLink => Support.IngUrl is not null;

    public bool ShowWiseLink => Support.WiseUrl is not null;

    /// <summary>A key or combination pressed while capturing; Esc cancels the capture.</summary>
    public void OnKeyCaptured(KeyCombo combo)
    {
        if (combo.Key != EscapeKey)
        {
            if (CapturingShowHotkey)
            {
                Apply(s => s with { ShowHotkey = combo });
            }
            else if (CapturingDetailsKey)
            {
                Apply(s => s with { DetailsKey = combo.Key });
            }
        }

        CapturingShowHotkey = false;
        CapturingDetailsKey = false;
    }

    public void Dispose()
    {
        _l.LanguageChanged -= OnLanguageChanged;
        _debounceTimer.Dispose();
    }

    [RelayCommand]
    private void BeginCaptureShowHotkey()
    {
        CapturingDetailsKey = false;
        CapturingShowHotkey = true;
    }

    [RelayCommand]
    private void BeginCaptureDetailsKey()
    {
        CapturingShowHotkey = false;
        CapturingDetailsKey = true;
    }

    [RelayCommand]
    private void GamesUp() => StepGames(+1);

    [RelayCommand]
    private void GamesDown() => StepGames(-1);

    [RelayCommand]
    private void CommitGames()
    {
        var games = int.TryParse(GamesText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? Math.Clamp(n, 1, 50)
            : 10;
        GamesText = games.ToString(CultureInfo.InvariantCulture);
    }

    [RelayCommand]
    private void CommitKeys()
    {
        Apply(s => s with { SteamApiKey = SteamKeyText.Trim(), StratzToken = StratzTokenText.Trim(), OpenDotaKey = OpenDotaKeyText.Trim() });
        OnPropertyChanged(nameof(StratzWarningVisible));
    }

    [RelayCommand]
    private void ReinstallFeed()
    {
        FeedState = _feed.Reinstall();
        FeedStatusText = FeedText(FeedState);
    }

    /// <summary>Tray "Check for updates...": show the Update section and press its button, unless a check is already running.</summary>
    public Task ShowUpdateAndCheckAsync()
    {
        Section = OptionsSection.Update;
        return CheckUpdatesCommand.IsRunning ? Task.CompletedTask : CheckUpdatesCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        _updateStep = UpdateStep.Checking;
        UpdateHint = UpdateHintText();
        UpdateAvailable = false;
        CanInstallUpdate = false;
        var check = await _updates.CheckAsync(CancellationToken.None).ConfigureAwait(true);
        _updateStep = UpdateStep.Checked;
        _lastCheck = check;
        _releaseUrl = check.ReleaseUrl;
        UpdateAvailable = check.Status == UpdateStatus.Available && check.ReleaseUrl is not null;
        // Only a verified release installs from here (design 6.8); any other newer one keeps the release page link.
        CanInstallUpdate = check is { Status: UpdateStatus.Available, Installer: not null, Immutable: true };
        UpdateHint = UpdateHintText();
    }

    /// <summary>"Install now" for a verified release: download with progress, then the app starts the installer.</summary>
    [RelayCommand(CanExecute = nameof(CanStartInstall))]
    private async Task InstallUpdateAsync()
    {
        if (_lastCheck is not { Latest: { } version } check)
        {
            return;
        }

        _installing = true;
        InstallUpdateCommand.NotifyCanExecuteChanged();
        _updateStep = UpdateStep.Downloading;
        _downloadPercent = 0;
        UpdateHint = UpdateHintText();
        try
        {
            var progress = new InlineProgress(percent => _dispatch(() =>
            {
                _downloadPercent = percent;
                UpdateHint = UpdateHintText();
            }));
            var path = await _downloads.DownloadAsync(check, progress, CancellationToken.None).ConfigureAwait(true);
            _updateStep = UpdateStep.Installing;
            UpdateHint = UpdateHintText();
            InstallRequested?.Invoke(path, version);
        }
        catch (UpdateException)
        {
            _updateStep = UpdateStep.DownloadFailed;
            UpdateHint = UpdateHintText();
        }
        finally
        {
            _installing = false;
            InstallUpdateCommand.NotifyCanExecuteChanged();
        }
    }

    private bool CanStartInstall() => CanInstallUpdate && !_installing;

    private string UpdateHintText() => _updateStep switch
    {
        UpdateStep.Checking => _l.Get(StringKeys.UpdateChecking),
        UpdateStep.Downloading => _l.Get(StringKeys.UpdateDownloading, _downloadPercent),
        UpdateStep.Installing => _l.Get(StringKeys.UpdateInstalling),
        UpdateStep.DownloadFailed => _l.Get(StringKeys.UpdateDownloadFailed),
        _ => _lastCheck?.Status switch
        {
            null => string.Empty,
            UpdateStatus.UpToDate => _l.Get(StringKeys.UpdateUpToDate),
            UpdateStatus.Available => _l.Get(StringKeys.UpdateAvailable, _lastCheck.Latest?.ToString() ?? string.Empty),
            UpdateStatus.NoReleases => _l.Get(StringKeys.UpdateNoReleases),
            _ => _l.Get(StringKeys.UpdateFailed),
        },
    };

    /// <summary>Every text this window computed itself is shown again in the new language.</summary>
    private void OnLanguageChanged()
    {
        FeedStatusText = FeedText(FeedState);
        UpdateHint = UpdateHintText();
        OnPropertyChanged(nameof(InstallUpdateText));
        OnPropertyChanged(nameof(CondebugText));
        OnPropertyChanged(nameof(FeedProblemText));
        OnPropertyChanged(nameof(ShowHotkeyText));
        OnPropertyChanged(nameof(DetailsKeyText));
        SteamCheck.RefreshText();
        StratzCheck.RefreshText();
        OpenDotaCheck.RefreshText();
    }

    [RelayCommand]
    private void OpenRelease()
    {
        if (_releaseUrl is { } url)
        {
            OpenUrl?.Invoke(url);
        }
    }

    [RelayCommand]
    private void OpenLink(string? url)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            OpenUrl?.Invoke(url);
        }
    }

    /// <summary>The options window moved; its spot (screen pixels) is kept on Save.</summary>
    public void OnWindowMoved(int x, int y) => _windowSpot = (x, y);

    [RelayCommand]
    private void Save()
    {
        CommitKeys();
        FlushPending();
        if (_windowSpot is { } spot)
        {
            _settings.Apply(_settings.Current with { OptionsX = spot.X, OptionsY = spot.Y });
        }

        _settings.Save();
        RequestClose?.Invoke();
    }

    [RelayCommand]
    private void Cancel()
    {
        _debounceTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _pendingGames = null;
        _pendingSite = null;
        _settings.Apply(_snapshot);
        if (_startup.IsEnabled() != _startupSnapshot)
        {
            _startup.SetEnabled(_startupSnapshot);
        }

        RequestClose?.Invoke();
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_ready)
        {
            _startup.SetEnabled(value);
        }
    }

    partial void OnLanguageChanged(string value) => Apply(s => s with { Language = value });

    partial void OnAutoShowChanged(bool value) => Apply(s => s with { AutoShow = value });

    partial void OnSizePercentChanged(int value) => Apply(s => s with { SizePercent = value });

    partial void OnTransparencyPercentChanged(int value) => Apply(s => s with { OpacityPercent = 100 - value });

    partial void OnAutoupdateChanged(bool value) => Apply(s => s with { Autoupdate = value });

    partial void OnHistorySiteChanged(HistorySite value)
    {
        if (_ready)
        {
            _pendingSite = value;
            RestartDebounce();
        }
    }

    partial void OnGamesTextChanged(string value)
    {
        var valid = int.TryParse(value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= 50;
        GamesInvalid = !valid;
        if (valid && _ready)
        {
            _pendingGames = n;
            RestartDebounce();
        }
    }

    private void StepGames(int delta)
    {
        var current = int.TryParse(GamesText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? n
            : _pendingGames ?? _settings.Current.GamesToAnalyze;
        GamesText = Math.Clamp(current + delta, 1, 50).ToString(CultureInfo.InvariantCulture);
    }

    private void RestartDebounce() => _debounceTimer.Change(Debounce, Timeout.InfiniteTimeSpan);

    private void FlushPending()
    {
        if (_pendingGames is null && _pendingSite is null)
        {
            return;
        }

        var games = _pendingGames;
        var site = _pendingSite;
        _pendingGames = null;
        _pendingSite = null;
        Apply(s => s with { GamesToAnalyze = games ?? s.GamesToAnalyze, HistorySite = site ?? s.HistorySite });
    }

    private void Apply(Func<AppSettings, AppSettings> change)
    {
        if (!_ready)
        {
            return;
        }

        _settings.Apply(change(_settings.Current));
        OnPropertyChanged(nameof(ShowHotkeyText));
        OnPropertyChanged(nameof(DetailsKeyText));
        OnPropertyChanged(nameof(StratzWarningVisible));
    }

    private string FeedText(FeedStatus status) => _l.Get(status switch
    {
        FeedStatus.Installed => StringKeys.OptionsFeedInstalled,
        FeedStatus.NotInstalled => StringKeys.OptionsFeedNotInstalled,
        _ => StringKeys.OptionsFeedDotaNotFound,
    });
}
