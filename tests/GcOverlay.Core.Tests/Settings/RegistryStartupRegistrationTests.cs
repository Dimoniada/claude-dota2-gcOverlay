using GcOverlay.Core.Settings;
using Microsoft.Win32;

namespace GcOverlay.Core.Tests.Settings;

public class RegistryStartupRegistrationTests
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    [Fact]
    public void Startup_round_trip()
    {
        var name = "GcOverlay.Test." + Guid.NewGuid().ToString("N");
        var startup = new RegistryStartupRegistration(name, @"C:\Apps\GcOverlay.exe");
        try
        {
            Assert.False(startup.IsEnabled());

            startup.SetEnabled(true);
            Assert.True(startup.IsEnabled());
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                Assert.Equal("\"C:\\Apps\\GcOverlay.exe\" --autostart", key!.GetValue(name));
            }

            startup.SetEnabled(false);
            Assert.False(startup.IsEnabled());
            startup.SetEnabled(false);
        }
        finally
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            key?.DeleteValue(name, throwOnMissingValue: false);
        }
    }
}
