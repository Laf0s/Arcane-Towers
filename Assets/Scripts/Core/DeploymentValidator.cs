using UnityEngine;

namespace ArcaneTowers
{
    // Валідатор конфігурації карт і просторових правил висадки на арені (SRP / OCP)
    public static class DeploymentValidator
    {
        public const float ArenaHalfWidth = 7.9f;
        public const float ArenaHalfLength = 14.0f;
        public const float SpawnClampX = 7.5f;
        public const float SpawnClampZ = 13.8f;

        public const float RiverHalfWidth = 1.85f;
        public const float LeftBridgeCenterX = -4.8f;
        public const float RightBridgeCenterX = 4.8f;
        public const float BridgeDeployHalfWidth = 0.88f;
        public const float BridgeWalkHalfWidth = 0.82f;

        public const float PlayerBuildingMinZ = -11.5f;
        public const float PlayerBuildingMaxZ = -2.1f;
        public const float EnemyUnlockedPocketMaxZ = 5.5f;

        // Перевірка повноти конфігурації ScriptableObject карти для команди
        public static bool IsCardConfigured(CardData card, Team team)
        {
            if (card == null) return false;

            if (card.cardType == CardType.Unit)
            {
                GameObject prefab = (team == Team.Enemy && card.enemyUnitPrefab != null)
                    ? card.enemyUnitPrefab
                    : card.unitPrefab;
                return prefab != null && card.unitData != null;
            }

            if (card.cardType == CardType.Spell)
            {
                return card.spellVfxPrefab != null && card.spellVfxPrefab.GetComponent<SpellEffect>() != null;
            }

            return false;
        }

        // Перевірка можливості висадки карти гравця у заданій точці арени
        public static bool CanDeployPlayerCardAt(CardData card, Vector3 worldPos, IBattleStateProvider battleState)
        {
            if (!IsCardConfigured(card, Team.Player)) return false;
            if (battleState != null && !battleState.IsBattleActive) return false;

            if (Mathf.Abs(worldPos.x) > ArenaHalfWidth || Mathf.Abs(worldPos.z) > ArenaHalfLength)
            {
                return false;
            }

            if (card.cardType == CardType.Spell)
            {
                return true;
            }

            bool isFlyingUnit = card.unitData.movementType == UnitMovementType.Flying;
            bool isDefensiveBuilding = card.unitData.isBuilding;

            if (IsBlockedByTowerOrBuilding(worldPos, isDefensiveBuilding))
            {
                return false;
            }

            if (isDefensiveBuilding)
            {
                return worldPos.z <= PlayerBuildingMaxZ && worldPos.z >= PlayerBuildingMinZ;
            }

            if (!isFlyingUnit && Mathf.Abs(worldPos.z) < RiverHalfWidth)
            {
                bool onLeftBridge = Mathf.Abs(worldPos.x - LeftBridgeCenterX) <= BridgeDeployHalfWidth;
                bool onRightBridge = Mathf.Abs(worldPos.x - RightBridgeCenterX) <= BridgeDeployHalfWidth;
                if (!onLeftBridge && !onRightBridge) return false;
            }

            if (worldPos.z <= 0.0f)
            {
                return true;
            }

            if (battleState != null && worldPos.z > 0.0f && worldPos.z <= EnemyUnlockedPocketMaxZ)
            {
                if (worldPos.x <= 0.25f && battleState.IsEnemyLeftTowerDestroyed) return true;
                if (worldPos.x >= -0.25f && battleState.IsEnemyRightTowerDestroyed) return true;
            }

            return false;
        }

        public static bool IsBlockedByTowerOrBuilding(Vector3 worldPos, bool isBuildingCard)
        {
            Vector2 pt = new Vector2(worldPos.x, worldPos.z);

            Tower[] towers = Object.FindObjectsByType<Tower>();
            for (int i = 0; i < towers.Length; i++)
            {
                Tower t = towers[i];
                if (t == null || !t.gameObject.activeInHierarchy || t.IsDestroyed) continue;

                float minClearance = t.isKingTower
                    ? (isBuildingCard ? 2.55f : 2.05f)
                    : (isBuildingCard ? 2.15f : 1.65f);

                Vector2 tPos = new Vector2(t.transform.position.x, t.transform.position.z);
                if (Vector2.Distance(pt, tPos) < minClearance) return true;
            }

            Unit[] units = Object.FindObjectsByType<Unit>();
            for (int i = 0; i < units.Length; i++)
            {
                Unit u = units[i];
                if (u == null || !u.gameObject.activeInHierarchy || u.Health == null || u.Health.IsDead) continue;
                if (!u.Health.isBuilding) continue;

                float minClearance = isBuildingCard ? 1.75f : 1.15f;
                Vector2 uPos = new Vector2(u.transform.position.x, u.transform.position.z);
                if (Vector2.Distance(pt, uPos) < minClearance) return true;
            }

            return false;
        }

        public static Vector3 PushOutOfObstacles(Vector3 pos, bool isFlying = false)
        {
            Vector2 pt = new Vector2(pos.x, pos.z);

            Tower[] towers = Object.FindObjectsByType<Tower>();
            for (int i = 0; i < towers.Length; i++)
            {
                Tower t = towers[i];
                if (t == null || !t.gameObject.activeInHierarchy || t.IsDestroyed) continue;

                float minR = t.isKingTower ? 2.10f : 1.70f;
                Vector2 tPos = new Vector2(t.transform.position.x, t.transform.position.z);
                Vector2 diff = pt - tPos;
                float dist = diff.magnitude;
                if (dist < minR)
                {
                    Vector2 dir = (dist > 0.01f) ? (diff / dist) : Vector2.up;
                    pt = tPos + dir * minR;
                }
            }

            Unit[] units = Object.FindObjectsByType<Unit>();
            for (int i = 0; i < units.Length; i++)
            {
                Unit u = units[i];
                if (u == null || !u.gameObject.activeInHierarchy || u.Health == null || u.Health.IsDead) continue;
                if (!u.Health.isBuilding) continue;

                const float bldMinR = 1.45f;
                Vector2 uPos = new Vector2(u.transform.position.x, u.transform.position.z);
                Vector2 diff = pt - uPos;
                float dist = diff.magnitude;
                if (dist < bldMinR)
                {
                    Vector2 dir = (dist > 0.01f) ? (diff / dist) : Vector2.right;
                    pt = uPos + dir * bldMinR;
                }
            }

            pt.x = Mathf.Clamp(pt.x, -SpawnClampX, SpawnClampX);
            pt.y = Mathf.Clamp(pt.y, -SpawnClampZ, SpawnClampZ);

            if (!isFlying && Mathf.Abs(pt.y) < RiverHalfWidth)
            {
                bool onBridge = Mathf.Abs(pt.x - LeftBridgeCenterX) <= BridgeWalkHalfWidth ||
                                Mathf.Abs(pt.x - RightBridgeCenterX) <= BridgeWalkHalfWidth;
                if (!onBridge)
                {
                    pt.y = (pos.z >= 0f) ? 1.92f : -1.92f;
                }
            }

            return new Vector3(pt.x, pos.y, pt.y);
        }
    }
}
