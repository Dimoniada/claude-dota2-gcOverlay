using System.IO;
using GcOverlay.Core.Dota;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Settings;
using Microsoft.Extensions.Logging.Abstractions;

namespace GcOverlay.App;

/// <summary>
/// <c>--remove-feed</c>: removes the GSI config from Dota's folder, for the uninstaller. It never fails the uninstall,
/// and it doesn't create a settings file when there is none.
/// </summary>
public static class FeedRemoval
{
    public static int Run()
    {
        try
        {
            string? dota = null;
#if DEBUG
            dota = Environment.GetEnvironmentVariable("GCO_DOTA_FOLDER");
#endif
            if (dota is null && File.Exists(AppPaths.SettingsFile))
            {
                dota = new SettingsStore(AppPaths.SettingsFile, new DpapiSecretProtector(), NullLogger<SettingsStore>.Instance).Load().DotaFolder;
            }

            dota ??= new DotaInstallLocator(new WindowsRegistryReader()).FindDotaFolder();
            if (dota is not null)
            {
                GsiConfigWriter.Remove(dota);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The uninstaller goes on either way.
        }

        return 0;
    }
}
