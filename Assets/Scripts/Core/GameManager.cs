using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneTowers
{
    public class GameManager : MonoBehaviour, IBattleStateProvider
    {
        public static GameManager Instance { get; private set; }

        [Header("Режим середовища (Production / Development / Testing)")]
        [SerializeField] private AppEnvironmentMode environmentMode = AppEnvironmentMode.Production;
        [SerializeField] private GameConfig gameConfig;

        [Header("Тривалість матчу")]
        [Range(60f, 600f)]
        [SerializeField] private float matchDuration = 240f;
        [Range(15f, 180f)]
        [SerializeField] private float doubleEnergyThreshold = 60f;

        [Header("Башти гравця")]
        public Tower playerKingTower;
        public Tower playerLeftTower;
        public Tower playerRightTower;

        [Header("Башти противника (ШІ)")]
        public Tower enemyKingTower;
        public Tower enemyLeftTower;
        public Tower enemyRightTower;

        [Header("Поточний стан")]
        [SerializeField] private GameState currentState = GameState.NotStarted;
        [SerializeField] private float timeRemaining;

        private static bool skipMenuOnReload = false;
        private static bool skipSplashOnMenuReturn = false;
        private bool hasRuntimeModeOverride = false;

        public AppEnvironmentMode EnvironmentMode => hasRuntimeModeOverride
            ? environmentMode
            : (environmentMode != AppEnvironmentMode.Production
                ? environmentMode
                : (gameConfig != null ? gameConfig.environmentMode : AppEnvironmentMode.Production));

        public bool IsTestModeEnabled
        {
            get
            {
#if UNITY_EDITOR || DEBUG
                return EnvironmentMode == AppEnvironmentMode.Development || EnvironmentMode == AppEnvironmentMode.Testing;
#else
                return false;
#endif
            }
        }

        public GameState CurrentState => currentState;
        public float TimeRemaining => timeRemaining;
        public float MatchDuration => matchDuration;
        public bool IsBattleActive => currentState == GameState.Playing || currentState == GameState.DoubleEnergy;
        public bool IsDoubleEnergy => currentState == GameState.DoubleEnergy;
        public bool IsGameOver => currentState == GameState.GameOver;

        public bool IsEnemyLeftTowerDestroyed => enemyLeftTowerDestroyed || (enemyLeftTower != null && enemyLeftTower.IsDestroyed);
        public bool IsEnemyRightTowerDestroyed => enemyRightTowerDestroyed || (enemyRightTower != null && enemyRightTower.IsDestroyed);
        public bool IsPlayerLeftTowerDestroyed => playerLeftTowerDestroyed || (playerLeftTower != null && playerLeftTower.IsDestroyed);
        public bool IsPlayerRightTowerDestroyed => playerRightTowerDestroyed || (playerRightTower != null && playerRightTower.IsDestroyed);

        public event Action OnMatchStarted;
        public event Action<float> OnTimerUpdated;
        public event Action OnDoubleEnergyStarted;
        public event Action OnBattleEnded;
        public event Action<GameResult, string> OnGameOver;
        public event Action<int, int> OnCrownsChanged;

        private int playerTowersDestroyedCount = 0;
        private int enemyTowersDestroyedCount = 0;
        private bool playerLeftTowerDestroyed = false;
        private bool playerRightTowerDestroyed = false;
        private bool enemyLeftTowerDestroyed = false;
        private bool enemyRightTowerDestroyed = false;
        private float lastScreenAspect = -1f;
        private int lastNotifiedWholeSecond = -1;

        public int PlayerCrowns => enemyTowersDestroyedCount;
        public int EnemyCrowns => playerTowersDestroyedCount;

        public void SetEnvironmentMode(AppEnvironmentMode mode)
        {
            hasRuntimeModeOverride = true;
            environmentMode = mode;
        }

        public static bool ConsumeSkipSplashFlag()
        {
            bool val = skipSplashOnMenuReturn;
            skipSplashOnMenuReturn = false;
            return val;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1.0f;
            matchDuration = Mathf.Max(60f, matchDuration);
            doubleEnergyThreshold = Mathf.Clamp(doubleEnergyThreshold, 15f, matchDuration * 0.5f);
            timeRemaining = matchDuration;
            lastNotifiedWholeSecond = -1;

            if (gameConfig == null)
            {
                gameConfig = GameConfig.LoadActive();
            }

            if (skipMenuOnReload)
            {
                skipMenuOnReload = false;
                currentState = GameState.Playing;
            }
            else
            {
                currentState = GameState.NotStarted;
            }

            ArenaVisualPolisher.EnsureExists();
        }

        private void Start()
        {
            FindTowersIfNull();
            SubscribeTowerEvents();
            MainMenuController.EnsureExists();

            if (IsBattleActive)
            {
                AdjustCameraToScreenAspect();
                if (IsTestModeEnabled && EnvironmentMode == AppEnvironmentMode.Testing)
                {
                    BattleQAValidator.RunFullDiagnostics(true);
                }
                NotifyTimerIfChanged(force: true);
                OnMatchStarted?.Invoke();
            }
        }

        public void StartMatch()
        {
            if (IsBattleActive) return;
            currentState = GameState.Playing;
            matchDuration = Mathf.Max(60f, matchDuration);
            doubleEnergyThreshold = Mathf.Clamp(doubleEnergyThreshold, 15f, matchDuration * 0.5f);
            timeRemaining = matchDuration;
            AdjustCameraToScreenAspect();
            if (IsTestModeEnabled && EnvironmentMode == AppEnvironmentMode.Testing)
            {
                BattleQAValidator.RunFullDiagnostics(true);
            }
            NotifyTimerIfChanged(force: true);
            OnMatchStarted?.Invoke();
        }

        private void NotifyTimerIfChanged(bool force = false)
        {
            int currentSecond = Mathf.CeilToInt(timeRemaining);
            if (force || currentSecond != lastNotifiedWholeSecond)
            {
                lastNotifiedWholeSecond = currentSecond;
                OnTimerUpdated?.Invoke(timeRemaining);
            }
        }

        public void GetTargetCameraPose(out Vector3 pos, out Quaternion rot, out float fov)
        {
            float aspect = (float)Screen.width / Mathf.Max(1f, (float)Screen.height);
            if (aspect < 0.72f)
            {
                float t = Mathf.Clamp01((0.72f - aspect) / 0.28f);
                pos = Vector3.Lerp(new Vector3(0f, 38.0f, -21.2f), new Vector3(0f, 39.2f, -21.6f), t);
                rot = Quaternion.Euler(63.5f, 0f, 0f);
                fov = Mathf.Lerp(42.5f, 44.0f, t);
            }
            else
            {
                pos = new Vector3(0f, 37.5f, -21.0f);
                rot = Quaternion.Euler(62.5f, 0f, 0f);
                fov = 42.5f;
            }
        }

        public void AdjustCameraToScreenAspect()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            lastScreenAspect = (float)Screen.width / Mathf.Max(1f, (float)Screen.height);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ArenaVisualPolisher.IsEveningMode
                ? new Color(0.05f, 0.09f, 0.18f)
                : new Color(0.14f, 0.23f, 0.36f);

            GetTargetCameraPose(out Vector3 pos, out Quaternion rot, out float fov);
            cam.transform.position = pos;
            cam.transform.rotation = rot;
            cam.fieldOfView = fov;
        }

        private void FindTowersIfNull()
        {
            if (playerKingTower == null) playerKingTower = GameObject.Find("Tower_King_Player")?.GetComponent<Tower>();
            if (playerLeftTower == null) playerLeftTower = GameObject.Find("Tower_Princess_Left_Player")?.GetComponent<Tower>();
            if (playerRightTower == null) playerRightTower = GameObject.Find("Tower_Princess_Right_Player")?.GetComponent<Tower>();

            if (enemyKingTower == null) enemyKingTower = GameObject.Find("Tower_King_Enemy")?.GetComponent<Tower>();
            if (enemyLeftTower == null) enemyLeftTower = GameObject.Find("Tower_Princess_Left_Enemy")?.GetComponent<Tower>();
            if (enemyRightTower == null) enemyRightTower = GameObject.Find("Tower_Princess_Right_Enemy")?.GetComponent<Tower>();

            if (playerKingTower == null || playerLeftTower == null || playerRightTower == null ||
                enemyKingTower == null || enemyLeftTower == null || enemyRightTower == null)
            {
                Debug.LogWarning("[GameManager] Не всі вежі знайдено на сцені — перевірте посилання у GameManager.");
            }
        }

        private void SubscribeTowerEvents()
        {
            if (playerKingTower != null && playerKingTower.TryGetComponent<Health>(out var pkHealth))
            {
                pkHealth.OnDeath += OnPlayerKingDeath;
            }
            if (enemyKingTower != null && enemyKingTower.TryGetComponent<Health>(out var ekHealth))
            {
                ekHealth.OnDeath += OnEnemyKingDeath;
            }
            if (playerLeftTower != null && playerLeftTower.TryGetComponent<Health>(out var plHealth))
            {
                plHealth.OnDeath += OnPlayerLeftPrincessDeath;
            }
            if (playerRightTower != null && playerRightTower.TryGetComponent<Health>(out var prHealth))
            {
                prHealth.OnDeath += OnPlayerRightPrincessDeath;
            }
            if (enemyLeftTower != null && enemyLeftTower.TryGetComponent<Health>(out var elHealth))
            {
                elHealth.OnDeath += OnEnemyLeftPrincessDeath;
            }
            if (enemyRightTower != null && enemyRightTower.TryGetComponent<Health>(out var erHealth))
            {
                erHealth.OnDeath += OnEnemyRightPrincessDeath;
            }
        }

        private void OnDestroy()
        {
            if (playerKingTower != null && playerKingTower.TryGetComponent<Health>(out var pkHealth)) pkHealth.OnDeath -= OnPlayerKingDeath;
            if (enemyKingTower != null && enemyKingTower.TryGetComponent<Health>(out var ekHealth)) ekHealth.OnDeath -= OnEnemyKingDeath;
            if (playerLeftTower != null && playerLeftTower.TryGetComponent<Health>(out var plHealth)) plHealth.OnDeath -= OnPlayerLeftPrincessDeath;
            if (playerRightTower != null && playerRightTower.TryGetComponent<Health>(out var prHealth)) prHealth.OnDeath -= OnPlayerRightPrincessDeath;
            if (enemyLeftTower != null && enemyLeftTower.TryGetComponent<Health>(out var elHealth)) elHealth.OnDeath -= OnEnemyLeftPrincessDeath;
            if (enemyRightTower != null && enemyRightTower.TryGetComponent<Health>(out var erHealth)) erHealth.OnDeath -= OnEnemyRightPrincessDeath;

            if (Instance == this) Instance = null;
        }

        private void OnPlayerKingDeath(Health h)
        {
            if (!IsBattleActive) return;
            playerTowersDestroyedCount = 3;
            OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
            EndGame(GameResult.Defeat, "Головну фортецю гравця знищено!");
        }

        private void OnEnemyKingDeath(Health h)
        {
            if (!IsBattleActive) return;
            enemyTowersDestroyedCount = 3;
            OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
            EndGame(GameResult.Victory, "Головну фортецю противника знищено!");
        }

        private void OnPlayerLeftPrincessDeath(Health h)
        {
            if (!IsBattleActive) return;
            playerLeftTowerDestroyed = true;
            playerTowersDestroyedCount = Mathf.Min(3, playerTowersDestroyedCount + 1);
            OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
        }

        private void OnPlayerRightPrincessDeath(Health h)
        {
            if (!IsBattleActive) return;
            playerRightTowerDestroyed = true;
            playerTowersDestroyedCount = Mathf.Min(3, playerTowersDestroyedCount + 1);
            OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
        }

        private void OnEnemyLeftPrincessDeath(Health h)
        {
            if (!IsBattleActive) return;
            enemyLeftTowerDestroyed = true;
            enemyTowersDestroyedCount = Mathf.Min(3, enemyTowersDestroyedCount + 1);
            OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
        }

        private void OnEnemyRightPrincessDeath(Health h)
        {
            if (!IsBattleActive) return;
            enemyRightTowerDestroyed = true;
            enemyTowersDestroyedCount = Mathf.Min(3, enemyTowersDestroyedCount + 1);
            OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
        }

        private void Update()
        {
            if (!IsBattleActive) return;

            float currentAspect = (float)Screen.width / Mathf.Max(1f, (float)Screen.height);
            if (Mathf.Abs(currentAspect - lastScreenAspect) > 0.02f)
            {
                AdjustCameraToScreenAspect();
            }

            timeRemaining = Mathf.Max(0f, timeRemaining - Time.deltaTime);
            NotifyTimerIfChanged();

            if (currentState == GameState.Playing && timeRemaining > 0f && timeRemaining <= doubleEnergyThreshold)
            {
                ActivateDoubleEnergy();
            }

            if (timeRemaining <= 0f)
            {
                ResolveTimeoutWinner();
            }
        }

        private void ActivateDoubleEnergy()
        {
            currentState = GameState.DoubleEnergy;

            if (ManaSystem.Instance != null)
            {
                ManaSystem.Instance.SetDoubleMana(true);
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SwitchToDoubleEnergyMusic();
            }

            OnDoubleEnergyStarted?.Invoke();
        }

        private void ResolveTimeoutWinner()
        {
            if (enemyTowersDestroyedCount > playerTowersDestroyedCount)
            {
                EndGame(GameResult.Victory, $"Час вийшов! Ви знищили більше башт ({enemyTowersDestroyedCount} проти {playerTowersDestroyedCount})!");
                return;
            }
            if (playerTowersDestroyedCount > enemyTowersDestroyedCount)
            {
                EndGame(GameResult.Defeat, $"Час вийшов! ШІ знищив більше башт ({playerTowersDestroyedCount} проти {enemyTowersDestroyedCount})!");
                return;
            }

            int playerHpInt = Mathf.RoundToInt(CalculateTotalTowerHealth(Team.Player));
            int enemyHpInt = Mathf.RoundToInt(CalculateTotalTowerHealth(Team.Enemy));

            if (playerHpInt > enemyHpInt)
            {
                EndGame(GameResult.Victory, $"Час вийшов! У вас більше здоров'я споруд ({playerHpInt} HP проти {enemyHpInt} HP)!");
            }
            else if (enemyHpInt > playerHpInt)
            {
                EndGame(GameResult.Defeat, $"Час вийшов! У ворога більше здоров'я споруд ({enemyHpInt} HP проти {playerHpInt} HP)!");
            }
            else
            {
                EndGame(GameResult.Draw, "Час вийшов! Рівність башт та однакове HP споруд — нічия!");
            }
        }

        private float CalculateTotalTowerHealth(Team team)
        {
            float sum = 0f;
            Tower king = (team == Team.Player) ? playerKingTower : enemyKingTower;
            Tower left = (team == Team.Player) ? playerLeftTower : enemyLeftTower;
            Tower right = (team == Team.Player) ? playerRightTower : enemyRightTower;

            if (king != null && king.TryGetComponent<Health>(out var kh) && !kh.IsDead) sum += kh.CurrentHealth;
            if (left != null && left.TryGetComponent<Health>(out var lh) && !lh.IsDead) sum += lh.CurrentHealth;
            if (right != null && right.TryGetComponent<Health>(out var rh) && !rh.IsDead) sum += rh.CurrentHealth;

            return sum;
        }

        public void EndGame(GameResult result, string reason)
        {
            if (currentState == GameState.GameOver) return;
            currentState = GameState.GameOver;
            Time.timeScale = 1.0f;

            OnBattleEnded?.Invoke();

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.StopMusic();
                if (result == GameResult.Victory) AudioManager.Instance.PlaySound("victory");
                else if (result == GameResult.Defeat) AudioManager.Instance.PlaySound("defeat");
            }

            StartCoroutine(DelayedGameOverModal(result, reason, 1.15f));
        }

        private System.Collections.IEnumerator DelayedGameOverModal(GameResult result, string reason, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            OnGameOver?.Invoke(result, reason);
        }

        public void RestartMatch()
        {
            skipMenuOnReload = true;
            Time.timeScale = 1.0f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void ReturnToMainMenu()
        {
            skipMenuOnReload = false;
            skipSplashOnMenuReturn = true;
            Time.timeScale = 1.0f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void OnValidate()
        {
            matchDuration = Mathf.Max(60f, matchDuration);
            doubleEnergyThreshold = Mathf.Clamp(doubleEnergyThreshold, 15f, matchDuration * 0.5f);
        }
    }
}
