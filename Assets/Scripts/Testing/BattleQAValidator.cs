using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Автоматизований QA-валідатор стану сцени, колоди, башт і шляхів (працює лише в Development / Testing)
    public static class BattleQAValidator
    {
        public static bool RunFullDiagnostics(bool logSuccessSummary = true)
        {
            int warnings = 0;

            if (GameManager.Instance == null)
            {
                Debug.LogWarning("[QA] GameManager.Instance відсутній на сцені.");
                warnings++;
            }
            else
            {
                warnings += ValidateTower(GameManager.Instance.playerKingTower, "Tower_King_Player", Team.Player, true);
                warnings += ValidateTower(GameManager.Instance.playerLeftTower, "Tower_Princess_Left_Player", Team.Player, false);
                warnings += ValidateTower(GameManager.Instance.playerRightTower, "Tower_Princess_Right_Player", Team.Player, false);
                warnings += ValidateTower(GameManager.Instance.enemyKingTower, "Tower_King_Enemy", Team.Enemy, true);
                warnings += ValidateTower(GameManager.Instance.enemyLeftTower, "Tower_Princess_Left_Enemy", Team.Enemy, false);
                warnings += ValidateTower(GameManager.Instance.enemyRightTower, "Tower_Princess_Right_Enemy", Team.Enemy, false);
            }

            if (ManaSystem.Instance == null)
            {
                Debug.LogWarning("[QA] ManaSystem.Instance відсутній на сцені.");
                warnings++;
            }

            if (DeckManager.Instance == null)
            {
                Debug.LogWarning("[QA] DeckManager.Instance відсутній на сцені.");
                warnings++;
            }
            else
            {
                warnings += ValidateDeckCards(DeckManager.Instance.AllCards, Team.Player, "DeckManager");
                warnings += ValidatePath(DeckManager.Instance.playerLeftPath, "Path_Player_Left");
                warnings += ValidatePath(DeckManager.Instance.playerRightPath, "Path_Player_Right");
            }

            AIController ai = Object.FindAnyObjectByType<AIController>();
            if (ai == null)
            {
                Debug.LogWarning("[QA] AIController відсутній на сцені.");
                warnings++;
            }
            else
            {
                warnings += ValidateDeckCards(ai.AIDeck, Team.Enemy, "AIController");
                warnings += ValidatePath(ai.enemyLeftPath, "Path_Enemy_Left");
                warnings += ValidatePath(ai.enemyRightPath, "Path_Enemy_Right");
            }

            if (logSuccessSummary)
            {
                string mode = (GameManager.Instance != null) ? GameManager.Instance.EnvironmentMode.ToString() : "Unknown";
                if (warnings == 0)
                {
                    Debug.Log($"[QA PASS] Усі інваріанти сцени, 6 башт, 4 маршрути та колоди карт валідні (Режим: {mode}).");
                }
                else
                {
                    Debug.LogWarning($"[QA REPORT] Перевірку завершено з попередженнями: {warnings} (Режим: {mode}).");
                }
            }

            return warnings == 0;
        }

        private static int ValidateTower(Tower tower, string label, Team expectedTeam, bool expectedKing)
        {
            if (tower == null)
            {
                Debug.LogWarning($"[QA] Відсутнє посилання на вежу {label}.");
                return 1;
            }

            int issues = 0;
            if (tower.team != expectedTeam || tower.isKingTower != expectedKing)
            {
                Debug.LogWarning($"[QA] Невідповідність параметрів вежі {label} (team={tower.team}, isKing={tower.isKingTower}).");
                issues++;
            }

            if (!tower.TryGetComponent<Health>(out var h) || h.MaxHealth <= 0f)
            {
                Debug.LogWarning($"[QA] Вежа {label} не має коректного компонента Health.");
                issues++;
            }

            return issues;
        }

        private static int ValidateDeckCards(IReadOnlyList<CardData> cards, Team team, string ownerLabel)
        {
            if (cards == null || cards.Count == 0)
            {
                Debug.LogWarning($"[QA] Колода {ownerLabel} порожня.");
                return 1;
            }

            int issues = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                CardData c = cards[i];
                if (!DeploymentValidator.IsCardConfigured(c, team))
                {
                    string cName = (c != null) ? c.name : "null";
                    Debug.LogWarning($"[QA] Карта #{i} ({cName}) у {ownerLabel} має неповну конфігурацію префаба або даних.");
                    issues++;
                }
            }

            return issues;
        }

        private static int ValidatePath(WaypointPath path, string label)
        {
            if (path == null || path.waypoints == null || path.waypoints.Count == 0)
            {
                Debug.LogWarning($"[QA] Маршрут {label} не призначено або він не містить точок.");
                return 1;
            }
            return 0;
        }
    }
}
