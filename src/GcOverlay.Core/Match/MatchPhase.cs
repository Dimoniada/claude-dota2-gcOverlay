namespace GcOverlay.Core.Match;

/// <summary>The stages of a match that drive the overlay's automatic show and hide.</summary>
public enum MatchPhase
{
    None,
    HeroSelection,
    StrategyTime,
    PreGame,
    InProgress,
    PostGame,
}

public static class MatchPhases
{
    /// <summary>Maps GSI's <c>map.game_state</c>; unknown and loading states give <see cref="MatchPhase.None"/>.</summary>
    public static MatchPhase FromGsi(string? gameState) => gameState switch
    {
        "DOTA_GAMERULES_STATE_HERO_SELECTION" => MatchPhase.HeroSelection,
        "DOTA_GAMERULES_STATE_STRATEGY_TIME" or "DOTA_GAMERULES_STATE_TEAM_SHOWCASE" => MatchPhase.StrategyTime,
        "DOTA_GAMERULES_STATE_PRE_GAME" => MatchPhase.PreGame,
        "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS" => MatchPhase.InProgress,
        "DOTA_GAMERULES_STATE_POST_GAME" => MatchPhase.PostGame,
        _ => MatchPhase.None,
    };
}
