using UnityEngine;

namespace ArcaneTowers
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Arcane Towers/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Режим середовища")]
        public AppEnvironmentMode environmentMode = AppEnvironmentMode.Production;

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
    }
}
