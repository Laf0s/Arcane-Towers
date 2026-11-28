using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Автоматизований QA-валідатор інваріантів сцени та модульних логічних автотестів (працює в Development / Testing)
    public static class BattleQAValidator
    {
        private sealed class MockBattleState : IBattleStateProvider
        {
            public AppEnvironmentMode EnvironmentMode => AppEnvironmentMode.Testing;
            public GameState CurrentState => IsBattleActive ? GameState.Playing : GameState.GameOver;
            public bool IsBattleActive { get; set; } = true;
            public bool IsDoubleEnergy => false;
            public bool IsGameOver => !IsBattleActive;
            public bool IsTestModeEnabled => true;
            public bool IsEnemyLeftTowerDestroyed { get; set; }
            public bool IsEnemyRightTowerDestroyed { get; set; }
        }

        public static bool RunFullDiagnostics(bool logSuccessSummary = true)
        {
            int warnings = 0;

            warnings += RunLogicUnitTests();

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
                    Debug.Log($"[QA PASS] Модульні тести (CardDeckBuffer 0/1/4/5/9, DeploymentValidator) та інваріанти сцени пройдені успішно (Режим: {mode}).");
                }
                else
                {
                    Debug.LogWarning($"[QA REPORT] Перевірку завершено з попередженнями: {warnings} (Режим: {mode}).");
                }
            }

            return warnings == 0;
        }

        // Детерміновані модульні автотести чистих класів CardDeckBuffer (0, 1, 4, 5, 9 карт) та DeploymentValidator
        public static int RunLogicUnitTests()
        {
            int failures = 0;
            List<CardData> tempAssets = new List<CardData>(10);

            for (int i = 0; i < 9; i++)
            {
                CardData c = ScriptableObject.CreateInstance<CardData>();
                c.name = $"TestCard_{i}";
                c.manaCost = 3;
                tempAssets.Add(c);
            }

            // Тест 1: Порожня колода (0 карт)
            CardDeckBuffer emptyBuf = new CardDeckBuffer(4);
            emptyBuf.Initialize(new List<CardData>(), shuffle: false, warnIfUndersized: false);
            if (emptyBuf.HandCount != 0 || emptyBuf.NextCard != null || emptyBuf.RotateSlot(0) != null)
            {
                Debug.LogError("[QA UNIT TEST FAIL] CardDeckBuffer(0 карт) некоректний стан.");
                failures++;
            }

            // Тест 2: Колода з 1 та 4 карт (черга порожня, карта повертається у свій слот без винятків)
            int[] smallSizes = { 1, 4 };
            foreach (int sz in smallSizes)
            {
                CardDeckBuffer buf = new CardDeckBuffer(4);
                buf.Initialize(tempAssets.GetRange(0, sz), shuffle: false, warnIfUndersized: false);
                if (buf.HandCount != sz || buf.QueueCount != 0 || buf.NextCard != null)
                {
                    Debug.LogError($"[QA UNIT TEST FAIL] CardDeckBuffer({sz} карт) початковий стан.");
                    failures++;
                }

                CardData before = buf.GetCardInSlot(sz - 1);
                CardData after = buf.RotateSlot(sz - 1);
                if (before != after)
                {
                    Debug.LogError($"[QA UNIT TEST FAIL] CardDeckBuffer({sz} карт) ротація не повернула ту саму карту.");
                    failures++;
                }
            }

            // Тест 3: Колода з 5 та 9 карт (FIFO-черга крутиться правильно протягом 20 розіграшів)
            int[] fullSizes = { 5, 9 };
            foreach (int sz in fullSizes)
            {
                CardDeckBuffer buf = new CardDeckBuffer(4);
                buf.Initialize(tempAssets.GetRange(0, sz), shuffle: false, warnIfUndersized: false);
                if (buf.HandCount != 4 || buf.QueueCount != (sz - 4) || buf.NextCard != tempAssets[4])
                {
                    Debug.LogError($"[QA UNIT TEST FAIL] CardDeckBuffer({sz} карт) черга ініціалізована некоректно.");
                    failures++;
                }

                for (int step = 0; step < 20; step++)
                {
                    CardData expectedNext = buf.NextCard;
                    CardData replaced = buf.RotateSlot(step % 4);
                    if (replaced != expectedNext || buf.NextCard == null)
                    {
                        Debug.LogError($"[QA UNIT TEST FAIL] CardDeckBuffer({sz} карт) збій черги на кроці {step}.");
                        failures++;
                        break;
                    }
                }
            }

            // Тест 4: DeploymentValidator (річка, мости, будівлі та розблоковані кишені через IBattleStateProvider)
            GameObject dummyUnitPrefab = new GameObject("TempQADummyUnitPrefab");
            dummyUnitPrefab.SetActive(false);
            UnitData groundData = ScriptableObject.CreateInstance<UnitData>();
            groundData.movementType = UnitMovementType.Ground;
            groundData.isBuilding = false;

            UnitData buildingData = ScriptableObject.CreateInstance<UnitData>();
            buildingData.movementType = UnitMovementType.Ground;
            buildingData.isBuilding = true;

            CardData unitCard = tempAssets[0];
            unitCard.cardType = CardType.Unit;
            unitCard.unitPrefab = dummyUnitPrefab;
            unitCard.unitData = groundData;

            CardData bldCard = tempAssets[1];
            bldCard.cardType = CardType.Unit;
            bldCard.unitPrefab = dummyUnitPrefab;
            bldCard.unitData = buildingData;

            MockBattleState mockState = new MockBattleState { IsBattleActive = true };

            if (DeploymentValidator.CanDeployPlayerCardAt(unitCard, new Vector3(0f, 0f, 0f), mockState, false))
            {
                Debug.LogError("[QA UNIT TEST FAIL] Наземний юніт пройшов валідацію у воді поза мостом.");
                failures++;
            }
            if (!DeploymentValidator.CanDeployPlayerCardAt(unitCard, new Vector3(ArenaLayout.LeftLaneX, 0f, -0.5f), mockState, false))
            {
                Debug.LogError("[QA UNIT TEST FAIL] Наземний юніт не зміг висадитися на власному мосту.");
                failures++;
            }
            if (DeploymentValidator.CanDeployPlayerCardAt(unitCard, new Vector3(-3f, 0f, 3.0f), mockState, false))
            {
                Debug.LogError("[QA UNIT TEST FAIL] Дозволено висадку на закритій ворожій половині.");
                failures++;
            }

            mockState.IsEnemyLeftTowerDestroyed = true;
            if (!DeploymentValidator.CanDeployPlayerCardAt(unitCard, new Vector3(-3f, 0f, 3.0f), mockState, false))
            {
                Debug.LogError("[QA UNIT TEST FAIL] Не відкрилася ліва кишеня після знищення вежі ворога.");
                failures++;
            }
            if (DeploymentValidator.CanDeployPlayerCardAt(bldCard, new Vector3(-3f, 0f, 3.0f), mockState, false))
            {
                Debug.LogError("[QA UNIT TEST FAIL] Захисну споруду дозволено поставити на ворожій половині.");
                failures++;
            }

            Object.DestroyImmediate(dummyUnitPrefab);
            Object.DestroyImmediate(groundData);
            Object.DestroyImmediate(buildingData);
            for (int i = 0; i < tempAssets.Count; i++)
            {
                Object.DestroyImmediate(tempAssets[i]);
            }

            return failures;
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
