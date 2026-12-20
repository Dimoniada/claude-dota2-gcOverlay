namespace GcOverlay.Core.Stats.OpenDota;

/// <summary>
/// Which games count (design goal 2): normal ranked and unranked matches. Turbo, custom/arcade, Ability Draft
/// and practice or league lobbies don't show skill the same way.
/// </summary>
public static class NormalMatchFilter
{
    private static readonly HashSet<int> NormalLobbies = [0, 7];
    private static readonly HashSet<int> NormalModes = [1, 2, 3, 4, 5, 16, 22];

    public static bool IsNormal(int lobbyType, int gameMode) =>
        NormalLobbies.Contains(lobbyType) && NormalModes.Contains(gameMode);
}
