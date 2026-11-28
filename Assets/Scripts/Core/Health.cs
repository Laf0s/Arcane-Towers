using System;
using UnityEngine;

namespace ArcaneTowers
{
    public class Health : MonoBehaviour, IDamageable, IHealable
    {
        [Header("Команда та тип")]
        public Team team = Team.Player;
        public bool isBuilding = false;
        public bool isFlying = false;
        [HideInInspector] public bool isTower = false;

        [Header("Здоров'я")]
        public float maxHealth = 100f;

        [field: SerializeField]
        public float currentHealth { get; private set; }

        public Team Team => team;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsDead { get; private set; }
        public bool IsBuilding => isBuilding;
        public bool IsTower => isTower;
        public bool IsFlying => isFlying;

        public event Action<Health> OnDeath;
        public event Action<float> OnDamaged;
        public event Action<float, float> OnHealthChanged;

        private void Awake()
        {
            maxHealth = Mathf.Max(1f, maxHealth);
            currentHealth = maxHealth;
            IsDead = false;
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void Initialize(float maxHp, Team unitTeam, bool building = false, bool flying = false)
        {
            maxHealth = Mathf.Max(1f, maxHp);
            currentHealth = maxHealth;
            team = unitTeam;
            isBuilding = building;
            isFlying = flying;
            IsDead = false;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void TakeDamage(float amount, Team sourceTeam)
        {
            if (IsDead || amount <= 0f || sourceTeam == team) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            currentHealth = Mathf.Max(0f, currentHealth - amount);
            OnDamaged?.Invoke(amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (currentHealth <= 0f)
            {
                Die();
            }
        }

        public void TakeDamage(float amount)
        {
            TakeDamage(amount, team == Team.Player ? Team.Enemy : Team.Player);
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void DecayHealth(float amount)
        {
            if (IsDead || amount <= 0f) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            currentHealth = Mathf.Max(0f, currentHealth - amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (currentHealth <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
            if (IsDead) return;
            IsDead = true;
            OnDeath?.Invoke(this);
            Destroy(gameObject);
        }
    }
}
