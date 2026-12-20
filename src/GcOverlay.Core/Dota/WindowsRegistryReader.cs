using Microsoft.Win32;

namespace GcOverlay.Core.Dota;

public sealed class WindowsRegistryReader : IRegistryReader
{
    public string? ReadSteamPath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        return key?.GetValue("SteamPath") as string;
    }

    public uint? ReadActiveUserAccountId()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess");
        return key?.GetValue("ActiveUser") is int value && value != 0 ? unchecked((uint)value) : null;
    }
}
