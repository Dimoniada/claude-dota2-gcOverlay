namespace GcOverlay.Core.Gsi;

public sealed record GsiSnapshot(
    string? MatchId,
    string? GameState,
    int? ClockTime,
    ulong? OwnSteamId64,
    int? OwnHeroId,
    bool IsSpectating,
    IReadOnlyList<GsiPlayer> Players,
    string? CustomGame = null)
{
    public static readonly GsiSnapshot Empty = new(null, null, null, null, null, false, []);
}
