using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneTowers
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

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

        public GameState CurrentState => currentState;
        public float TimeRemaining => timeRemaining;
        public float MatchDuration => matchDuration;
        public bool IsBattleActive => currentState == GameState.Playing || currentState == GameState.DoubleEnergy;
        public bool IsDoubleEnergy => currentState == GameState.DoubleEnergy;
        public bool IsGameOver => currentState == GameState.GameOver;

        public bool IsEnemyLeftTowerDestroyed => enemyLeftTower == null || enemyLeftTower.IsDestroyed;
        public bool IsEnemyRightTowerDestroyed => enemyRightTower == null || enemyRightTower.IsDestroyed;
        public bool IsPlayerLeftTowerDestroyed => playerLeftTower == null || playerLeftTower.IsDestroyed;
        public bool IsPlayerRightTowerDestroyed => playerRightTower == null || playerRightTower.IsDestroyed;

        public event Action OnMatchStarted;
        public event Action<float> OnTimerUpdated;
        public event Action OnDoubleEnergyStarted;
        public event Action<GameResult, string> OnGameOver;
        public event Action<int, int> OnCrownsChanged;

        private int playerTowersDestroyedCount = 0;
        private int enemyTowersDestroyedCount = 0;
        private float lastScreenAspect = -1f;

        public int PlayerCrowns => enemyTowersDestroyedCount;
        public int EnemyCrowns => playerTowersDestroyedCount;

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
            timeRemaining = matchDuration;

            if (skipMenuOnReload)
            {
                skipMenuOnReload = false;
                currentState = GameState.Playing;
            }
            else
            {
                currentState = GameState.NotStarted;
            }

            SanitizeSceneObstacles();
            ArenaVisualPolisher.EnsureExists();
        }

        private void SanitizeSceneObstacles()
        {
            Transform[] allTransforms = FindObjectsByType<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                if (t.name.Contains("MountainGrass") || t.name.Contains("SM_Env_RockPile"))
                {
                    Destroy(t.gameObject);
                }
            }
        }

        private void Start()
        {
            FindTowersIfNull();
            SubscribeTowerEvents();
            MainMenuController.EnsureExists();

            if (IsBattleActive)
            {
                AdjustCameraToScreenAspect();
                OnMatchStarted?.Invoke();
            }
        }

        public void StartMatch()
        {
            if (IsBattleActive) return;
            currentState = GameState.Playing;
            timeRemaining = matchDuration;
            AdjustCameraToScreenAspect();
            OnTimerUpdated?.Invoke(timeRemaining);
            OnMatchStarted?.Invoke();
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
        }

        private void SubscribeTowerEvents()
        {
            if (playerKingTower != null && playerKingTower.TryGetComponent<Health>(out var pkHealth))
            {
                pkHealth.OnDeath += _ =>
                {
                    playerTowersDestroyedCount = 3;
                    OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
                    EndGame(GameResult.Defeat, "Головну фортецю гравця знищено!");
                };
            }

            if (enemyKingTower != null && enemyKingTower.TryGetComponent<Health>(out var ekHealth))
            {
                ekHealth.OnDeath += _ =>
                {
                    enemyTowersDestroyedCount = 3;
                    OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
                    EndGame(GameResult.Victory, "Головну фортецю противника знищено!");
                };
            }

            if (playerLeftTower != null && playerLeftTower.TryGetComponent<Health>(out var plHealth))
            {
                plHealth.OnDeath += _ =>
                {
                    playerTowersDestroyedCount++;
                    OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
                };
            }
            if (playerRightTower != null && playerRightTower.TryGetComponent<Health>(out var prHealth))
            {
                prHealth.OnDeath += _ =>
                {
                    playerTowersDestroyedCount++;
                    OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
                };
            }

            if (enemyLeftTower != null && enemyLeftTower.TryGetComponent<Health>(out var elHealth))
            {
                elHealth.OnDeath += _ =>
                {
                    enemyTowersDestroyedCount++;
                    OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
                };
            }
            if (enemyRightTower != null && enemyRightTower.TryGetComponent<Health>(out var erHealth))
            {
                erHealth.OnDeath += _ =>
                {
                    enemyTowersDestroyedCount++;
                    OnCrownsChanged?.Invoke(PlayerCrowns, EnemyCrowns);
                };
            }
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
            OnTimerUpdated?.Invoke(timeRemaining);

            // Перехід у фазу подвійної енергії на останній хвилині
            if (currentState == GameState.Playing && timeRemaining <= doubleEnergyThreshold)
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

            var ai = FindAnyObjectByType<AIController>();
            if (ai != null && ai.EnergySystem != null)
            {
                ai.EnergySystem.SetDoubleMana(true);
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

            // Якщо башт порівну — порівнюємо залишок здоров'я веж
            float playerTotalHp = CalculateTotalTowerHealth(Team.Player);
            float enemyTotalHp = CalculateTotalTowerHealth(Team.Enemy);

            if (playerTotalHp > enemyTotalHp)
            {
                EndGame(GameResult.Victory, $"Час вийшов! У вас більше здоров'я споруд ({Mathf.RoundToInt(playerTotalHp)} HP проти {Mathf.RoundToInt(enemyTotalHp)} HP)!");
            }
            else if (enemyTotalHp > playerTotalHp)
            {
                EndGame(GameResult.Defeat, $"Час вийшов! У ворога більше здоров'я споруд ({Mathf.RoundToInt(enemyTotalHp)} HP проти {Mathf.RoundToInt(playerTotalHp)} HP)!");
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
            yield return new WaitForSeconds(delay);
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
    }
}
