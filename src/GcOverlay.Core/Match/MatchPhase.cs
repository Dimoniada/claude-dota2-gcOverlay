namespace GcOverlay.Core.Match;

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
