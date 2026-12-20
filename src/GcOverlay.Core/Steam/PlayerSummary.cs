namespace GcOverlay.Core.Steam;

/// <summary>The fields of ISteamUser/GetPlayerSummaries the app uses. Missing fields are null.</summary>
/// <param name="CommunityVisibilityState">3 means the Steam profile is public.</param>
/// <param name="TimeCreated">When the Steam account was created (Unix seconds); only for public profiles.</param>
public sealed record PlayerSummary(ulong SteamId64, int CommunityVisibilityState, long? TimeCreated);
