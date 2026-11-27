namespace ArcaneTowers
{
    public enum AppEnvironmentMode
    {
        Production,
        Development,
        Testing
    }

    public enum Team
    {
        Player,
        Enemy
    }

    public enum LaneType
    {
        Left,
        Right
    }

    public enum TowerType
    {
        King,
        Princess
    }

    public enum UnitTargetType
    {
        All,
        GroundOnly,
        BuildingsOnly
    }

    public enum UnitMovementType
    {
        Ground,
        Flying
    }

    public enum CardType
    {
        Unit,
        Spell
    }

    public enum SpellType
    {
        Damage,
        Heal
    }

    public enum GameState
    {
        NotStarted,
        Playing,
        DoubleEnergy,
        GameOver
    }

    public enum GameResult
    {
        Victory,
        Defeat,
        Draw
    }
}
