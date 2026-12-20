namespace GcOverlay.Core.Steam;

/// <summary>The parts of IDOTA2MatchStats_570/GetRealtimeStats the app uses.</summary>
/// <param name="Players">Empty while Valve hides the players (hero selection).</param>
public sealed record RealtimeMatch(ulong MatchId, int GameState, IReadOnlyList<RealtimePlayer> Players);

/// <summary>One player in a live match. <paramref name="TeamNumber"/> is 2 for Radiant, 3 for Dire; <paramref name="HeroId"/> 0 means not known yet.</summary>
public sealed record RealtimePlayer(uint AccountId, string Name, int TeamNumber, int TeamSlot, int HeroId);
