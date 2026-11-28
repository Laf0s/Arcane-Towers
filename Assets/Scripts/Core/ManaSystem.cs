using System;
using UnityEngine;

namespace ArcaneTowers
{
    public class ManaSystem : MonoBehaviour, IManaProvider
    {
        public static ManaSystem Instance { get; private set; }

        [Header("Налаштування мани")]
        [Range(5f, 20f)]
        [SerializeField] private float maxMana = 10f;
        [Range(0f, 10f)]
        [SerializeField] private float startingMana = 5f;
        [Range(0.1f, 3.0f)]
        [SerializeField] private float baseRegenRate = 0.5f;
        [Range(0.2f, 5.0f)]
        [SerializeField] private float doubleRegenRate = 1.0f;

        public float CurrentMana { get; private set; }
        public float MaxMana => maxMana;
        public bool IsDoubleMana { get; private set; } = false;

        public event Action<float, float> OnManaChanged;
        public event Action OnDoubleManaStarted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            CurrentMana = Mathf.Clamp(startingMana, 0f, maxMana);
        }

        private void Start()
        {
            OnManaChanged?.Invoke(CurrentMana, maxMana);
        }

        private void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            if (CurrentMana < maxMana)
            {
                float rate = IsDoubleMana ? doubleRegenRate : baseRegenRate;
                CurrentMana = Mathf.Min(maxMana, CurrentMana + rate * Time.deltaTime);
                OnManaChanged?.Invoke(CurrentMana, maxMana);
            }
        }

        public bool HasMana(int cost)
        {
            return CurrentMana >= cost;
        }

        public bool TrySpendMana(int cost)
        {
            if (cost <= 0) return true;
            if (HasMana(cost))
            {
                CurrentMana -= cost;
                OnManaChanged?.Invoke(CurrentMana, maxMana);
                return true;
            }
            return false;
        }

        public void SetDoubleMana(bool enabled)
        {
            if (IsDoubleMana == enabled) return;
            IsDoubleMana = enabled;
            if (enabled)
            {
                OnDoubleManaStarted?.Invoke();
            }
        }

        public void AddMana(float amount)
        {
            CurrentMana = Mathf.Clamp(CurrentMana + amount, 0f, maxMana);
            OnManaChanged?.Invoke(CurrentMana, maxMana);
        }
    }
}
