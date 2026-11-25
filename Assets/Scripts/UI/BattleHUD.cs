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

            EnsureRoyalOpaquePanelColors();
            EnsurePauseButtonOnHUD();

            if (gameOverPanel != null)
            {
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
            if (timerPanel != null && timerPanel.TryGetComponent<Image>(out var tImg))
            {
                tImg.color = new Color(0.05f, 0.10f, 0.21f, 1.0f);
            }

            Transform bottomPanel = transform.Find("BottomCardPanel");
            if (bottomPanel != null && bottomPanel.TryGetComponent<Image>(out var bImg))
            {
                bImg.color = new Color(0.05f, 0.10f, 0.21f, 1.0f);
            }

            Transform manaBar = transform.Find("ManaBar");
            if (manaBar != null && manaBar.TryGetComponent<Image>(out var mImg))
            {
                mImg.color = new Color(0.07f, 0.06f, 0.17f, 1.0f);
            }

            if (restartButton != null)
            {
                Text rTxt = restartButton.GetComponentInChildren<Text>();
                if (rTxt != null) rTxt.text = "▶ ГРАТИ ЗНОВУ";
            }
        }

        private void HandleMatchStarted()
        {
            SetHUDVisible(true);
            RefreshAllSlots();
            ShowTransientBanner("⚔  БІЙ ПОЧАВСЯ!  ⚔", new Color(0.12f, 0.45f, 0.88f, 1.0f), 1.9f);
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
            if (transform.Find("PauseHUDButton") != null) return;

            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            GameObject btnObj = new GameObject("PauseHUDButton");
            btnObj.transform.SetParent(transform, false);
            RectTransform rt = btnObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(138f, 54f);
            rt.anchoredPosition = new Vector2(20f, -14f);

            Image img = btnObj.AddComponent<Image>();
            img.color = new Color(0.05f, 0.10f, 0.21f, 1.0f);
            Outline outline = btnObj.AddComponent<Outline>();
            outline.effectColor = new Color(0.95f, 0.78f, 0.28f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            Button btn = btnObj.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (MainMenuController.Instance != null)
                {
                    MainMenuController.Instance.TogglePauseMenu();
                }
            });

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(btnObj.transform, false);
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

            if (playerCrowns > lastPlayerCrowns && playerCrowns < 3)
            {
                ShowTransientBanner("★ +1 КОРОНА! Зону висадки розширено!", new Color(0.12f, 0.50f, 0.90f, 1.0f), 2.5f);
            }
            else if (enemyCrowns > lastEnemyCrowns && enemyCrowns < 3)
            {
                ShowTransientBanner("УВАГА! ВТРАЧЕНО БАШТУ! Король прокинувся!", new Color(0.82f, 0.18f, 0.16f, 1.0f), 2.5f);
            }

            lastPlayerCrowns = playerCrowns;
            lastEnemyCrowns = enemyCrowns;
        }

        private void ShowTransientBanner(string message, Color bgColor, float duration)
        {
            if (doubleManaBanner == null) return;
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
            HandleGroundClickForSelectedCard();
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

        private void HandleGroundClickForSelectedCard()
        {
            if (CardUI.SelectedCard == null) return;

            if (Camera.main != null && UnityEngine.InputSystem.Mouse.current != null)
            {
                Vector2 mousePos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                Ray ray = Camera.main.ScreenPointToRay(mousePos);
                Plane groundPlane = new Plane(Vector3.up, Vector3.zero);

                if (groundPlane.Raycast(ray, out float enter))
                {
                    Vector3 worldPoint = ray.GetPoint(enter);
                    CardData selCard = (DeckManager.Instance != null && CardUI.SelectedCard.slotIndex >= 0 && CardUI.SelectedCard.slotIndex < DeckManager.Instance.CurrentHand.Count)
                        ? DeckManager.Instance.CurrentHand[CardUI.SelectedCard.slotIndex]
                        : null;

                    if (selCard != null && DeploymentIndicator.Instance != null)
                    {
                        bool isValid = DeckManager.Instance.CanDeployAt(selCard, worldPoint);
                        float radius = (selCard.cardType == CardType.Spell) ? selCard.spellRadius : 1.2f;
                        DeploymentIndicator.Instance.Show(worldPoint, radius, isValid, selCard.cardType == CardType.Unit);
                    }

                    if (UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
                    {
                        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                        {
                            return;
                        }

                        int slot = CardUI.SelectedCard.slotIndex;
                        if (DeckManager.Instance.TryPlayCard(slot, worldPoint))
                        {
                            CardUI.SelectedCard.Deselect();
                        }
                    }
                }
            }
        }
    }
}
