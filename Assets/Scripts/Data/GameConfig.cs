using UnityEngine;

namespace ArcaneTowers
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Arcane Towers/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Режим середовища")]
        public AppEnvironmentMode environmentMode = AppEnvironmentMode.Production;

        [Header("Кольори команд")]
        public Color playerTeamColor = new Color(0.15f, 0.56f, 0.98f);
        public Color playerGlowColor = new Color(0.22f, 0.86f, 1.0f);
        public Color enemyTeamColor = new Color(0.94f, 0.20f, 0.16f);
        public Color enemyGlowColor = new Color(1.0f, 0.36f, 0.14f);

        [Header("Базові параметри матчу та еліксиру")]
        [Range(60f, 600f)] public float matchDuration = 240f;
        [Range(15f, 180f)] public float doubleEnergyThreshold = 60f;
        [Range(5f, 20f)] public float maxMana = 10f;
        [Range(0f, 10f)] public float startingMana = 5f;
        [Range(0.1f, 3.0f)] public float baseManaRegenRate = 0.5f;
        [Range(0.2f, 5.0f)] public float doubleManaRegenRate = 1.0f;

        [Header("Освітлення та атмосфера")]
        public bool startInEveningMode = true;
        [Range(0.3f, 2.5f)] public float torchBrightnessMultiplier = 1.15f;
        [Range(0.3f, 2.5f)] public float towerGlowMultiplier = 1.20f;

        [Header("Моделі башт")]
        public GameObject kingTowerModel;
        public GameObject princessTowerModel;

        [Header("Оточення арени")]
        public GameObject bridgeModel;
        public GameObject treeModel;
        public GameObject rockModel;
        public GameObject fenceModel;
        public GameObject flowerModel;
        public GameObject bushModel;

        [Header("Моделі юнітів")]
        public GameObject warriorPlayerModel;
        public GameObject warriorEnemyModel;
        public GameObject warriorWeapon;
        public GameObject warriorShield;

        public GameObject archerPlayerModel;
        public GameObject archerEnemyModel;
        public GameObject bowPrefab;
        public GameObject arrowPrefab;

        public GameObject golemModel;
        public GameObject droneModel;

        [Header("Візуальні ефекти (VFX)")]
        public GameObject fireballVfxPrefab;
        public GameObject healVfxPrefab;
        public GameObject hitImpactVfxPrefab;
        public GameObject towerExplosionVfxPrefab;

        [Header("Музика та звуки")]
        public AudioClip battleMusic;
        public AudioClip doubleEnergyMusic;
        public AudioClip spawnSound;
        public AudioClip towerShotSound;
        public AudioClip hitSound;
        public AudioClip swordAttackSound;
        public AudioClip bowAttackSound;
        public AudioClip golemAttackSound;
        public AudioClip droneAttackSound;
        public AudioClip fireballSound;
        public AudioClip healSound;
        public AudioClip spellSound;
        public AudioClip uiClickSound;
        public AudioClip towerDestroySound;
        public AudioClip victorySound;
        public AudioClip defeatSound;

        public Color GetTeamColor(Team team) => (team == Team.Player) ? playerTeamColor : enemyTeamColor;
        public Color GetTeamGlowColor(Team team) => (team == Team.Player) ? playerGlowColor : enemyGlowColor;

        public static GameConfig LoadActive()
        {
            GameConfig cfg = Resources.Load<GameConfig>("GameConfig");
            if (cfg != null) return cfg;

            GameConfig[] all = Resources.FindObjectsOfTypeAll<GameConfig>();
            return (all != null && all.Length > 0) ? all[0] : null;
        }

        private void OnValidate()
        {
            matchDuration = Mathf.Max(60f, matchDuration);
            doubleEnergyThreshold = Mathf.Clamp(doubleEnergyThreshold, 15f, matchDuration * 0.5f);
            maxMana = Mathf.Max(5f, maxMana);
            startingMana = Mathf.Clamp(startingMana, 0f, maxMana);
        }
    }
}
