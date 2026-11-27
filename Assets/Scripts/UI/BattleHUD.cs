using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ArcaneTowers
{
    public class BattleHUD : MonoBehaviour
    {
        public static BattleHUD Instance { get; private set; }

        [Header("Слоти карт у руці")]
        [SerializeField] private List<CardUI> handSlots = new List<CardUI>();

        [Header("Наступна карта")]
        [SerializeField] private CardUI nextCardSlot;

        [Header("Мана / Енергія")]
        [SerializeField] private Slider manaSlider;
        [SerializeField] private Text manaText;
        [SerializeField] private Image manaFillImage;

        [Header("Таймер та корони")]
        [SerializeField] private Text timerText;
        [SerializeField] private Text crownScoreText;
        [SerializeField] private GameObject doubleManaBanner;

        [Header("Екран завершення матчу")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Text gameOverTitleText;
        [SerializeField] private Text gameOverReasonText;
        [SerializeField] private Button restartButton;

        private CanvasGroup hudCanvasGroup;
        private GameObject pauseHudBtnObj;
        private GameObject envModeBadgeObj;
        private Text envModeBadgeText;
        private Image arenaClickCatcherImage;
        private RectTransform manaBarRect;
        private RectTransform bottomCardPanelRect;
        private RectTransform timerPanelRect;
        private Rect lastSafeArea;
        private readonly Vector3[] uiCorners = new Vector3[4];

        private int lastPlayerCrowns = 0;
        private int lastEnemyCrowns = 0;
        private int lastCountdownSec = -1;
        private Text bannerTextComp;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            hudCanvasGroup = GetComponent<CanvasGroup>();
            if (hudCanvasGroup == null) hudCanvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        private void Start()
        {
            if (doubleManaBanner != null)
            {
                bannerTextComp = doubleManaBanner.GetComponentInChildren<Text>(true);
                Graphic[] bannerGraphics = doubleManaBanner.GetComponentsInChildren<Graphic>(true);
                for (int i = 0; i < bannerGraphics.Length; i++)
                {
                    if (bannerGraphics[i] != null) bannerGraphics[i].raycastTarget = false;
                }
            }

            if (ManaSystem.Instance != null)
            {
                ManaSystem.Instance.OnManaChanged += UpdateManaUI;
                ManaSystem.Instance.OnDoubleManaStarted += OnDoubleManaActive;
                UpdateManaUI(ManaSystem.Instance.CurrentMana, ManaSystem.Instance.MaxMana);
            }

            if (DeckManager.Instance != null)
            {
                DeckManager.Instance.OnDeckInitialized += RefreshAllSlots;
                DeckManager.Instance.OnHandCardReplaced += OnCardReplaced;
                RefreshAllSlots();
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnMatchStarted += HandleMatchStarted;
                GameManager.Instance.OnTimerUpdated += OnTimerChanged;
                GameManager.Instance.OnDoubleEnergyStarted += OnDoubleManaActive;
                GameManager.Instance.OnBattleEnded += HandleBattleEnded;
                GameManager.Instance.OnGameOver += ShowGameOverScreen;
                GameManager.Instance.OnCrownsChanged += UpdateCrownScore;
                lastPlayerCrowns = GameManager.Instance.PlayerCrowns;
                lastEnemyCrowns = GameManager.Instance.EnemyCrowns;
                UpdateCrownScore(lastPlayerCrowns, lastEnemyCrowns);
            }

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(OnRestartClicked);
                EnsureMenuButtonOnGameOver();
            }

            EnsureArenaClickCatcher();
            EnsureRoyalOpaquePanelColors();
            EnsurePauseButtonOnHUD();
            EnsureEnvironmentModeBadge();
            ApplySafeAreaToTopHUD();

            if (gameOverPanel != null)
            {
                gameOverPanel.transform.SetAsLastSibling();
                gameOverPanel.SetActive(false);
            }

            bool battleAlreadyRunning = GameManager.Instance == null || GameManager.Instance.IsBattleActive;
            SetHUDVisible(battleAlreadyRunning);
            if (battleAlreadyRunning)
            {
                ShowTransientBanner("⚔  БІЙ ПОЧАВСЯ!  ⚔", new Color(0.12f, 0.45f, 0.88f, 1.0f), 1.8f);
            }
        }

        private void EnsureRoyalOpaquePanelColors()
        {
            Transform timerPanel = transform.Find("TimerPanel");
            if (timerPanel != null)
            {
                timerPanelRect = timerPanel.GetComponent<RectTransform>();
                if (timerPanel.TryGetComponent<Image>(out var tImg))
                {
                    tImg.color = new Color(0.05f, 0.10f, 0.21f, 1.0f);
                }
            }

            Transform bottomPanel = transform.Find("BottomCardPanel");
            if (bottomPanel != null)
            {
                bottomCardPanelRect = bottomPanel.GetComponent<RectTransform>();
                if (bottomPanel.TryGetComponent<Image>(out var bImg))
                {
                    bImg.color = new Color(0.05f, 0.10f, 0.21f, 1.0f);
                }
            }

            Transform manaBar = transform.Find("ManaBar");
            if (manaBar != null)
            {
                manaBarRect = manaBar.GetComponent<RectTransform>();
                if (manaBar.TryGetComponent<Image>(out var mImg))
                {
                    mImg.color = new Color(0.07f, 0.06f, 0.17f, 1.0f);
                }
            }

            if (restartButton != null)
            {
                Text rTxt = restartButton.GetComponentInChildren<Text>();
                if (rTxt != null) rTxt.text = "▶ ГРАТИ ЗНОВУ";
            }
        }

        // Невидимий шар під елементами HUD для надійної висадки кліком/тапом на миші, тачпаді та в Device Simulator
        private void EnsureArenaClickCatcher()
        {
            Transform existing = transform.Find("ArenaDeploymentOverlay");
            if (existing != null)
            {
                existing.SetAsFirstSibling();
                arenaClickCatcherImage = existing.GetComponent<Image>();
                return;
            }

            GameObject overlayObj = new GameObject("ArenaDeploymentOverlay");
            overlayObj.transform.SetParent(transform, false);
            overlayObj.transform.SetAsFirstSibling();

            RectTransform rt = overlayObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            arenaClickCatcherImage = overlayObj.AddComponent<Image>();
            arenaClickCatcherImage.color = new Color(0f, 0f, 0f, 0f);
            arenaClickCatcherImage.raycastTarget = false;

            ArenaClickCatcher catcher = overlayObj.AddComponent<ArenaClickCatcher>();
            catcher.hud = this;
        }

        private void ApplySafeAreaToTopHUD()
        {
            Rect safe = Screen.safeArea;
            if (safe == lastSafeArea || Screen.height <= 0) return;
            lastSafeArea = safe;

            Canvas c = GetComponent<Canvas>();
            float scale = (c != null && c.scaleFactor > 0.01f) ? c.scaleFactor : 1f;
            float topInsetUnits = Mathf.Max(0f, (Screen.height - safe.yMax) / scale);

            if (timerPanelRect != null)
            {
                timerPanelRect.anchoredPosition = new Vector2(0f, -12f - topInsetUnits);
            }

            if (pauseHudBtnObj != null && pauseHudBtnObj.TryGetComponent<RectTransform>(out var prt))
            {
                prt.anchoredPosition = new Vector2(20f, -14f - topInsetUnits);
            }

            if (envModeBadgeObj != null && envModeBadgeObj.TryGetComponent<RectTransform>(out var ert))
            {
                ert.anchoredPosition = new Vector2(0f, -80f - topInsetUnits);
            }
        }

        public bool IsScreenPointOverArena(Vector2 screenPos)
        {
            RectTransform bar = manaBarRect != null ? manaBarRect : bottomCardPanelRect;
            if (bar != null)
            {
                bar.GetWorldCorners(uiCorners);
                return screenPos.y > uiCorners[1].y + 4f;
            }
            return screenPos.y > Screen.height * 0.22f;
        }

        private void HandleMatchStarted()
        {
            SetHUDVisible(true);
            if (pauseHudBtnObj != null) pauseHudBtnObj.SetActive(true);
            RefreshAllSlots();
            ShowTransientBanner("⚔  БІЙ ПОЧАВСЯ!  ⚔", new Color(0.12f, 0.45f, 0.88f, 1.0f), 1.9f);
        }

        private void HandleBattleEnded()
        {
            CancelAllCardInteractions();
            CancelInvoke(nameof(HideDoubleManaBanner));
            if (doubleManaBanner != null) doubleManaBanner.SetActive(false);
            if (pauseHudBtnObj != null) pauseHudBtnObj.SetActive(false);
        }

        public void CancelAllCardInteractions()
        {
            if (CardUI.SelectedCard != null)
            {
                CardUI.SelectedCard.CancelInteraction();
            }

            for (int i = 0; i < handSlots.Count; i++)
            {
                if (handSlots[i] != null) handSlots[i].CancelInteraction();
            }

            if (DeploymentIndicator.Instance != null)
            {
                DeploymentIndicator.Instance.Hide();
            }
        }

        public void SetHUDVisible(bool visible)
        {
            if (hudCanvasGroup == null) return;
            hudCanvasGroup.alpha = visible ? 1f : 0f;
            hudCanvasGroup.interactable = visible;
            hudCanvasGroup.blocksRaycasts = visible;
        }

        private void EnsurePauseButtonOnHUD()
        {
            Transform existing = transform.Find("PauseHUDButton");
            if (existing != null)
            {
                pauseHudBtnObj = existing.gameObject;
                return;
            }

            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            pauseHudBtnObj = new GameObject("PauseHUDButton");
            pauseHudBtnObj.transform.SetParent(transform, false);
            RectTransform rt = pauseHudBtnObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(138f, 54f);
            rt.anchoredPosition = new Vector2(20f, -14f);

            Image img = pauseHudBtnObj.AddComponent<Image>();
            img.color = new Color(0.05f, 0.10f, 0.21f, 1.0f);
            Outline outline = pauseHudBtnObj.AddComponent<Outline>();
            outline.effectColor = new Color(0.95f, 0.78f, 0.28f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            Button btn = pauseHudBtnObj.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (MainMenuController.Instance != null)
                {
                    MainMenuController.Instance.TogglePauseMenu();
                }
            });

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(pauseHudBtnObj.transform, false);
            RectTransform tr = txtObj.AddComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.sizeDelta = Vector2.zero;
            Text txt = txtObj.AddComponent<Text>();
            txt.font = defaultFont;
            txt.text = "II  ПАУЗА";
            txt.fontSize = 20;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(1f, 0.88f, 0.35f);
        }

        private void EnsureEnvironmentModeBadge()
        {
            Transform existing = transform.Find("EnvModeBadge");
            if (existing != null)
            {
                envModeBadgeObj = existing.gameObject;
                envModeBadgeText = envModeBadgeObj.GetComponentInChildren<Text>(true);
                return;
            }

            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            envModeBadgeObj = new GameObject("EnvModeBadge");
            envModeBadgeObj.transform.SetParent(transform, false);
            RectTransform rt = envModeBadgeObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(520f, 30f);
            rt.anchoredPosition = new Vector2(0f, -80f);

            Image bg = envModeBadgeObj.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.22f, 0.14f, 0.92f);
            bg.raycastTarget = false;

            GameObject txtObj = new GameObject("BadgeLabel");
            txtObj.transform.SetParent(envModeBadgeObj.transform, false);
            RectTransform tr = txtObj.AddComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.sizeDelta = Vector2.zero;

            envModeBadgeText = txtObj.AddComponent<Text>();
            envModeBadgeText.font = defaultFont;
            envModeBadgeText.fontSize = 14;
            envModeBadgeText.fontStyle = FontStyle.Bold;
            envModeBadgeText.alignment = TextAnchor.MiddleCenter;
            envModeBadgeText.color = new Color(0.55f, 1.0f, 0.65f);
            envModeBadgeText.raycastTarget = false;

            envModeBadgeObj.SetActive(false);
        }

        private void UpdateEnvironmentModeBadge()
        {
            if (envModeBadgeObj == null) return;

            bool show = GameManager.Instance != null &&
                        GameManager.Instance.IsTestModeEnabled &&
                        GameManager.Instance.IsBattleActive;

            if (envModeBadgeObj.activeSelf != show)
            {
                envModeBadgeObj.SetActive(show);
            }

            if (show && envModeBadgeText != null)
            {
                string modeName = (GameManager.Instance.EnvironmentMode == AppEnvironmentMode.Development) ? "DEV" : "TEST";
                envModeBadgeText.text = $"[{modeName} MODE]  F1: +5 Мани | F2: Хвиля | F3: Пауза ШІ | 1-6: Спавн";
            }
        }

        private void EnsureMenuButtonOnGameOver()
        {
            if (restartButton == null || restartButton.transform.parent == null) return;
            Transform modal = restartButton.transform.parent;
            if (modal.Find("MainMenuButton") != null) return;

            RectTransform restartRect = restartButton.GetComponent<RectTransform>();
            if (restartRect != null)
            {
                restartRect.sizeDelta = new Vector2(230f, 56f);
                restartRect.anchoredPosition = new Vector2(-125f, 0f);
            }

            GameObject menuBtnObj = Instantiate(restartButton.gameObject, modal);
            menuBtnObj.name = "MainMenuButton";
            RectTransform menuRect = menuBtnObj.GetComponent<RectTransform>();
            menuRect.sizeDelta = new Vector2(230f, 56f);
            menuRect.anchoredPosition = new Vector2(125f, 0f);

            Image menuImg = menuBtnObj.GetComponent<Image>();
            if (menuImg != null) menuImg.color = new Color(0.28f, 0.35f, 0.52f);

            Text menuTxt = menuBtnObj.GetComponentInChildren<Text>();
            if (menuTxt != null) menuTxt.text = "В МЕНЮ";

            Button menuBtn = menuBtnObj.GetComponent<Button>();
            if (menuBtn != null)
            {
                menuBtn.onClick.RemoveAllListeners();
                menuBtn.onClick.AddListener(() =>
                {
                    if (GameManager.Instance != null) GameManager.Instance.ReturnToMainMenu();
                });
            }
        }

        private void OnRestartClicked()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RestartMatch();
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            }
        }

        private void OnDestroy()
        {
            if (ManaSystem.Instance != null)
            {
                ManaSystem.Instance.OnManaChanged -= UpdateManaUI;
                ManaSystem.Instance.OnDoubleManaStarted -= OnDoubleManaActive;
            }

            if (DeckManager.Instance != null)
            {
                DeckManager.Instance.OnDeckInitialized -= RefreshAllSlots;
                DeckManager.Instance.OnHandCardReplaced -= OnCardReplaced;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnMatchStarted -= HandleMatchStarted;
                GameManager.Instance.OnTimerUpdated -= OnTimerChanged;
                GameManager.Instance.OnDoubleEnergyStarted -= OnDoubleManaActive;
                GameManager.Instance.OnBattleEnded -= HandleBattleEnded;
                GameManager.Instance.OnGameOver -= ShowGameOverScreen;
                GameManager.Instance.OnCrownsChanged -= UpdateCrownScore;
            }
        }

        private void UpdateCrownScore(int playerCrowns, int enemyCrowns)
        {
            if (crownScoreText != null)
            {
                crownScoreText.text = $"★ {playerCrowns} : {enemyCrowns}";
            }

            if (GameManager.Instance == null || GameManager.Instance.IsBattleActive)
            {
                if (playerCrowns > lastPlayerCrowns && playerCrowns < 3)
                {
                    ShowTransientBanner("★ +1 КОРОНА! Зону висадки розширено!", new Color(0.12f, 0.50f, 0.90f, 1.0f), 2.5f);
                }
                else if (enemyCrowns > lastEnemyCrowns && enemyCrowns < 3)
                {
                    ShowTransientBanner("УВАГА! ВТРАЧЕНО БАШТУ! Король прокинувся!", new Color(0.82f, 0.18f, 0.16f, 1.0f), 2.5f);
                }
            }

            lastPlayerCrowns = playerCrowns;
            lastEnemyCrowns = enemyCrowns;
        }

        private void ShowTransientBanner(string message, Color bgColor, float duration)
        {
            if (doubleManaBanner == null) return;
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

            CancelInvoke(nameof(HideDoubleManaBanner));
            if (bannerTextComp == null) bannerTextComp = doubleManaBanner.GetComponentInChildren<Text>(true);
            if (bannerTextComp != null) bannerTextComp.text = message;
            var img = doubleManaBanner.GetComponent<Image>();
            if (img != null) img.color = bgColor;
            doubleManaBanner.SetActive(true);
            Invoke(nameof(HideDoubleManaBanner), duration);
        }

        private void Update()
        {
            ApplySafeAreaToTopHUD();
            UpdateEnvironmentModeBadge();
            SyncArenaClickCatcherState();
        }

        private void OnTimerChanged(float remainingSeconds)
        {
            if (timerText != null)
            {
                int minutes = Mathf.FloorToInt(remainingSeconds / 60f);
                int seconds = Mathf.FloorToInt(remainingSeconds % 60f);
                timerText.text = $"{minutes:00}:{seconds:00}";
                timerText.color = (remainingSeconds <= 60f)
                    ? new Color(1.0f, 0.35f, 0.15f)
                    : new Color(1f, 0.88f, 0.25f);
            }

            int secInt = Mathf.CeilToInt(remainingSeconds);
            if (secInt <= 10 && secInt >= 1 && secInt != lastCountdownSec)
            {
                lastCountdownSec = secInt;
                ShowTransientBanner($"ФІНАЛ: {secInt}", new Color(0.82f, 0.16f, 0.14f, 1.0f), 0.85f);
            }
        }

        public void ShowGameOverScreen(GameResult result, string reason)
        {
            if (gameOverPanel == null) return;
            CancelAllCardInteractions();
            if (pauseHudBtnObj != null) pauseHudBtnObj.SetActive(false);

            gameOverPanel.transform.SetAsLastSibling();
            gameOverPanel.SetActive(true);

            if (gameOverTitleText != null)
            {
                switch (result)
                {
                    case GameResult.Victory:
                        gameOverTitleText.text = "★ ПЕРЕМОГА! ★";
                        gameOverTitleText.color = new Color(0.2f, 0.95f, 0.35f);
                        break;
                    case GameResult.Defeat:
                        gameOverTitleText.text = "✖ ПОРАЗКА ✖";
                        gameOverTitleText.color = new Color(1.0f, 0.25f, 0.25f);
                        break;
                    case GameResult.Draw:
                        gameOverTitleText.text = "БОЙОВА НІЧИЯ";
                        gameOverTitleText.color = new Color(1.0f, 0.85f, 0.2f);
                        break;
                }
            }

            if (gameOverReasonText != null)
            {
                gameOverReasonText.text = reason;
            }
        }

        private void OnDoubleManaActive()
        {
            if (manaFillImage != null)
            {
                manaFillImage.color = new Color(0.96f, 0.36f, 0.92f, 1f);
            }
            ShowTransientBanner("★  2X ШВИДКІСТЬ ЕЛІКСИРУ!  ★", new Color(0.68f, 0.12f, 0.86f, 1.0f), 3.2f);
        }

        private void HideDoubleManaBanner()
        {
            if (doubleManaBanner != null) doubleManaBanner.SetActive(false);
        }

        private void UpdateManaUI(float current, float max)
        {
            if (manaSlider != null)
            {
                manaSlider.maxValue = max;
                manaSlider.value = current;
            }

            if (manaText != null)
            {
                manaText.text = $"{Mathf.FloorToInt(current)} / {Mathf.FloorToInt(max)}";
            }
        }

        public void RefreshAllSlots()
        {
            if (DeckManager.Instance == null) return;

            var hand = DeckManager.Instance.CurrentHand;
            for (int i = 0; i < handSlots.Count; i++)
            {
                if (i < hand.Count)
                {
                    handSlots[i].slotIndex = i;
                    handSlots[i].isNextCardPreview = false;
                    handSlots[i].SetupCard(hand[i]);
                }
                else
                {
                    handSlots[i].SetupCard(null);
                }
            }

            if (nextCardSlot != null)
            {
                nextCardSlot.isNextCardPreview = true;
                nextCardSlot.SetupCard(DeckManager.Instance.NextCard);
            }
        }

        private void OnCardReplaced(int slotIndex, CardData newCard, CardData newNextCard)
        {
            if (slotIndex >= 0 && slotIndex < handSlots.Count)
            {
                handSlots[slotIndex].SetupCard(newCard);
            }

            if (nextCardSlot != null)
            {
                nextCardSlot.SetupCard(newNextCard);
            }
        }

        public void SyncArenaClickCatcherState()
        {
            CardUI selected = CardUI.SelectedCard;
            bool battleReady = Time.timeScale > 0.01f &&
                               (GameManager.Instance == null || GameManager.Instance.IsBattleActive);

            if (selected != null && !battleReady)
            {
                selected.CancelInteraction();
                selected = null;
            }

            // Додаткова підтримка правої кнопки миші для скасування вибору карти
            if (selected != null && UnityEngine.InputSystem.Mouse.current != null &&
                UnityEngine.InputSystem.Mouse.current.rightButton.wasPressedThisFrame)
            {
                selected.Deselect();
                selected = null;
            }

            if (arenaClickCatcherImage != null)
            {
                bool shouldCatch = (selected != null && battleReady);
                if (arenaClickCatcherImage.raycastTarget != shouldCatch)
                {
                    arenaClickCatcherImage.raycastTarget = shouldCatch;
                }
            }
        }

        public void UpdateSelectedCardPreviewAtScreenPos(Vector2 screenPos)
        {
            CardUI selected = CardUI.SelectedCard;
            if (selected == null || Camera.main == null || DeckManager.Instance == null) return;
            if (!IsScreenPointOverArena(screenPos)) return;

            int slot = selected.slotIndex;
            CardData selCard = (slot >= 0 && slot < DeckManager.Instance.CurrentHand.Count)
                ? DeckManager.Instance.CurrentHand[slot]
                : null;
            if (selCard == null) return;

            Ray ray = Camera.main.ScreenPointToRay(screenPos);
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out float enter) && DeploymentIndicator.Instance != null)
            {
                Vector3 worldPoint = ray.GetPoint(enter);
                bool isValid = DeckManager.Instance.CanDeployAt(selCard, worldPoint);
                float radius = (selCard.cardType == CardType.Spell) ? selCard.spellRadius : 1.2f;
                bool showZones = selCard.cardType == CardType.Unit;
                bool allowPocket = showZones && (selCard.unitData == null || !selCard.unitData.isBuilding);
                DeploymentIndicator.Instance.Show(worldPoint, radius, isValid, showZones, allowPocket);
            }
        }

        public bool TryDeploySelectedCardAtScreenPos(Vector2 screenPos)
        {
            CardUI selected = CardUI.SelectedCard;
            if (selected == null || Camera.main == null || DeckManager.Instance == null) return false;
            if (Time.timeScale <= 0.01f || (GameManager.Instance != null && !GameManager.Instance.IsBattleActive))
            {
                selected.CancelInteraction();
                return false;
            }

            if (!IsScreenPointOverArena(screenPos)) return false;

            Ray ray = Camera.main.ScreenPointToRay(screenPos);
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (!groundPlane.Raycast(ray, out float enter)) return false;

            Vector3 worldPoint = ray.GetPoint(enter);
            int slot = selected.slotIndex;

            // TryPlayCard оновлює слот і очищує вибір усередині SetupCard,
            // тому використовуємо локальне посилання selected
            if (DeckManager.Instance.TryPlayCard(slot, worldPoint))
            {
                if (selected != null) selected.Deselect();
                if (CardUI.SelectedCard != null) CardUI.SelectedCard.Deselect();
                if (arenaClickCatcherImage != null) arenaClickCatcherImage.raycastTarget = false;
                return true;
            }

            UpdateSelectedCardPreviewAtScreenPos(screenPos);
            return false;
        }
    }

    // Приймач кліків, тапів та ведення по арені через EventSystem (працює з мишею, тачпадом і Device Simulator)
    public class ArenaClickCatcher : MonoBehaviour, IPointerDownHandler, IPointerMoveHandler, IDragHandler, IPointerUpHandler
    {
        public BattleHUD hud;
        private bool deployedOnPress = false;

        public void OnPointerMove(PointerEventData eventData)
        {
            if (hud != null && CardUI.SelectedCard != null)
            {
                hud.UpdateSelectedCardPreviewAtScreenPos(eventData.position);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            deployedOnPress = false;
            CardUI selected = CardUI.SelectedCard;
            if (hud == null || selected == null) return;

            if (eventData.button == PointerEventData.InputButton.Right)
            {
                selected.Deselect();
                return;
            }

            if (eventData.button != PointerEventData.InputButton.Left) return;

            if (hud.TryDeploySelectedCardAtScreenPos(eventData.position))
            {
                deployedOnPress = true;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (deployedOnPress || hud == null || CardUI.SelectedCard == null) return;
            hud.UpdateSelectedCardPreviewAtScreenPos(eventData.position);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (deployedOnPress || hud == null || CardUI.SelectedCard == null) return;
            if (eventData.button != PointerEventData.InputButton.Left) return;

            hud.TryDeploySelectedCardAtScreenPos(eventData.position);
        }
    }
}
