using Microsoft.Win32;

namespace GcOverlay.Core.Dota;

/// <summary>Reads HKCU\Software\Valve\Steam, value SteamPath.</summary>
public sealed class WindowsRegistryReader : IRegistryReader
{
    public string? ReadSteamPath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        return key?.GetValue("SteamPath") as string;
    }
}
