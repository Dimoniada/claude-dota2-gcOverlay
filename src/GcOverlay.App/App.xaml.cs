using System.Windows;
using GcOverlay.Core.Ranks;
using GcOverlay.App.Overlay;
using GcOverlay.Presentation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GcOverlay.App;

public partial class App : Application
{
    private const string MutexName = "gcOverlay.SingleInstance";
    private const string ShowOptionsEventName = "gcOverlay.ShowOptions";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private EventWaitHandle? _showOptions;
    private RegisteredWaitHandle? _showOptionsWait;
    private ServiceProvider? _services;
    private AppRuntime? _runtime;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CutTextHints.Register();
        var command = AppCommandLine.Parse(e.Args);
        if (command.RemoveFeed)
        {
            Shutdown(FeedRemoval.Run());
            return;
        }

        var instance = DebugSwitches.DataFolder is null ? string.Empty : ".Test";
        _mutex = new Mutex(initiallyOwned: true, MutexName + instance, out _ownsMutex);
        _showOptions = new EventWaitHandle(false, EventResetMode.AutoReset, ShowOptionsEventName + instance);
        if (!_ownsMutex)
        {
            _showOptions.Set();
            Shutdown();
            return;
        }

        _services = Composition.Build();
        RankMedal.Icons = _services.GetRequiredService<IRankIcons>();
        var crashLog = _services.GetRequiredService<ILogger<App>>();
        DispatcherUnhandledException += (_, args) =>
        {
            crashLog.LogError(args.Exception, "Unexpected UI error");
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => crashLog.LogCritical(args.ExceptionObject as Exception, "Unhandled error");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            crashLog.LogError(args.Exception, "Unobserved task error");
            args.SetObserved();
        };
        _runtime = _services.GetRequiredService<AppRuntime>();
        _showOptionsWait = ThreadPool.RegisterWaitForSingleObject(
            _showOptions, (_, _) => Dispatcher.BeginInvoke(() => _runtime.ShowOptions()), null, Timeout.Infinite, executeOnlyOnce: false);
        _runtime.Start(command.ShowOptions, command.Updated);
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
