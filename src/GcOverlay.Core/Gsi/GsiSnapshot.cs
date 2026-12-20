namespace GcOverlay.Core.Gsi;

/// <summary>The parts of one GSI payload the app cares about.</summary>
/// <param name="OwnSteamId64">The local player's ID in an own match; null when spectating.</param>
/// <param name="OwnHeroId">The local player's hero in an own match; null when spectating or not picked yet.</param>
/// <param name="Players">All players, sorted by slot; filled only when spectating.</param>
public sealed record GsiSnapshot(
    string? MatchId,
    string? GameState,
    int? ClockTime,
    ulong? OwnSteamId64,
    int? OwnHeroId,
    bool IsSpectating,
    IReadOnlyList<GsiPlayer> Players)
{
    public static readonly GsiSnapshot Empty = new(null, null, null, null, null, false, []);
}
