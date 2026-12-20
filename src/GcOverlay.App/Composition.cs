using GcOverlay.App.Overlay;
using System.IO;
using System.Net.Http;
using GcOverlay.Core.Dota;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Keys;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Logging;
using GcOverlay.Core.Match;
using GcOverlay.Core.Scoring;
using GcOverlay.Core.Settings;
using GcOverlay.Core.Stats;
using GcOverlay.Core.Stats.OpenDota;
using GcOverlay.Core.Steam;
using GcOverlay.Core.Support;
using GcOverlay.Core;
using GcOverlay.Core.Updates;
using GcOverlay.Presentation.Overlay;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GcOverlay.App;

/// <summary>What the app learns while running that several services need: the user's own Steam account.</summary>
public sealed class SessionState
{
    public uint? OwnAccountId { get; set; }
}

/// <summary>The composition root: every service is created here, once.</summary>
public static class Composition
{
    private const long MaxLogBytes = 1_048_576;
    private const int MaxLogFiles = 3;

    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();
        SettingsService? settingsForSecrets = null;
        IEnumerable<string> Secrets() => settingsForSecrets?.Current is { } s ? [s.SteamApiKey, s.StratzToken, s.OpenDotaKey] : [];

        services.AddLogging(b => b
            .SetMinimumLevel(LogLevel.Information)
            .AddProvider(new FileLoggerProvider(DebugSwitches.DataFolder is { } testLogs ? Path.Combine(testLogs, "logs") : AppPaths.LogFolder, MaxLogBytes, MaxLogFiles, Secrets)));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<SessionState>();
        services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(15) });

        services.AddSingleton<ISecretProtector, DpapiSecretProtector>();
        services.AddSingleton(sp => new SettingsStore(DebugSwitches.DataFolder is { } testData ? Path.Combine(testData, "settings.json") : AppPaths.SettingsFile, sp.GetRequiredService<ISecretProtector>(), sp.GetRequiredService<ILogger<SettingsStore>>()));
        services.AddSingleton(sp => settingsForSecrets = new SettingsService(sp.GetRequiredService<SettingsStore>()));
        services.AddSingleton<ISettingsService>(sp => sp.GetRequiredService<SettingsService>());
        services.AddSingleton<IStartupRegistration>(_ => new RegistryStartupRegistration(AppPaths.AppFolderName, Environment.ProcessPath ?? Path.Combine(AppPaths.AppFolder, "gcOverlay.exe")));
        services.AddSingleton<ILocalizer>(sp => new JsonLocalizer(
            Path.Combine(AppPaths.AppFolder, "Strings"), sp.GetRequiredService<ISettingsService>().Current.Language, sp.GetRequiredService<ILogger<JsonLocalizer>>()));

        services.AddSingleton<IRegistryReader, WindowsRegistryReader>();
        services.AddSingleton<DotaInstallLocator>();
        services.AddSingleton(sp => CreateGsiConfig(sp.GetRequiredService<ISettingsService>(), sp.GetRequiredService<DotaInstallLocator>()));
        services.AddSingleton(sp =>
        {
            var registry = sp.GetRequiredService<IRegistryReader>();
            var session = sp.GetRequiredService<SessionState>();
            return new FeedInstaller(
                sp.GetRequiredService<GsiConfig>(),
                sp.GetRequiredService<ISettingsService>(),
                sp.GetRequiredService<DotaInstallLocator>(),
                registry.ReadSteamPath,
                () => session.OwnAccountId ?? registry.ReadActiveUserAccountId(),
                sp.GetRequiredService<ILogger<FeedInstaller>>());
        });
        services.AddSingleton<IFeedInstaller>(sp => sp.GetRequiredService<FeedInstaller>());
        services.AddSingleton(sp => new GsiListener(sp.GetRequiredService<GsiConfig>(), sp.GetRequiredService<ILogger<GsiListener>>()));

        services.AddSingleton<ISteamWebApi>(sp =>
        {
            var settings = sp.GetRequiredService<ISettingsService>();
            return new SteamWebApiClient(sp.GetRequiredService<HttpClient>(), () => settings.Current.SteamApiKey);
        });
        services.AddSingleton<IOpenDotaApi>(sp =>
        {
            var settings = sp.GetRequiredService<ISettingsService>();
            return new OpenDotaClient(sp.GetRequiredService<HttpClient>(), () => settings.Current.OpenDotaKey, sp.GetRequiredService<ILogger<OpenDotaClient>>());
        });
        services.AddSingleton(_ => ScoreWeights.Load(Path.Combine(AppPaths.AppFolder, ScoreWeights.FileName)));
        services.AddSingleton<IHistoryClientFactory>(sp =>
        {
            var settings = sp.GetRequiredService<ISettingsService>();
            return new HistoryClientFactory(
                sp.GetRequiredService<HttpClient>(),
                sp.GetRequiredService<IOpenDotaApi>(),
                () => settings.Current.StratzToken,
                sp.GetRequiredService<ScoreWeights>(),
                sp.GetRequiredService<ILogger<FallbackHistoryClient>>());
        });
        services.AddSingleton<BoosterScorer>();
        services.AddSingleton<CarriedScorer>();
        services.AddSingleton<PlayerDataCache>();
        services.AddSingleton<MatchStatsLoader>();
        services.AddSingleton<MatchTracker>();
        services.AddSingleton(_ => HeroCatalog.LoadBundled());

        // Debug end-to-end check only: a local fake release, and installers from that same local host.
        var updateUrl = DebugSwitches.UpdateUrl;
        services.AddSingleton<IUpdateService>(sp =>
            new GitHubUpdateService(sp.GetRequiredService<HttpClient>(), AppVersion.Current, updateUrl ?? GitHubUpdateService.DefaultLatestUrl));
        // The shared client: its 15 s timeout covers the reply's headers only; the downloader limits each read itself.
        services.AddSingleton<IUpdateDownloader>(sp => new UpdateDownloader(
            sp.GetRequiredService<HttpClient>(),
            DebugSwitches.DataFolder is { } testUpdates ? Path.Combine(testUpdates, "updates") : AppPaths.UpdatesFolder,
            updateUrl is null ? AppInfo.ProjectUrl + "/releases/download/" : new Uri(updateUrl).GetLeftPart(UriPartial.Authority) + "/"));
        services.AddSingleton<IKeyChecker>(sp => new KeyChecker(sp.GetRequiredService<HttpClient>()));
        services.AddSingleton(sp => new SupportLinksProvider(sp.GetRequiredService<HttpClient>(), Path.Combine(AppPaths.AppFolder, "support")));

        services.AddSingleton<OverlayViewModel>();
        services.AddSingleton<AppRuntime>();
        return services.BuildServiceProvider();
    }

    /// <summary>
    /// One GSI config for the whole app: the listener checks this token and the feed installer writes it. An already
    /// installed token is reused, so a Dota that is already running keeps being accepted.
    /// </summary>
    private static GsiConfig CreateGsiConfig(ISettingsService settings, DotaInstallLocator locator)
    {
        var port = settings.Current.GsiPort;
        var dota = settings.Current.DotaFolder ?? locator.FindDotaFolder();
        return dota is not null && GsiConfigWriter.TryReadToken(dota) is { } token
            ? new GsiConfig(port, token)
            : GsiConfig.CreateNew(port);
    }
}
