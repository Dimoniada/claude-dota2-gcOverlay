using GcOverlay.Core.Settings;
using GcOverlay.Core.Updates;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace GcOverlay.Presentation;

public sealed class AutoUpdater : IDisposable
{
    public static readonly TimeSpan CheckEvery = TimeSpan.FromHours(6);
    public static readonly TimeSpan SafeMomentEvery = TimeSpan.FromMinutes(1);

    private readonly IUpdateService _updates;
    private readonly IUpdateDownloader _downloader;
    private readonly ISettingsService _settings;
    private readonly TimeProvider _time;
    private readonly Func<bool> _isSafeToInstall;
    private readonly Action<Action> _dispatch;
    private readonly ILogger _logger;
    private ITimer? _checkTimer;
    private ITimer? _safeTimer;
    private (string Path, AppVersion Version)? _ready;
    private AppVersion? _announced;
    private bool _checking;
    private bool _done;

    public AutoUpdater(IUpdateService updates, IUpdateDownloader downloader, ISettingsService settings, TimeProvider time,
        Func<bool> isSafeToInstall, Action<Action>? dispatch = null, ILogger? logger = null)
    {
        _updates = updates;
        _downloader = downloader;
        _settings = settings;
        _time = time;
        _isSafeToInstall = isSafeToInstall;
        _dispatch = dispatch ?? (action => action());
        _logger = logger ?? NullLogger<AutoUpdater>.Instance;
    }

    public event Action<string, AppVersion>? InstallReady;

    public event Action<AppVersion>? UpdateNotInstallable;

    public void Start() =>
        _checkTimer = _time.CreateTimer(_ => _dispatch(() => _ = CheckAsync()), null, TimeSpan.Zero, CheckEvery);

    public void Dispose()
    {
        _checkTimer?.Dispose();
        _safeTimer?.Dispose();
    }

    private async Task CheckAsync()
    {
        if (_done || _checking || _ready is not null || !_settings.Current.Autoupdate)
        {
            return;
        }

        _checking = true;
        try
        {
            var check = await _updates.CheckAsync(CancellationToken.None).ConfigureAwait(true);
            if (check is not { Status: UpdateStatus.Available, Latest: { } latest })
            {
                return;
            }

            if (check.Installer is null || !check.Immutable)
            {
                if (_announced != latest)
                {
                    _announced = latest;
                    UpdateNotInstallable?.Invoke(latest);
                }

                return;
            }

            var path = await _downloader.DownloadAsync(check, null, CancellationToken.None).ConfigureAwait(true);
            _ready = (path, latest);
            InstallWhenSafe();
        }
        catch (UpdateException e)
        {
            _logger.LogWarning("Update not downloaded, trying again at the next check: {Reason}", e.Message);
        }
        finally
        {
            _checking = false;
        }
    }

    private void InstallWhenSafe()
    {
        if (_ready is not { } ready || _done)
        {
            return;
        }

        if (!_isSafeToInstall())
        {
            _safeTimer ??= _time.CreateTimer(_ => _dispatch(InstallWhenSafe), null, SafeMomentEvery, SafeMomentEvery);
            return;
        }

        _done = true;
        Dispose();
        InstallReady?.Invoke(ready.Path, ready.Version);
    }
}
