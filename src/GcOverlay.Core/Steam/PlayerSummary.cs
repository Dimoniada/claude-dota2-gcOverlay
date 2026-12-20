namespace GcOverlay.Core.Steam;

/// <summary>The fields of ISteamUser/GetPlayerSummaries the app uses. Missing fields are null.</summary>
/// <param name="CommunityVisibilityState">3 means the Steam profile is public.</param>
/// <param name="GameServerSteamId">The game server's ID while the player is in a match.</param>
/// <param name="RawJson">The whole response, for diagnostics.</param>
public sealed record PlayerSummary(
    ulong SteamId64,
    string PersonaName,
    int CommunityVisibilityState,
    long? TimeCreated,
    string? GameId,
    ulong? GameServerSteamId,
    string? LobbySteamId,
    string RawJson);
