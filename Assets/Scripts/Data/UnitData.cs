using UnityEngine;

namespace ArcaneTowers
{
    [CreateAssetMenu(fileName = "NewUnitData", menuName = "Arcane Towers/Unit Data")]
    public class UnitData : ScriptableObject
    {
        [Header("Загальні дані")]
        public string unitName = "Warrior";
        public Sprite icon;

        [Header("Здоров'я та рух")]
        public float maxHealth = 500f;
        public float moveSpeed = 3.0f;
        public UnitMovementType movementType = UnitMovementType.Ground;

        [Header("Параметри споруди")]
        public bool isBuilding = false;
        public float buildingLifetime = 0f;

        [Header("Параметри бою")]
        public float attackDamage = 45f;
        public float attackInterval = 1.2f;
        public float attackRange = 1.6f;
        public float detectionRadius = 6.0f;
        public UnitTargetType targetType = UnitTargetType.GroundOnly;
        public float splashRadius = 0f;

        [Header("Дистанційна атака")]
        public bool isRanged = false;
        public GameObject projectilePrefab;

        private void OnValidate()
        {
            maxHealth = Mathf.Max(1f, maxHealth);
            moveSpeed = Mathf.Max(0f, moveSpeed);
            buildingLifetime = Mathf.Max(0f, buildingLifetime);
            attackDamage = Mathf.Max(0f, attackDamage);
            attackInterval = Mathf.Max(0.1f, attackInterval);
            attackRange = Mathf.Max(0.5f, attackRange);
            detectionRadius = Mathf.Max(attackRange, detectionRadius);
            splashRadius = Mathf.Max(0f, splashRadius);
        }
    }
}
