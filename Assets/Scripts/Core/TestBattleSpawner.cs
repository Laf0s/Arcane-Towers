using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArcaneTowers
{
    // Гарячі клавіші тестування (працюють виключно у режимах Development та Testing під час активного бою)
    public class TestBattleSpawner : MonoBehaviour
    {
        [Header("Дані карт")]
        public CardData warriorCard;
        public CardData archerCard;
        public CardData golemCard;
        public CardData droneCard;
        public CardData fireballCard;
        public CardData healCard;

        [Header("Префаби ворогів")]
        public GameObject warriorEnemyPrefab;
        public GameObject archerEnemyPrefab;
        public GameObject golemEnemyPrefab;
        public GameObject droneEnemyPrefab;

        [Header("Шляхи")]
        public WaypointPath playerLeftPath;
        public WaypointPath playerRightPath;
        public WaypointPath enemyLeftPath;
        public WaypointPath enemyRightPath;

        [HideInInspector] public bool autoEnemySpawn = false;
        [HideInInspector] public float enemySpawnInterval = 9.0f;

        private void Start()
        {
            if (playerLeftPath == null) playerLeftPath = GameObject.Find("Path_Player_Left")?.GetComponent<WaypointPath>();
            if (playerRightPath == null) playerRightPath = GameObject.Find("Path_Player_Right")?.GetComponent<WaypointPath>();
            if (enemyLeftPath == null) enemyLeftPath = GameObject.Find("Path_Enemy_Left")?.GetComponent<WaypointPath>();
            if (enemyRightPath == null) enemyRightPath = GameObject.Find("Path_Enemy_Right")?.GetComponent<WaypointPath>();
        }

        private void Update()
        {
            // У режимі Production або поза активним боєм усі тестові клавіші повністю вимкнено
            if (GameManager.Instance == null || !GameManager.Instance.IsTestModeEnabled) return;
            if (!GameManager.Instance.IsBattleActive || Time.timeScale <= 0.01f) return;
            if (Keyboard.current == null) return;

            // F1: додати +5 мани
            if (Keyboard.current.f1Key.wasPressedThisFrame)
            {
                if (ManaSystem.Instance != null)
                {
                    ManaSystem.Instance.AddMana(5.0f);
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
                }
            }
            // F2: тестова зустрічна хвиля на обох лініях
            else if (Keyboard.current.f2Key.wasPressedThisFrame)
            {
                SpawnUnit(warriorCard, Team.Player, LaneType.Left);
                SpawnUnit(archerCard, Team.Player, LaneType.Right);
                SpawnUnit(warriorCard, Team.Enemy, LaneType.Left);
                SpawnUnit(archerCard, Team.Enemy, LaneType.Right);
            }
            // F3: увімкнути або поставити на паузу ШІ
            else if (Keyboard.current.f3Key.wasPressedThisFrame)
            {
                AIController ai = FindAnyObjectByType<AIController>();
                if (ai != null)
                {
                    ai.enabled = !ai.enabled;
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
                }
            }
            else if (Keyboard.current.digit1Key.wasPressedThisFrame) SpawnUnit(warriorCard, Team.Player, LaneType.Left);
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) SpawnUnit(archerCard, Team.Player, LaneType.Right);
            else if (Keyboard.current.digit3Key.wasPressedThisFrame) SpawnUnit(golemCard, Team.Player, LaneType.Left);
            else if (Keyboard.current.digit4Key.wasPressedThisFrame) SpawnUnit(droneCard, Team.Player, LaneType.Right);
            else if (Keyboard.current.digit5Key.wasPressedThisFrame) CastSpell(fireballCard, new Vector3(0, 0, 8.5f), Team.Player);
            else if (Keyboard.current.digit6Key.wasPressedThisFrame) CastSpell(healCard, new Vector3(-4.5f, 0, -8.5f), Team.Player);
            else if (Keyboard.current.eKey.wasPressedThisFrame) SpawnUnit(warriorCard, Team.Enemy, LaneType.Left);
            else if (Keyboard.current.rKey.wasPressedThisFrame) SpawnUnit(archerCard, Team.Enemy, LaneType.Right);
        }

        public void SpawnUnit(CardData card, Team team, LaneType lane)
        {
            if (card == null) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            GameObject prefabToSpawn = card.unitPrefab;
            if (team == Team.Enemy)
            {
                if (card.enemyUnitPrefab != null) prefabToSpawn = card.enemyUnitPrefab;
                else if (card == warriorCard && warriorEnemyPrefab != null) prefabToSpawn = warriorEnemyPrefab;
                else if (card == archerCard && archerEnemyPrefab != null) prefabToSpawn = archerEnemyPrefab;
                else if (card == golemCard && golemEnemyPrefab != null) prefabToSpawn = golemEnemyPrefab;
                else if (card == droneCard && droneEnemyPrefab != null) prefabToSpawn = droneEnemyPrefab;
            }
            if (prefabToSpawn == null) return;

            WaypointPath path = (team == Team.Player)
                ? ((lane == LaneType.Left) ? playerLeftPath : playerRightPath)
                : ((lane == LaneType.Left) ? enemyLeftPath : enemyRightPath);

            float spawnX = (lane == LaneType.Left) ? -4.8f : 4.8f;
            float spawnZ = (team == Team.Player) ? -11.5f : 11.5f;
            Vector3 basePos = (path != null && path.waypoints.Count > 0) ? path.waypoints[0].position : new Vector3(spawnX, 0, spawnZ);
            Quaternion spawnRot = (team == Team.Player) ? Quaternion.identity : Quaternion.Euler(0, 180f, 0);

            bool isFlying = card.unitData != null && card.unitData.movementType == UnitMovementType.Flying;
            int count = Mathf.Max(1, card.spawnCount);
            for (int i = 0; i < count; i++)
            {
                float xOffset = (count > 1) ? ((i - (count - 1) * 0.5f) * 1.15f) : 0f;
                Vector3 spawnPos = DeckManager.PushOutOfObstacles(new Vector3(basePos.x + xOffset, 0f, basePos.z), isFlying);

                GameObject unitObj = Instantiate(prefabToSpawn, spawnPos, spawnRot);
                string teamTag = (team == Team.Player) ? "Player" : "Enemy";
                unitObj.tag = teamTag;
                foreach (var t in unitObj.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.tag = teamTag;
                }

                Unit unit = unitObj.GetComponent<Unit>();
                if (unit != null)
                {
                    var wps = (path != null) ? path.waypoints : new List<Transform>();
                    unit.Initialize(card.unitData, team, lane, wps);
                }
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("spawn", basePos);
            }
        }

        public void CastSpell(CardData card, Vector3 targetPos, Team team)
        {
            if (card == null || card.spellVfxPrefab == null) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            GameObject vfx = Instantiate(card.spellVfxPrefab, targetPos, Quaternion.identity);
            SpellEffect spell = vfx.GetComponent<SpellEffect>();
            if (spell != null)
            {
                spell.Cast(targetPos, team, card.spellType, card.spellRadius, card.spellValue);
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("spell", targetPos);
            }
        }
    }
}
