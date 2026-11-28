using UnityEngine;
using UnityEngine.InputSystem;

namespace ArcaneTowers
{
    // Ізольований тестовий модуль (Assets/Scripts/Testing): працює виключно в Development / Testing
    // у середовищі редактора або Debug-збірки та використовує BattleSpawnService і BattleQAValidator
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
#if !(UNITY_EDITOR || DEBUG)
            return;
#else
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
            // F4: запустити повну QA-самодіагностику інваріантів сцени
            else if (Keyboard.current.f4Key.wasPressedThisFrame)
            {
                BattleQAValidator.RunFullDiagnostics(true);
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
            }
            else if (Keyboard.current.digit1Key.wasPressedThisFrame) SpawnUnit(warriorCard, Team.Player, LaneType.Left);
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) SpawnUnit(archerCard, Team.Player, LaneType.Right);
            else if (Keyboard.current.digit3Key.wasPressedThisFrame) SpawnUnit(golemCard, Team.Player, LaneType.Left);
            else if (Keyboard.current.digit4Key.wasPressedThisFrame) SpawnUnit(droneCard, Team.Player, LaneType.Right);
            else if (Keyboard.current.digit5Key.wasPressedThisFrame) CastSpell(fireballCard, new Vector3(0f, 0f, 8.5f), Team.Player);
            else if (Keyboard.current.digit6Key.wasPressedThisFrame) CastSpell(healCard, new Vector3(-4.5f, 0f, -8.5f), Team.Player);
            else if (Keyboard.current.eKey.wasPressedThisFrame) SpawnUnit(warriorCard, Team.Enemy, LaneType.Left);
            else if (Keyboard.current.rKey.wasPressedThisFrame) SpawnUnit(archerCard, Team.Enemy, LaneType.Right);
#endif
        }

        public void SpawnUnit(CardData card, Team team, LaneType lane)
        {
            if (card == null || card.unitData == null) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            GameObject fallbackEnemy = null;
            if (team == Team.Enemy)
            {
                if (card == warriorCard) fallbackEnemy = warriorEnemyPrefab;
                else if (card == archerCard) fallbackEnemy = archerEnemyPrefab;
                else if (card == golemCard) fallbackEnemy = golemEnemyPrefab;
                else if (card == droneCard) fallbackEnemy = droneEnemyPrefab;
            }

            WaypointPath path = (team == Team.Player)
                ? ((lane == LaneType.Left) ? playerLeftPath : playerRightPath)
                : ((lane == LaneType.Left) ? enemyLeftPath : enemyRightPath);

            float spawnX = (lane == LaneType.Left) ? -4.8f : 4.8f;
            float spawnZ = (team == Team.Player) ? -11.5f : 11.5f;
            Vector3 basePos = (path != null && path.waypoints != null && path.waypoints.Count > 0 && path.waypoints[0] != null)
                ? path.waypoints[0].position
                : new Vector3(spawnX, 0f, spawnZ);

            BattleSpawnService.SpawnUnitSquad(card, team, lane, basePos, path, fallbackEnemy);
        }

        public void CastSpell(CardData card, Vector3 targetPos, Team team)
        {
            if (card == null || card.spellVfxPrefab == null) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            BattleSpawnService.CastSpell(card, team, targetPos);
        }
    }
}
