namespace GcOverlay.Core.Steam;

public sealed record RealtimeMatch(ulong MatchId, int GameState, IReadOnlyList<RealtimePlayer> Players);

public sealed record RealtimePlayer(uint AccountId, string Name, int TeamNumber, int TeamSlot, int HeroId);
