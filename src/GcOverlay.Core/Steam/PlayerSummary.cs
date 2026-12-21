namespace GcOverlay.Core.Steam;

public sealed record PlayerSummary(ulong SteamId64, int CommunityVisibilityState, long? TimeCreated, string? PersonaName = null);
