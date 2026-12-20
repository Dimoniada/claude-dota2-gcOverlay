namespace GcOverlay.Core.Gsi;

public sealed record GsiPlayer(int Slot, int Team, ulong SteamId64, string Name, int? HeroId, string? HeroName);
