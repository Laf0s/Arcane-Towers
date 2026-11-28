namespace ArcaneTowers
{
    // Базовий інтерфейс приналежності об'єкта до команди (ISP / LSP)
    public interface ITeamEntity
    {
        Team Team { get; }
    }

    // Інтерфейс об'єктів, які можуть отримувати пошкодження (юніти, башти, захисні споруди)
    public interface IDamageable : ITeamEntity
    {
        float CurrentHealth { get; }
        float MaxHealth { get; }
        bool IsDead { get; }
        bool IsBuilding { get; }
        bool IsTower { get; }
        bool IsFlying { get; }
        void TakeDamage(float amount, Team sourceTeam);
    }

    // Окремий інтерфейс для об'єктів, які можна лікувати (відповідно до ISP споруди не лікуються)
    public interface IHealable : ITeamEntity
    {
        bool IsDead { get; }
        bool IsBuilding { get; }
        void Heal(float amount);
    }

    // Абстракція системи енергії / еліксиру (DIP)
    public interface IManaProvider
    {
        float CurrentMana { get; }
        float MaxMana { get; }
        bool IsDoubleMana { get; }
        bool HasMana(int cost);
        bool TrySpendMana(int cost);
        void AddMana(float amount);
    }

    // Абстракція стану матчу та середовища виконання (DIP)
    public interface IBattleStateProvider
    {
        AppEnvironmentMode EnvironmentMode { get; }
        GameState CurrentState { get; }
        bool IsBattleActive { get; }
        bool IsDoubleEnergy { get; }
        bool IsGameOver { get; }
        bool IsTestModeEnabled { get; }
        bool IsEnemyLeftTowerDestroyed { get; }
        bool IsEnemyRightTowerDestroyed { get; }
    }
}
