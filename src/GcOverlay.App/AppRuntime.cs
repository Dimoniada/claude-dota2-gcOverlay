using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using GcOverlay.App.FirstRun;
using GcOverlay.App.Options;
using GcOverlay.App.Overlay;
using GcOverlay.App.Win32;
using GcOverlay.Core.Dota;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Keys;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Match;
using GcOverlay.Core.Settings;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Stats.OpenDota;
using GcOverlay.Core.Steam;
using GcOverlay.Core.Support;
using GcOverlay.Core.Updates;
using GcOverlay.Presentation;
using GcOverlay.Presentation.FirstRun;
using GcOverlay.Presentation.Options;
using GcOverlay.Presentation.Overlay;
using Microsoft.Extensions.Logging;

namespace GcOverlay.App;

public sealed class AppRuntime(
    SettingsService settings,
    IStartupRegistration startup,
    ILocalizer l,
    IRegistryReader registry,
    FeedInstaller feed,
    GsiListener listener,
    MatchTracker tracker,
    MatchStatsLoader loader,
    IOpenDotaApi openDota,
    HeroCatalog heroes,
    IUpdateService updates,
    IUpdateDownloader downloader,
    IKeyChecker keyChecker,
    SupportLinksProvider supportProvider,
    OverlayViewModel overlay,
    SessionState session,
    TimeProvider time,
    ILogger<AppRuntime> logger) : IDisposable
{
    private readonly Dispatcher _ui = Application.Current.Dispatcher;
    private readonly CancellationTokenSource _stopping = new();
    private DispatcherTimer? _timer;
    private TrayIcon? _tray;
    private OverlayWindow? _overlayWindow;
    private OptionsWindow? _optionsWindow;
    private OptionsViewModel? _optionsVm;
    private FirstRunWindow? _firstRunWindow;
    private CancellationTokenSource? _loadCts;
    private MatchRoster? _loadedRoster;
    private ServerIdWatcher? _watcher;
    private (uint Account, string Steam)? _watcherKey;
    private SupportLinks _support = supportProvider.LoadBundled();
    private bool _ticking;
    private int? _feedPortTaken;
    private LanguageSync? _languageSync;
    private AutoUpdater? _updater;
    private string? _displayCheckedFor;
    private readonly ExclusiveFullscreenNotice _exclusiveNotice = new();

    public void Start(bool showOptions, bool updated = false)
    {
        if (settings.IsFirstRun)
        {
            var installerChoice = Path.Combine(AppContext.BaseDirectory, UiLanguage.InstallerChoiceFile);
            settings.Apply(settings.Current with { Language = UiLanguage.PickAtFirstStart(installerChoice, CultureInfo.CurrentUICulture, l.Languages) });
        }

        if (DebugSwitches.Language is { } debugLanguage)
        {
            settings.Apply(settings.Current with { Language = debugLanguage });
        }

        _languageSync = new LanguageSync(settings, l);
        _tray = new TrayIcon(l, ShowOptions, overlay.OnShowHotkey, ShowUpdates, Quit);
        if (updated)
        {
            _tray.ShowBalloon(l.Get(StringKeys.TrayUpdated, AppVersion.Current.ToString()));
        }

        downloader.DeleteDownloads();
        _updater = new AutoUpdater(updates, downloader, settings, time, IsSafeToInstall, action => _ui.BeginInvoke(action), logger);
        _updater.InstallReady += StartInstaller;
        _updater.UpdateNotInstallable += version => _tray?.ShowBalloon(l.Get(StringKeys.TrayUpdateAvailable, version.ToString()));
        _updater.Start();
        _overlayWindow = new OverlayWindow(overlay, settings, l);
        _overlayWindow.OpenUrl += Browser.Open;

        tracker.RosterChanged += OnRoster;
        tracker.PhaseChanged += overlay.OnPhase;
        tracker.StatusChanged += overlay.OnTrackerStatus;
        tracker.MatchEnded += OnMatchEnded;
        settings.Changed += OnSettingsChanged;
        listener.PayloadReceived += payload =>
        {
            if (GsiParser.TryParse(payload, out var snapshot))
            {
                _ui.BeginInvoke(() => OnGsi(snapshot));
            }
        };

        try
        {
            listener.Start();
        }
        catch (GsiListenerException e)
        {
            logger.LogError("Game data feed can't start: {Message}", e.Message);
            if (DebugSwitches.DataFolder is null)
            {
                _feedPortTaken = settings.Current.GsiPort;
                overlay.OnFeedPortTaken(settings.Current.GsiPort);
            }
        }

        _timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, async (_, _) => await TickAsync(), _ui);
        _timer.Start();
        _ = RefreshAtStartAsync();

        if (settings.IsFirstRun)
        {
            ShowFirstRun();
        }
        else if (showOptions)
        {
            ShowOptions();
        }

        logger.LogInformation("Dota2 gcOverlay {Version} started", AppVersion.Current);
    }

    private void ShowUpdates()
    {
        ShowOptions(OptionsSection.Update);
        _ = _optionsVm?.ShowUpdateAndCheckAsync();
    }

    public void ShowOptions() => ShowOptions(null);

    private void ShowOptions(OptionsSection? startAt)
    {
        if (_optionsWindow is not null)
        {
            _optionsWindow.Activate();
            return;
        }

        var vm = new OptionsViewModel(settings, startup, updates, feed, keyChecker, downloader, _support, l, time, action => _ui.Invoke(action));
        vm.OpenUrl += Browser.Open;
        vm.InstallRequested += StartInstaller;
        vm.FeedPortTaken = _feedPortTaken;
        if (DebugSwitches.SampleChecks)
        {
            vm.SteamCheck.Show(KeyCheckResult.Works);
            vm.StratzCheck.Show(KeyCheckResult.Rejected);
            vm.OpenDotaCheck.Show(KeyCheckResult.Unreachable);
        }

        if (startAt is { } start)
        {
            vm.Section = start;
        }

        if (DebugSwitches.OptionsSection is { } section)
        {
            vm.Section = (OptionsSection)section;
        }
        _optionsVm = vm;
        _optionsWindow = new OptionsWindow(vm, l);
        _optionsWindow.Closed += (_, _) =>
        {
            overlay.EndOptionsPreview();
            if (_overlayWindow is { } overlayWindow)
            {
                overlayWindow.RecordingKey = () => false;
            }

            vm.Dispose();
            _optionsWindow = null;
            _optionsVm = null;
        };
        if (DebugSwitches.RenderOptionsTo is { } renderPath)
        {
            var window = _optionsWindow;
            window.ContentRendered += (_, _) => _ui.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                DebugSwitches.SaveRendering(window, renderPath);
                if (DebugSwitches.RenderOverlayTo is { } overlayPath && _overlayWindow is { } shown)
                {
                    DebugSwitches.SaveRendering(shown, overlayPath);
                    if (shown.OpenDetails is { } details)
                    {
                        DebugSwitches.SaveRendering(details, overlayPath.Replace(".png", "-details.png", StringComparison.Ordinal));
                    }
                }

                if (DebugSwitches.RenderLanguageListTo is { } listPath && window.OpenLanguageListForRendering() is { } list)
                {
                    _ui.BeginInvoke(DispatcherPriority.ApplicationIdle, () => DebugSwitches.SaveRendering(list, listPath));
                }
            });
        }

        if (_overlayWindow is { } overlayWindow)
        {
            overlayWindow.RecordingKey = () => vm.CapturingShowHotkey || vm.CapturingDetailsKey;
        }

        overlay.BeginOptionsPreview();
        if (DebugSwitches.RenderOverlayTo is not null)
        {
            overlay.OnShowHotkey();
        }

        var optionsWindow = _optionsWindow;
        optionsWindow.Show();
        ArrangeWithOptions(optionsWindow);
        var placedAt = SpotOf(optionsWindow);
        var arranged = overlay.Visible;
        void OnOverlayChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (arranged || e.PropertyName != nameof(OverlayViewModel.Visible) || !overlay.Visible)
            {
                return;
            }

            arranged = true;
            if (SpotOf(optionsWindow) == placedAt)
            {
                _ui.BeginInvoke(DispatcherPriority.ApplicationIdle, () => ArrangeWithOptions(optionsWindow));
            }
        }

        overlay.PropertyChanged += OnOverlayChanged;
        optionsWindow.Closed += (_, _) => overlay.PropertyChanged -= OnOverlayChanged;
        optionsWindow.Activate();
    }

    private void ArrangeWithOptions(Window optionsWindow)
    {
        if (settings.Current is { OptionsX: { } x, OptionsY: { } y })
        {
            MoveToSavedSpot(optionsWindow, x, y);
        }
        else if (settings.Current.OverlayLeft is not null || _overlayWindow?.PlaceAsGroupWith(optionsWindow) != true)
        {
            _overlayWindow?.PlaceBeside(optionsWindow);
        }
    }

    private static (int Left, int Top) SpotOf(Window window)
    {
        NativeMethods.GetWindowRect(new WindowInteropHelper(window).Handle, out var rect);
        return (rect.Left, rect.Top);
    }

    private static void MoveToSavedSpot(Window window, int x, int y)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        NativeMethods.GetWindowRect(hwnd, out var rect);
        var spot = OverlayPlacement.KeepOnScreen(
            DotaWindow.WorkAreaNear(x, y), new ScreenPoint(x, y), new ScreenSize(rect.Right - rect.Left, rect.Bottom - rect.Top));
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, (int)spot.X, (int)spot.Y, 0, 0, NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder);
    }

    public void Dispose()
    {
        _stopping.Cancel();
        _timer?.Stop();
        _loadCts?.Cancel();
        listener.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(2));
        _updater?.Dispose();
        _tray?.Dispose();
        _languageSync?.Dispose();
        _overlayWindow?.Close();
    }

    private void ShowFirstRun()
    {
        var vm = new FirstRunViewModel(feed, l, ReadDisplayMode);
        vm.OpenUrl += Browser.Open;
        var window = new FirstRunWindow(vm, l);
        if (DebugSwitches.RenderFirstRunTo is { } renderPath)
        {
            window.ContentRendered += (_, _) => _ui.BeginInvoke(DispatcherPriority.ApplicationIdle, () => DebugSwitches.SaveRendering(window, renderPath));
        }

        window.Closed += (_, _) =>
        {
            _firstRunWindow = null;
            vm.Dispose();
            ShowOptions();
        };
        _firstRunWindow = window;
        window.Show();
        window.Activate();
    }

    private void Quit() => Application.Current.Shutdown();

    private void OnGsi(GsiSnapshot snapshot)
    {
        if (snapshot.OwnSteamId64 is { } own)
        {
            session.OwnAccountId = SteamIds.ToAccountId(own);
        }

        if (snapshot.MatchId is { } matchId && matchId != _displayCheckedFor)
        {
            _displayCheckedFor = matchId;
            WarnIfExclusiveFullscreen();
        }

        tracker.OnGsi(snapshot);
    }

    private async Task TickAsync()
    {
        overlay.Tick();
        if (_ticking)
        {
            return;
        }

        _ticking = true;
        try
        {
            tracker.OnServerId(Watcher()?.Poll());
            await tracker.TickAsync(_stopping.Token);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            logger.LogError(e, "Tick failed");
        }
        finally
        {
            _ticking = false;
        }
    }

    private DisplayMode ReadDisplayMode() =>
        (session.OwnAccountId ?? registry.ReadActiveUserAccountId()) is { } account && registry.ReadSteamPath() is { } steam
            ? DotaDisplayMode.Read(Path.GetFullPath(steam), account)
            : DisplayMode.Unknown;

    private void WarnIfExclusiveFullscreen()
    {
        using var dota = Process.GetProcessesByName("dota2").FirstOrDefault();
        DateTime started;
        try
        {
            started = dota?.StartTime ?? DateTime.MinValue;
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            started = DateTime.MinValue;
        }

        if (_exclusiveNotice.ShouldShow(ReadDisplayMode(), started))
        {
            _tray?.ShowBalloon(l.Get(StringKeys.TrayExclusiveFullscreen));
        }
    }

    private ServerIdWatcher? Watcher()
    {
        var account = session.OwnAccountId ?? registry.ReadActiveUserAccountId();
        var steam = registry.ReadSteamPath();
        if (account is not { } acc || steam is null)
        {
            return null;
        }

        steam = Path.GetFullPath(steam);
        if (_watcherKey != (acc, steam))
        {
            var dota = feed.DotaFolder();
            var console = dota is null ? null : new ConsoleLogTailer(ConsoleLogTailer.DefaultPath(dota));
            _watcher = new ServerIdWatcher(ReconnectFile.PathFor(steam, acc), console, time);
            _watcherKey = (acc, steam);
        }

        return _watcher;
    }

    private void OnRoster(MatchRoster roster)
    {
        overlay.OnRoster(roster);
        var sameLoad = _loadedRoster is not null
            && _loadedRoster.MatchId == roster.MatchId
            && _loadedRoster.Players.Select(p => p.AccountId).Order().SequenceEqual(roster.Players.Select(p => p.AccountId).Order());
        if (!sameLoad)
        {
            StartLoad(roster);
        }
    }

    private void OnMatchEnded()
    {
        _loadCts?.Cancel();
        _loadedRoster = null;
        overlay.OnMatchEnded();
    }

    private void StartLoad(MatchRoster roster)
    {
        _loadCts?.Cancel();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
        _loadCts = cts;
        _loadedRoster = roster;
        var current = settings.Current;
        var request = new LoadRequest(roster, current.GamesToAnalyze, current.HistorySite, current.StratzToken.Length > 0);
        var progress = new Progress<PlayerStats>(overlay.OnStats);
        _ = Task.Run(async () =>
        {
            try
            {
                await loader.LoadAsync(request, progress, cts.Token);
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
            }
            catch (Exception e)
            {
                logger.LogError(e, "Loading player stats failed");
            }
        });
    }

    private void OnSettingsChanged(AppSettings old, AppSettings next)
    {
        var reload = old.GamesToAnalyze != next.GamesToAnalyze
            || old.HistorySite != next.HistorySite
            || old.SteamApiKey != next.SteamApiKey
            || old.StratzToken != next.StratzToken
            || old.OpenDotaKey != next.OpenDotaKey;
        if (reload && _loadedRoster is { } roster)
        {
            StartLoad(roster);
        }
    }

    private async Task RefreshAtStartAsync()
    {
        try
        {
            heroes.Replace(await openDota.GetHeroNamesAsync(_stopping.Token));
        }
        catch (StatsApiException e)
        {
            logger.LogInformation("Hero names not refreshed: {Message}", e.Message);
        }

        _support = await supportProvider.RefreshAsync(_support, _stopping.Token);
    }

    private bool IsSafeToInstall() => _optionsWindow is null && _firstRunWindow is null && tracker.Status == TrackerStatus.Idle;

    private async void StartInstaller(string path, AppVersion version)
    {
        _tray?.ShowBalloon(l.Get(StringKeys.TrayUpdating, version.ToString()));
        try
        {
            Process.Start(new ProcessStartInfo(path, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /UPDATE=1") { UseShellExecute = false });
        }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException)
        {
            logger.LogError(e, "Couldn't start the update installer {Path}", path);
            return;
        }

        logger.LogInformation("Installing version {Version}; closing so the installer can replace the files", version);
        await Task.Delay(TimeSpan.FromSeconds(2));
        Quit();
    }
}
