using System;
using UnityEngine;

namespace ArcaneTowers
{
    public class Health : MonoBehaviour
    {
        [Header("Команда та тип")]
        public Team team = Team.Player;
        public bool isBuilding = false;
        public bool isFlying = false;

        [Header("Здоров'я")]
        public float maxHealth = 100f;

        [field: SerializeField]
        public float currentHealth { get; private set; }

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsDead { get; private set; }

        public event Action<Health> OnDeath;
        public event Action<float> OnDamaged;
        public event Action<float, float> OnHealthChanged;

        private void Awake()
        {
            currentHealth = maxHealth;
            IsDead = false;
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void Initialize(float maxHp, Team unitTeam, bool building = false, bool flying = false)
        {
            maxHealth = maxHp;
            currentHealth = maxHp;
            team = unitTeam;
            isBuilding = building;
            isFlying = flying;
            IsDead = false;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void TakeDamage(float amount, Team sourceTeam)
        {
            if (IsDead || sourceTeam == team) return;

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
            if (IsDead) return;
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void DecayHealth(float amount)
        {
            if (IsDead) return;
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
