using System.Collections.Generic;

namespace ArcaneTowers
{
    // Реєстр активних башт і юнітів на сцені (замінює важкі виклики FindObjectsByType у кожному кадрі)
    public static class BattleRegistry
    {
        private static readonly List<Tower> activeTowers = new List<Tower>(8);
        private static readonly List<Unit> activeUnits = new List<Unit>(64);

        public static IReadOnlyList<Tower> Towers => activeTowers;
        public static IReadOnlyList<Unit> Units => activeUnits;

        public static void RegisterTower(Tower tower)
        {
            if (tower != null && !activeTowers.Contains(tower))
            {
                activeTowers.Add(tower);
            }
        }

        public static void UnregisterTower(Tower tower)
        {
            activeTowers.Remove(tower);
        }

        public static void RegisterUnit(Unit unit)
        {
            if (unit != null && !activeUnits.Contains(unit))
            {
                activeUnits.Add(unit);
            }
        }

        public static void UnregisterUnit(Unit unit)
        {
            activeUnits.Remove(unit);
        }
    }
}
