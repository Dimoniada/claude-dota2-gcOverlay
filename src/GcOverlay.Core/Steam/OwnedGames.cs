namespace GcOverlay.Core.Steam;

/// <summary>What IPlayerService/GetOwnedGames tells about a public game list.</summary>
/// <param name="DotaMinutes">Dota 2 (app 570) play time in minutes; null when Dota isn't listed.</param>
public sealed record OwnedGames(int GameCount, int? DotaMinutes);
