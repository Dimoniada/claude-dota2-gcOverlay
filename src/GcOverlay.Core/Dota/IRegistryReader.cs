namespace GcOverlay.Core.Dota;

public interface IRegistryReader
{
    string? ReadSteamPath();

    uint? ReadActiveUserAccountId();
}
