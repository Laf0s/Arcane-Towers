using UnityEngine;

namespace ArcaneTowers
{
    [CreateAssetMenu(fileName = "NewCardData", menuName = "Arcane Towers/Card Data")]
    public class CardData : ScriptableObject
    {
        [Header("Основна інформація")]
        public string cardName = "Card";
        [Range(1, 10)] public int manaCost = 3;
        public Sprite cardIcon;
        public CardType cardType = CardType.Unit;

        [Header("Налаштування юніта або споруди")]
        public GameObject unitPrefab;
        public GameObject enemyUnitPrefab;
        public UnitData unitData;
        [Range(1, 5)] public int spawnCount = 1;

        [Header("Налаштування заклинання")]
        public SpellType spellType = SpellType.Damage;
        public float spellRadius = 3.0f;
        public float spellValue = 180f;
        public GameObject spellVfxPrefab;

        private void OnValidate()
        {
            manaCost = Mathf.Clamp(manaCost, 1, 10);
            spawnCount = Mathf.Clamp(spawnCount, 1, 5);
            spellRadius = Mathf.Max(0.5f, spellRadius);
            spellValue = Mathf.Max(1f, spellValue);
        }
    }
}
