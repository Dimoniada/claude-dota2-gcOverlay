namespace GcOverlay.Core.Dota;

/// <summary>Reads the Steam install path from the Windows registry (abstracted for tests).</summary>
public interface IRegistryReader
{
    /// <summary>Steam's install folder, or null when Steam is not installed for this user.</summary>
    string? ReadSteamPath();
}
