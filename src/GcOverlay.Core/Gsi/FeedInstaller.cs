using GcOverlay.Core.Dota;
using GcOverlay.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace GcOverlay.Core.Gsi;

public enum FeedStatus
{
    Installed,
    NotInstalled,
    DotaNotFound,
}

public interface IFeedInstaller
{
    FeedStatus Status();

    FeedStatus Reinstall();

    FeedStatus InstallTo(string dotaFolder);

    bool? CondebugActive();
}

public sealed class FeedInstaller(
    GsiConfig config,
    ISettingsService settings,
    DotaInstallLocator locator,
    Func<string?> steamFolder,
    Func<uint?> ownAccountId,
    ILogger<FeedInstaller>? logger = null) : IFeedInstaller
{
    private readonly ILogger _logger = logger ?? NullLogger<FeedInstaller>.Instance;

    public string? DotaFolder() => locator.Resolve(settings.Current.DotaFolder);

    public FeedStatus Status() => DotaFolder() is { } folder
        ? GsiConfigWriter.TryReadToken(folder) == config.Token ? FeedStatus.Installed : FeedStatus.NotInstalled
        : FeedStatus.DotaNotFound;

    public FeedStatus Reinstall() => DotaFolder() is { } folder ? Write(folder) : FeedStatus.DotaNotFound;

    public FeedStatus InstallTo(string dotaFolder)
    {
        if (!DotaInstallLocator.LooksLikeDota(dotaFolder))
        {
            return FeedStatus.DotaNotFound;
        }

        var status = Write(dotaFolder);
        if (status == FeedStatus.Installed)
        {
            settings.Apply(settings.Current with { DotaFolder = dotaFolder });
            settings.Save();
        }

        return status;
    }

    public bool? CondebugActive() =>
        steamFolder() is { } steam && ownAccountId() is { } account ? LaunchOptions.HasCondebug(steam, account) : null;

    private FeedStatus Write(string folder)
    {
        if (FeedFile.TryInstall(folder, config, out _, out var error))
        {
            return FeedStatus.Installed;
        }

        _logger.LogWarning("{Error}", error);
        return FeedStatus.NotInstalled;
    }
}
