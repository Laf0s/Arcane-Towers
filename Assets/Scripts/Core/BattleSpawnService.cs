using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Єдина фабрика створення загонів юнітів та заклинань для гравця, ШІ й тестового спавнера (SRP / DRY)
    public static class BattleSpawnService
    {
        public static GameObject ResolveUnitPrefab(CardData card, Team team, GameObject fallbackEnemyPrefab = null)
        {
            if (card == null) return null;
            if (team == Team.Enemy)
            {
                if (card.enemyUnitPrefab != null) return card.enemyUnitPrefab;
                if (fallbackEnemyPrefab != null) return fallbackEnemyPrefab;
            }
            return card.unitPrefab;
        }

        public static bool SpawnUnitSquad(
            CardData card,
            Team team,
            LaneType lane,
            Vector3 worldPos,
            WaypointPath path,
            GameObject fallbackEnemyPrefab = null)
        {
            if (card == null || card.unitData == null) return false;

            GameObject prefab = ResolveUnitPrefab(card, team, fallbackEnemyPrefab);
            if (prefab == null) return false;

            bool isFlying = card.unitData.movementType == UnitMovementType.Flying;
            Quaternion spawnRot = (team == Team.Player) ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            string teamTag = (team == Team.Player) ? "Player" : "Enemy";
            List<Transform> waypoints = (path != null && path.waypoints != null) ? path.waypoints : new List<Transform>();

            int count = Mathf.Max(1, card.spawnCount);
            for (int i = 0; i < count; i++)
            {
                float xOffset = (count > 1) ? ((i - (count - 1) * 0.5f) * 1.15f) : 0f;
                Vector3 rawPos = new Vector3(
                    Mathf.Clamp(worldPos.x + xOffset, -DeploymentValidator.SpawnClampX, DeploymentValidator.SpawnClampX),
                    0f,
                    worldPos.z);
                Vector3 spawnPos = DeploymentValidator.PushOutOfObstacles(rawPos, isFlying);

                GameObject unitObj = Object.Instantiate(prefab, spawnPos, spawnRot);
                ApplyTagRecursively(unitObj, teamTag);

                Unit unit = unitObj.GetComponent<Unit>();
                if (unit == null) unit = unitObj.AddComponent<Unit>();
                unit.Initialize(card.unitData, team, lane, waypoints);
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("spawn", worldPos);
            }

            return true;
        }

        public static bool CastSpell(CardData card, Team casterTeam, Vector3 targetPos)
        {
            if (card == null || card.spellVfxPrefab == null) return false;

            Vector3 castPos = new Vector3(targetPos.x, 0.1f, targetPos.z);
            GameObject vfx = Object.Instantiate(card.spellVfxPrefab, castPos, Quaternion.identity);
            SpellEffect spell = vfx.GetComponent<SpellEffect>();
            if (spell != null)
            {
                spell.Cast(castPos, casterTeam, card.spellType, card.spellRadius, card.spellValue);
            }
            else
            {
                Object.Destroy(vfx, 2.5f);
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("spell", castPos);
            }

            return true;
        }

        private static void ApplyTagRecursively(GameObject root, string tag)
        {
            if (root == null) return;
            root.tag = tag;
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] != null) children[i].gameObject.tag = tag;
            }
        }
    }
}
