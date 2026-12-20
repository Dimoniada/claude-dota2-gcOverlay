namespace GcOverlay.Core.Dota;

/// <summary>Reads Steam's values from the Windows registry (abstracted for tests).</summary>
public interface IRegistryReader
{
    /// <summary>Steam's install folder, or null when Steam is not installed for this user.</summary>
    string? ReadSteamPath();

    /// <summary>The account ID of the user logged in to Steam right now, or null when nobody is.</summary>
    uint? ReadActiveUserAccountId();
}
