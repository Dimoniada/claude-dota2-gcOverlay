using System.Windows;
using GcOverlay.Presentation;
using Microsoft.Extensions.DependencyInjection;

namespace GcOverlay.App;

/// <summary>
/// Entry point. One copy runs per Windows session (the installer checks the same mutex); a second start asks the
/// running copy to open Options and exits. <c>--remove-feed</c> runs without the mutex and without any window.
/// </summary>
public partial class App : Application
{
    private const string MutexName = "GcOverlay.SingleInstance";
    private const string ShowOptionsEventName = "GcOverlay.ShowOptions";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private EventWaitHandle? _showOptions;
    private RegisteredWaitHandle? _showOptionsWait;
    private ServiceProvider? _services;
    private AppRuntime? _runtime;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var command = AppCommandLine.Parse(e.Args);
        if (command.RemoveFeed)
        {
            Shutdown(FeedRemoval.Run());
            return;
        }

        _mutex = new Mutex(initiallyOwned: true, MutexName, out _ownsMutex);
        _showOptions = new EventWaitHandle(false, EventResetMode.AutoReset, ShowOptionsEventName);
        if (!_ownsMutex)
        {
            _showOptions.Set();
            Shutdown();
            return;
        }

        _services = Composition.Build();
        _runtime = _services.GetRequiredService<AppRuntime>();
        _showOptionsWait = ThreadPool.RegisterWaitForSingleObject(
            _showOptions, (_, _) => Dispatcher.BeginInvoke(() => _runtime.ShowOptions()), null, Timeout.Infinite, executeOnlyOnce: false);
        _runtime.Start(showOptions: !command.Autostart);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showOptionsWait?.Unregister(null);
        _runtime?.Dispose();
        _services?.Dispose();
        _showOptions?.Dispose();
        if (_ownsMutex)
        {
            _mutex?.ReleaseMutex();
        }

        _mutex?.Dispose();
        base.OnExit(e);
    }
}
