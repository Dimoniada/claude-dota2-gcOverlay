namespace GcOverlay.Core.Stats.OpenDota;

public static class NormalMatchFilter
{
    private static readonly HashSet<int> NormalLobbies = [0, 7];
    private static readonly HashSet<int> NormalModes = [1, 2, 3, 4, 5, 16, 22];

    public static bool IsNormal(int lobbyType, int gameMode) =>
        NormalLobbies.Contains(lobbyType) && NormalModes.Contains(gameMode);
}
