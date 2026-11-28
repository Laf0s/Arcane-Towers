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

        private float lastNotifiedMana = -1f;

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

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            NotifyManaChanged();
        }

        private void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            if (CurrentMana < maxMana)
            {
                float rate = IsDoubleMana ? doubleRegenRate : baseRegenRate;
                CurrentMana = Mathf.Min(maxMana, CurrentMana + rate * Time.deltaTime);

                if (Mathf.Abs(CurrentMana - lastNotifiedMana) >= 0.05f || CurrentMana >= maxMana)
                {
                    NotifyManaChanged();
                }
            }
        }

        private void NotifyManaChanged()
        {
            lastNotifiedMana = CurrentMana;
            OnManaChanged?.Invoke(CurrentMana, maxMana);
        }

        public bool HasMana(int cost)
        {
            return cost >= 0 && CurrentMana >= cost;
        }

        public bool TrySpendMana(int cost)
        {
            if (cost < 0) return false;
            if (cost == 0) return true;
            if (HasMana(cost))
            {
                CurrentMana -= cost;
                NotifyManaChanged();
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
            NotifyManaChanged();
        }
    }
}
