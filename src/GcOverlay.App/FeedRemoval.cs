using System.IO;
using GcOverlay.Core.Dota;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Settings;
using Microsoft.Extensions.Logging.Abstractions;

namespace GcOverlay.App;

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
            if (dota is null)
            {
                var chosen = File.Exists(AppPaths.SettingsFile)
                    ? new SettingsStore(AppPaths.SettingsFile, new DpapiSecretProtector(), NullLogger<SettingsStore>.Instance).Load().DotaFolder
                    : null;
                dota = new DotaInstallLocator(new WindowsRegistryReader()).Resolve(chosen);
            }

            if (dota is not null)
            {
                GsiConfigWriter.Remove(dota);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        return 0;
    }
}
