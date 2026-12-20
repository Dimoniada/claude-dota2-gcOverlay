namespace GcOverlay.Core.Gsi;

/// <summary>One player as GSI reports it to a spectator. <paramref name="Team"/> is 2 for Radiant, 3 for Dire.</summary>
public sealed record GsiPlayer(int Slot, int Team, ulong SteamId64, string Name, int? HeroId, string? HeroName);
