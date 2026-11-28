using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace ArcaneTowers
{
    // Контролер стартової заставки, головного меню, вікна колоди та меню паузи
    public class MainMenuController : MonoBehaviour
    {
        public static MainMenuController Instance { get; private set; }

        private static int selectedDifficulty = 1;
        private static bool hasCustomDifficultySelection = false;
        private static bool musicMuted = false;
        private static bool sfxMuted = false;
        private float baseMusicVolume = 0.52f;
        private float baseSfxVolume = 0.85f;

        private static readonly string[] BaseDiffLabels = { "ЗВИЧАЙНИЙ", "ТАКТИЧНИЙ", "МАЙСТЕР" };

        [Header("UI панелі")]
        [SerializeField] private Canvas menuCanvas;
        [SerializeField] private CanvasGroup splashGroup;
        [SerializeField] private CanvasGroup mainMenuGroup;
        [SerializeField] private GameObject deckModalObj;
        [SerializeField] private GameObject pauseModalObj;

        private Slider splashProgressBar;
        private Text splashStatusText;
        private Text splashPercentText;
        private RectTransform splashBackdropArtRect;
        private RectTransform splashCrestRect;
        private GameObject splashContinuePromptObj;
        private CanvasGroup splashContinueCanvasGroup;
        private bool splashContinueClicked = false;

        private readonly Button[] diffButtons = new Button[3];
        private Text musicBtnText;
        private Text sfxBtnText;
        private Text themeBtnText;
        private Text pauseMusicBtnText;
        private Text pauseSfxBtnText;
        private Text pauseThemeBtnText;
        private Text cardInspectorTitle;
        private Text cardInspectorDesc;

        private bool isTransitioningToBattle = false;
        private bool isPaused = false;
        private Sprite cachedCrestSprite;
        private Sprite cachedSplashBgSprite;
        private Font uiFont;

        public static void EnsureExists()
        {
            if (Instance != null) return;
            var existing = FindAnyObjectByType<MainMenuController>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            GameObject go = new GameObject("Canvas_MainMenuAndSplash");
            go.AddComponent<MainMenuController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            cachedCrestSprite = LoadSpriteResource("UI/splash_crest");
            cachedSplashBgSprite = LoadSpriteResource("UI/splash_bg");
            BuildAllUI();
        }

        private void Start()
        {
            if (AudioManager.Instance != null)
            {
                if (AudioManager.Instance.musicVolume > 0.01f) baseMusicVolume = AudioManager.Instance.musicVolume;
                if (AudioManager.Instance.sfxVolume > 0.01f) baseSfxVolume = AudioManager.Instance.sfxVolume;
            }

            ApplyAudioMuteState();
            if (hasCustomDifficultySelection) ApplyDifficultyToAI();
            RefreshDifficultyVisuals();
            RefreshThemeButtonLabels();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnBattleEnded += ClosePauseOnBattleEnd;
            }

            bool battleAlreadyRunning = GameManager.Instance != null && GameManager.Instance.IsBattleActive;
            if (battleAlreadyRunning)
            {
                splashGroup.gameObject.SetActive(false);
                mainMenuGroup.gameObject.SetActive(false);
            }
            else if (GameManager.ConsumeSkipSplashFlag())
            {
                splashGroup.gameObject.SetActive(false);
                ShowMainMenuImmediate();
            }
            else
            {
                StartCoroutine(PlaySplashThenMenuRoutine());
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (deckModalObj != null && deckModalObj.activeSelf)
                {
                    deckModalObj.SetActive(false);
                }
                else if (GameManager.Instance != null && GameManager.Instance.IsBattleActive)
                {
                    TogglePauseMenu();
                }
            }

            if (!isTransitioningToBattle && GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.NotStarted)
            {
                UpdateCinematicMenuCamera();
            }
        }

        private void UpdateCinematicMenuCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            float t = Time.unscaledTime * 0.26f;
            float orbitX = Mathf.Sin(t) * 7.2f;
            float orbitZ = -19.2f + Mathf.Cos(t * 0.8f) * 2.0f;
            float orbitY = 20.8f + Mathf.Sin(t * 1.2f) * 1.1f;

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ArenaVisualPolisher.IsEveningMode
                ? new Color(0.05f, 0.09f, 0.18f)
                : new Color(0.14f, 0.23f, 0.36f);
            cam.transform.position = new Vector3(orbitX, orbitY, orbitZ);
            cam.transform.LookAt(new Vector3(0f, 1.4f, 2.0f));
            cam.fieldOfView = 46f;
        }

        private static Sprite LoadSpriteResource(string resourcePath)
        {
            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp != null) return sp;

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return null;
        }

        private Sprite GetCardPortraitSprite(CardData card)
        {
            if (card == null) return null;
            if (card.cardIcon != null) return card.cardIcon;

            string key = card.name.Replace("Card_", "").ToLowerInvariant();
            return LoadSpriteResource($"CardIcons/{key}");
        }

        private IEnumerator PlaySplashThenMenuRoutine()
        {
            splashContinueClicked = false;
            splashGroup.gameObject.SetActive(true);
            splashGroup.alpha = 1f;
            splashGroup.interactable = true;
            splashGroup.blocksRaycasts = true;

            mainMenuGroup.gameObject.SetActive(true);
            mainMenuGroup.alpha = 0f;
            mainMenuGroup.interactable = false;
            mainMenuGroup.blocksRaycasts = false;

            if (splashContinuePromptObj != null) splashContinuePromptObj.SetActive(false);
            if (splashProgressBar != null) splashProgressBar.value = 0f;

            for (int warmup = 0; warmup < 4; warmup++)
            {
                yield return null;
            }

            float loadDuration = 2.25f;
            float elapsed = 0f;

            while (elapsed < loadDuration)
            {
                if (elapsed > 0.60f && WasContinueInputPressedThisFrame())
                {
                    elapsed = loadDuration;
                }
                else
                {
                    elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
                }

                float p = Mathf.Clamp01(elapsed / loadDuration);
                float smoothP = Mathf.SmoothStep(0f, 1f, p);

                if (splashProgressBar != null) splashProgressBar.value = smoothP;
                if (splashPercentText != null) splashPercentText.text = $"{Mathf.RoundToInt(smoothP * 100f)}%";

                if (splashStatusText != null)
                {
                    if (p < 0.34f) splashStatusText.text = "Завантаження Королівської Фортеці та річки...";
                    else if (p < 0.72f) splashStatusText.text = "Ініціалізація 9 бойових карт, ШІ та смолоскипів...";
                    else splashStatusText.text = "Королівська Арена готова до бою!";
                }

                if (splashCrestRect != null)
                {
                    float crestScale = Mathf.Lerp(0.88f, 1.02f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, p * 1.4f)));
                    splashCrestRect.localScale = Vector3.one * crestScale;
                }

                if (splashBackdropArtRect != null)
                {
                    float bgZoom = Mathf.Lerp(1.00f, 1.05f, smoothP);
                    splashBackdropArtRect.localScale = Vector3.one * bgZoom;
                }

                yield return null;
            }

            if (splashProgressBar != null) splashProgressBar.value = 1f;
            if (splashPercentText != null) splashPercentText.text = "100%";
            if (splashStatusText != null) splashStatusText.text = "Усі системи готові!";

            yield return null;
            splashContinueClicked = false;
            if (splashContinuePromptObj != null) splashContinuePromptObj.SetActive(true);

            float waitPulseTime = 0f;
            while (!splashContinueClicked && !WasContinueInputPressedThisFrame())
            {
                waitPulseTime += Mathf.Min(Time.unscaledDeltaTime, 0.033f);

                if (splashContinueCanvasGroup != null)
                {
                    splashContinueCanvasGroup.alpha = 0.78f + Mathf.Sin(waitPulseTime * 4.5f) * 0.22f;
                }
                if (splashCrestRect != null)
                {
                    splashCrestRect.localScale = Vector3.one * (1.02f + Mathf.Sin(waitPulseTime * 2.5f) * 0.02f);
                }

                yield return null;
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("ui_click");
            }

            splashGroup.interactable = false;
            splashGroup.blocksRaycasts = false;
            ShowMainMenuImmediate();
            float fadeDur = 0.45f;
            float ft = 0f;
            while (ft < fadeDur)
            {
                ft += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ft / fadeDur));
                splashGroup.alpha = 1f - k;
                mainMenuGroup.alpha = k;
                yield return null;
            }

            splashGroup.gameObject.SetActive(false);
        }

        private static bool WasContinueInputPressedThisFrame()
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            if (Keyboard.current != null &&
                (Keyboard.current.spaceKey.wasPressedThisFrame ||
                 Keyboard.current.enterKey.wasPressedThisFrame ||
                 Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            {
                return true;
            }
            return false;
        }

        private void ShowMainMenuImmediate()
        {
            mainMenuGroup.gameObject.SetActive(true);
            mainMenuGroup.alpha = 1f;
            mainMenuGroup.interactable = true;
            mainMenuGroup.blocksRaycasts = true;
            RefreshDifficultyVisuals();
            RefreshAudioButtonLabels();
            RefreshThemeButtonLabels();
        }

        private void OnStartBattleClicked()
        {
            if (isTransitioningToBattle) return;
            if (deckModalObj != null) deckModalObj.SetActive(false);
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("spawn");
            StartCoroutine(TransitionCameraAndStartBattleRoutine());
        }

        private IEnumerator TransitionCameraAndStartBattleRoutine()
        {
            isTransitioningToBattle = true;
            mainMenuGroup.interactable = false;
            mainMenuGroup.blocksRaycasts = false;

            Camera cam = Camera.main;
            Vector3 startPos = cam != null ? cam.transform.position : new Vector3(0f, 21f, -19.2f);
            Quaternion startRot = cam != null ? cam.transform.rotation : Quaternion.Euler(45f, 0f, 0f);
            float startFov = cam != null ? cam.fieldOfView : 46f;

            Vector3 targetPos = new Vector3(0f, 39.2f, -21.6f);
            Quaternion targetRot = Quaternion.Euler(63.5f, 0f, 0f);
            float targetFov = 44.0f;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.GetTargetCameraPose(out targetPos, out targetRot, out targetFov);
            }

            float dur = 0.80f;
            float t = 0f;
            while (t < dur)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));

                mainMenuGroup.alpha = 1f - k;

                if (cam != null)
                {
                    cam.transform.position = Vector3.Lerp(startPos, targetPos, k);
                    cam.transform.rotation = Quaternion.Slerp(startRot, targetRot, k);
                    cam.fieldOfView = Mathf.Lerp(startFov, targetFov, k);
                }

                yield return null;
            }

            mainMenuGroup.gameObject.SetActive(false);
            isTransitioningToBattle = false;

            if (hasCustomDifficultySelection) ApplyDifficultyToAI();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StartMatch();
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnBattleEnded -= ClosePauseOnBattleEnd;
            }
            if (Instance == this) Instance = null;
        }

        private void ClosePauseOnBattleEnd()
        {
            if (isPaused)
            {
                isPaused = false;
                if (pauseModalObj != null) pauseModalObj.SetActive(false);
                Time.timeScale = 1f;
            }
        }

        public void TogglePauseMenu()
        {
            if (pauseModalObj == null) return;
            if (!isPaused && (GameManager.Instance == null || !GameManager.Instance.IsBattleActive)) return;

            isPaused = !isPaused;
            pauseModalObj.SetActive(isPaused);
            Time.timeScale = isPaused ? 0f : 1f;

            if (isPaused && BattleHUD.Instance != null)
            {
                BattleHUD.Instance.CancelAllCardInteractions();
            }

            RefreshAudioButtonLabels();
            RefreshThemeButtonLabels();

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("ui_click");
            }
        }

        private void SelectDifficulty(int index)
        {
            selectedDifficulty = Mathf.Clamp(index, 0, 2);
            hasCustomDifficultySelection = true;
            ApplyDifficultyToAI();
            RefreshDifficultyVisuals();
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
        }

        private void ApplyDifficultyToAI()
        {
            AIController ai = FindAnyObjectByType<AIController>();
            if (ai != null) ai.SetDifficulty(selectedDifficulty);
        }

        private void RefreshDifficultyVisuals()
        {
            Color selectedBg = new Color(0.84f, 0.50f, 0.08f, 1f);
            Color idleBg = new Color(0.11f, 0.17f, 0.30f, 1f);

            for (int i = 0; i < diffButtons.Length; i++)
            {
                if (diffButtons[i] == null) continue;
                bool sel = (i == selectedDifficulty);

                Image img = diffButtons[i].GetComponent<Image>();
                if (img != null) img.color = sel ? selectedBg : idleBg;

                Outline border = diffButtons[i].GetComponent<Outline>();
                if (border != null)
                {
                    border.effectColor = sel
                        ? new Color(1.0f, 0.92f, 0.45f, 1f)
                        : new Color(0.36f, 0.50f, 0.74f, 0.85f);
                }

                Text txt = diffButtons[i].GetComponentInChildren<Text>();
                if (txt != null)
                {
                    txt.text = sel ? $"★ {BaseDiffLabels[i]}" : BaseDiffLabels[i];
                    txt.color = sel ? Color.white : new Color(0.76f, 0.86f, 0.98f);
                }
            }
        }

        private void ToggleLightingTheme()
        {
            ArenaVisualPolisher.EnsureExists();
            ArenaVisualPolisher.ToggleEveningMode();
            RefreshThemeButtonLabels();
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
        }

        private void RefreshThemeButtonLabels()
        {
            string label = ArenaVisualPolisher.IsEveningMode
                ? "★ АТМОСФЕРА: ВЕЧІРНЯ АРЕНА (НІЧ)"
                : "☀ АТМОСФЕРА: СОНЯЧНИЙ ДЕНЬ";
            if (themeBtnText != null) themeBtnText.text = label;
            if (pauseThemeBtnText != null) pauseThemeBtnText.text = label;
        }

        private void ToggleMusic()
        {
            musicMuted = !musicMuted;
            ApplyAudioMuteState();
            RefreshAudioButtonLabels();
        }

        private void ToggleSfx()
        {
            sfxMuted = !sfxMuted;
            ApplyAudioMuteState();
            RefreshAudioButtonLabels();
            if (!sfxMuted && AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
        }

        private void ApplyAudioMuteState()
        {
            if (AudioManager.Instance == null) return;
            AudioManager.Instance.musicVolume = musicMuted ? 0f : baseMusicVolume;
            AudioManager.Instance.sfxVolume = sfxMuted ? 0f : baseSfxVolume;

            AudioSource[] sources = AudioManager.Instance.GetComponents<AudioSource>();
            if (sources != null)
            {
                foreach (var s in sources)
                {
                    if (s == null) continue;
                    s.volume = s.loop ? (musicMuted ? 0f : baseMusicVolume) : (sfxMuted ? 0f : baseSfxVolume);
                }
            }
        }

        private void RefreshAudioButtonLabels()
        {
            string mLabel = musicMuted ? "Музика: ВИМК" : "Музика: УВІМК";
            string sLabel = sfxMuted ? "Звуки: ВИМК" : "Звуки: УВІМК";
            if (musicBtnText != null) musicBtnText.text = mLabel;
            if (sfxBtnText != null) sfxBtnText.text = sLabel;
            if (pauseMusicBtnText != null) pauseMusicBtnText.text = mLabel;
            if (pauseSfxBtnText != null) pauseSfxBtnText.text = sLabel;
        }

        private void BuildAllUI()
        {
            menuCanvas = gameObject.AddComponent<Canvas>();
            menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            menuCanvas.sortingOrder = 50;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            BuildMainMenuPanel();
            BuildDeckEncyclopediaModal();
            BuildPauseModal();
            BuildSplashPanel();
        }

        private static RectTransform CreateRoyalFramedBox(Transform parent, string name, Vector2 size, Vector2 pos, Color borderColor, Color innerColor, float borderThickness = 4f)
        {
            GameObject frameObj = new GameObject(name + "_GoldFrame");
            frameObj.transform.SetParent(parent, false);
            RectTransform frameRt = frameObj.AddComponent<RectTransform>();
            frameRt.sizeDelta = size;
            frameRt.anchoredPosition = pos;
            Image frameImg = frameObj.AddComponent<Image>();
            frameImg.color = borderColor;

            GameObject innerObj = new GameObject(name);
            innerObj.transform.SetParent(frameObj.transform, false);
            RectTransform innerRt = innerObj.AddComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(borderThickness, borderThickness);
            innerRt.offsetMax = new Vector2(-borderThickness, -borderThickness);
            Image innerImg = innerObj.AddComponent<Image>();
            innerImg.color = innerColor;

            return innerRt;
        }

        private void BuildSplashPanel()
        {
            GameObject splashObj = CreatePanel(transform, "SplashScreenPanel", new Color(0.03f, 0.05f, 0.12f, 1f));
            splashGroup = splashObj.AddComponent<CanvasGroup>();

            Button fullScreenClick = splashObj.AddComponent<Button>();
            fullScreenClick.transition = Selectable.Transition.None;
            fullScreenClick.onClick.AddListener(() => { splashContinueClicked = true; });

            GameObject artHolder = new GameObject("SplashHeroIllustration");
            artHolder.transform.SetParent(splashObj.transform, false);
            splashBackdropArtRect = artHolder.AddComponent<RectTransform>();
            splashBackdropArtRect.anchorMin = new Vector2(-0.18f, -0.02f);
            splashBackdropArtRect.anchorMax = new Vector2(1.18f, 1.02f);
            splashBackdropArtRect.offsetMin = Vector2.zero;
            splashBackdropArtRect.offsetMax = Vector2.zero;
            Image bgArtImg = artHolder.AddComponent<Image>();
            bgArtImg.raycastTarget = false;
            if (cachedSplashBgSprite != null)
            {
                bgArtImg.sprite = cachedSplashBgSprite;
                bgArtImg.preserveAspect = true;
                bgArtImg.color = new Color(0.94f, 0.96f, 1.0f, 1f);
            }
            else
            {
                bgArtImg.color = new Color(0.06f, 0.10f, 0.20f, 1f);
            }

            GameObject topShade = CreatePanel(splashObj.transform, "SplashTopVignette", new Color(0.03f, 0.06f, 0.14f, 0.65f));
            topShade.GetComponent<RectTransform>().anchorMin = new Vector2(0f, 0.66f);
            topShade.GetComponent<Image>().raycastTarget = false;

            GameObject bottomShade = CreatePanel(splashObj.transform, "SplashBottomVignette", new Color(0.03f, 0.06f, 0.14f, 0.88f));
            bottomShade.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 0.40f);
            bottomShade.GetComponent<Image>().raycastTarget = false;

            RectTransform crestBox = CreateRoyalFramedBox(
                splashObj.transform, "SplashCrestInner",
                new Vector2(264f, 264f), new Vector2(0f, 520f),
                new Color(0.96f, 0.78f, 0.26f, 1f),
                new Color(0.03f, 0.06f, 0.15f, 1f), 4f);
            splashCrestRect = crestBox.parent.GetComponent<RectTransform>();
            crestBox.parent.GetComponent<Image>().raycastTarget = false;

            Image crestImg = crestBox.GetComponent<Image>();
            crestImg.raycastTarget = false;
            if (cachedCrestSprite != null)
            {
                crestImg.sprite = cachedCrestSprite;
                crestImg.color = Color.white;
            }

            Text titleTxt = CreateStyledText(splashObj.transform, "SplashTitle", "ARCANE TOWERS",
                64, new Color(1.0f, 0.88f, 0.30f), new Vector2(0f, 325f), new Vector2(960f, 84f));
            titleTxt.raycastTarget = false;

            Text subTxt = CreateStyledText(splashObj.transform, "SplashSubtitle", "⚔  КОРОЛІВСЬКА ТАКТИЧНА АРЕНА  ⚔",
                25, new Color(0.76f, 0.92f, 1.0f), new Vector2(0f, 268f), new Vector2(880f, 42f));
            subTxt.raycastTarget = false;

            RectTransform bottomCard = CreateRoyalFramedBox(
                splashObj.transform, "SplashLoadingCard",
                new Vector2(860f, 265f), new Vector2(0f, -560f),
                new Color(0.95f, 0.78f, 0.26f, 1f),
                new Color(0.05f, 0.09f, 0.20f, 0.97f), 3.5f);
            bottomCard.parent.GetComponent<Image>().raycastTarget = false;
            bottomCard.GetComponent<Image>().raycastTarget = false;

            GameObject barBg = new GameObject("SplashLoadingBar");
            barBg.transform.SetParent(bottomCard, false);
            RectTransform barRect = barBg.AddComponent<RectTransform>();
            barRect.sizeDelta = new Vector2(740f, 38f);
            barRect.anchoredPosition = new Vector2(0f, 62f);
            Image barBgImg = barBg.AddComponent<Image>();
            barBgImg.color = new Color(0.10f, 0.16f, 0.28f, 1f);
            barBgImg.raycastTarget = false;
            AddOutline(barBg, new Color(0.96f, 0.80f, 0.28f, 0.95f), 2f);

            splashProgressBar = barBg.AddComponent<Slider>();
            splashProgressBar.interactable = false;
            splashProgressBar.minValue = 0f;
            splashProgressBar.maxValue = 1f;
            splashProgressBar.value = 0f;

            GameObject fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(barBg.transform, false);
            RectTransform faRect = fillArea.AddComponent<RectTransform>();
            faRect.anchorMin = new Vector2(0.008f, 0.12f);
            faRect.anchorMax = new Vector2(0.992f, 0.88f);
            faRect.sizeDelta = Vector2.zero;

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform fRect = fill.AddComponent<RectTransform>();
            fRect.sizeDelta = Vector2.zero;
            Image fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0.20f, 0.78f, 1.0f, 1f);
            fillImg.raycastTarget = false;
            splashProgressBar.fillRect = fRect;

            splashPercentText = CreateStyledText(barBg.transform, "SplashPercentText", "0%",
                21, Color.white, Vector2.zero, new Vector2(200f, 36f));
            splashPercentText.raycastTarget = false;

            splashStatusText = CreateStyledText(bottomCard, "SplashStatus", "Ініціалізація Королівської Арени...",
                21, new Color(0.84f, 0.92f, 1.0f), new Vector2(0f, 12f), new Vector2(780f, 36f));
            splashStatusText.raycastTarget = false;

            Button contBtn = CreateStyledButton(bottomCard, "SplashContinuePrompt",
                "▶  НАТИСНІТЬ БУДЬ-ДЕ АБО ПРОБІЛ, ЩОБ ПРОДОВЖИТИ",
                new Vector2(0f, -66f), new Vector2(740f, 74f),
                new Color(0.84f, 0.52f, 0.08f, 1f), 22, () => { splashContinueClicked = true; });
            splashContinuePromptObj = contBtn.gameObject;
            splashContinueCanvasGroup = splashContinuePromptObj.AddComponent<CanvasGroup>();
            splashContinuePromptObj.SetActive(false);

            Text credit = CreateStyledText(splashObj.transform, "AuthorCredit",
                "Розробник: Яцишин Андрій • Група ІПЗ-33 (№30) • Unity 6 URP",
                19, new Color(0.76f, 0.86f, 0.98f), new Vector2(0f, -755f), new Vector2(920f, 36f));
            credit.raycastTarget = false;
        }

        private void BuildMainMenuPanel()
        {
            GameObject menuRoot = CreatePanel(transform, "MainMenuPanel", new Color(0.02f, 0.05f, 0.12f, 0.28f));
            mainMenuGroup = menuRoot.AddComponent<CanvasGroup>();

            RectTransform cardBox = CreateRoyalFramedBox(
                menuRoot.transform, "RoyalMenuBox",
                new Vector2(790f, 1140f), new Vector2(0f, -10f),
                new Color(0.95f, 0.78f, 0.26f, 0.96f),
                new Color(0.05f, 0.10f, 0.21f, 0.95f), 4f);

            RectTransform crestBox = CreateRoyalFramedBox(
                cardBox, "MenuCrest",
                new Vector2(196f, 196f), new Vector2(0f, 412f),
                new Color(0.95f, 0.78f, 0.28f, 0.95f),
                new Color(0.03f, 0.06f, 0.15f, 1f), 3f);
            Image crestImg = crestBox.GetComponent<Image>();
            if (cachedCrestSprite != null)
            {
                crestImg.sprite = cachedCrestSprite;
                crestImg.color = Color.white;
            }

            CreateStyledText(cardBox, "MenuTitle", "ARCANE TOWERS",
                50, new Color(1.0f, 0.86f, 0.28f), new Vector2(0f, 270f), new Vector2(700f, 66f));

            CreateStyledText(cardBox, "MenuSub", "КОРОЛІВСЬКА ТАКТИЧНА БИТВА В РЕАЛЬНОМУ ЧАСІ",
                19, new Color(0.72f, 0.88f, 1.0f), new Vector2(0f, 224f), new Vector2(700f, 32f));

            CreateStyledText(cardBox, "DiffHeader", "РІВЕНЬ СКЛАДНОСТІ ШІ ПРОТИВНИКА:",
                18, new Color(0.94f, 0.84f, 0.52f), new Vector2(0f, 168f), new Vector2(640f, 28f));

            float[] diffXs = { -215f, 0f, 215f };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button b = CreateStyledButton(cardBox, $"DiffBtn_{i}", BaseDiffLabels[i],
                    new Vector2(diffXs[i], 116f), new Vector2(204f, 56f),
                    new Color(0.11f, 0.17f, 0.30f, 1f), 19, () => SelectDifficulty(idx));
                diffButtons[i] = b;
            }

            CreateStyledButton(cardBox, "StartBattleBtn", "⚔  В БІЙ! (ПОЧАТИ МАТЧ)",
                new Vector2(0f, 10f), new Vector2(632f, 94f),
                new Color(0.15f, 0.68f, 0.32f, 1f), 30, OnStartBattleClicked);

            CreateStyledButton(cardBox, "OpenDeckBtn", "КОЛОДА ТА ЮНІТИ (9 КАРТ)",
                new Vector2(0f, -98f), new Vector2(632f, 72f),
                new Color(0.15f, 0.44f, 0.84f, 1f), 23, () =>
                {
                    if (isTransitioningToBattle) return;
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
                    if (deckModalObj != null) deckModalObj.SetActive(true);
                });

            Button tBtn = CreateStyledButton(cardBox, "ThemeToggleBtn", "★ АТМОСФЕРА: ВЕЧІРНЯ АРЕНА (НІЧ)",
                new Vector2(0f, -190f), new Vector2(632f, 68f),
                new Color(0.28f, 0.20f, 0.58f, 1f), 21, ToggleLightingTheme);
            themeBtnText = tBtn.GetComponentInChildren<Text>();

            Button mBtn = CreateStyledButton(cardBox, "MusicToggleBtn", "Музика: УВІМК",
                new Vector2(-162f, -280f), new Vector2(306f, 62f),
                new Color(0.14f, 0.22f, 0.38f, 1f), 20, ToggleMusic);
            musicBtnText = mBtn.GetComponentInChildren<Text>();

            Button sBtn = CreateStyledButton(cardBox, "SfxToggleBtn", "Звуки: УВІМК",
                new Vector2(162f, -280f), new Vector2(306f, 62f),
                new Color(0.14f, 0.22f, 0.38f, 1f), 20, ToggleSfx);
            sfxBtnText = sBtn.GetComponentInChildren<Text>();

            CreateStyledButton(cardBox, "ReplaySplashBtn", "▶ ЗАСТАВКА",
                new Vector2(-162f, -366f), new Vector2(306f, 60f),
                new Color(0.18f, 0.32f, 0.52f, 1f), 20, () =>
                {
                    if (isTransitioningToBattle) return;
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
                    StopAllCoroutines();
                    StartCoroutine(PlaySplashThenMenuRoutine());
                });

            CreateStyledButton(cardBox, "QuitGameBtn", "✖ ВИЙТИ З ГРИ",
                new Vector2(162f, -366f), new Vector2(306f, 60f),
                new Color(0.58f, 0.16f, 0.18f, 1f), 20, QuitGame);

            Text footer = CreateStyledText(cardBox, "MenuFooter",
                "Порада: знищіть вежу Принцеси ворога, щоб розширити зону висадки! Король прокидається після удару.",
                17, new Color(0.70f, 0.82f, 0.96f), new Vector2(0f, -455f), new Vector2(720f, 52f));
            footer.fontStyle = FontStyle.Italic;
        }

        private void BuildDeckEncyclopediaModal()
        {
            deckModalObj = CreatePanel(transform, "DeckEncyclopediaModal", new Color(0.02f, 0.04f, 0.10f, 0.94f));

            RectTransform box = CreateRoyalFramedBox(
                deckModalObj.transform, "DeckBox",
                new Vector2(920f, 1380f), Vector2.zero,
                new Color(0.95f, 0.78f, 0.26f, 0.96f),
                new Color(0.05f, 0.10f, 0.20f, 0.98f), 4f);

            CreateStyledText(box, "DeckHeader", "БОЙОВА КОЛОДА ARCANE TOWERS (9 КАРТ)",
                32, new Color(1f, 0.86f, 0.30f), new Vector2(0f, 625f), new Vector2(860f, 52f));

            CreateStyledText(box, "DeckSubHeader", "Натисніть на будь-яку картку, щоб переглянути її характеристики:",
                19, new Color(0.74f, 0.88f, 1f), new Vector2(0f, 580f), new Vector2(860f, 32f));

            string[] cardAssetNames = {
                "Warrior", "Archer", "Golem",
                "Drone", "Cannon", "Mage",
                "Barbarians", "Fireball", "Heal"
            };

            List<CardData> cards = CollectAllCards(cardAssetNames);

            float startX = -270f;
            float stepX = 270f;
            float startY = 395f;
            float stepY = -285f;

            for (int i = 0; i < cards.Count && i < 9; i++)
            {
                int col = i % 3;
                int row = i / 3;
                Vector2 pos = new Vector2(startX + col * stepX, startY + row * stepY);
                CreateDeckCardTile(box, cards[i], pos);
            }

            RectTransform infoPanel = CreateRoyalFramedBox(
                box, "CardDetailPanel",
                new Vector2(830f, 175f), new Vector2(0f, -465f),
                new Color(0.30f, 0.65f, 0.98f, 0.92f),
                new Color(0.08f, 0.14f, 0.26f, 0.98f), 2.5f);

            cardInspectorTitle = CreateStyledText(infoPanel, "InspectorTitle", "Оберіть картку вище для перегляду деталей",
                25, new Color(1f, 0.88f, 0.32f), new Vector2(0f, 48f), new Vector2(780f, 40f));

            cardInspectorDesc = CreateStyledText(infoPanel, "InspectorDesc",
                "Усі параметри карт зберігаються у ScriptableObjects (Assets/GameData/Cards/).",
                19, new Color(0.86f, 0.93f, 1f), new Vector2(0f, -22f), new Vector2(780f, 96f));
            cardInspectorDesc.fontStyle = FontStyle.Normal;

            if (cards.Count > 0)
            {
                ShowCardInspectorDetails(cards[0]);
            }

            CreateStyledButton(box, "CloseDeckBtn", "✖  ПОВЕРНУТИСЯ В МЕНЮ",
                new Vector2(0f, -615f), new Vector2(460f, 70f),
                new Color(0.16f, 0.52f, 0.86f, 1f), 23, () =>
                {
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
                    deckModalObj.SetActive(false);
                });

            deckModalObj.SetActive(false);
        }

        private List<CardData> CollectAllCards(string[] fallbackOrder)
        {
            List<CardData> result = new List<CardData>();

            if (DeckManager.Instance != null && DeckManager.Instance.AllCards != null)
            {
                foreach (var c in DeckManager.Instance.AllCards)
                {
                    if (c != null && !result.Contains(c)) result.Add(c);
                }
            }

            AIController ai = FindAnyObjectByType<AIController>();
            if (ai != null && ai.AIDeck != null)
            {
                foreach (var c in ai.AIDeck)
                {
                    if (c != null && !result.Contains(c)) result.Add(c);
                }
            }

            CardData[] allLoaded = Resources.FindObjectsOfTypeAll<CardData>();
            foreach (string key in fallbackOrder)
            {
                foreach (var c in allLoaded)
                {
                    if (c != null && c.name.Contains(key) && !result.Contains(c))
                    {
                        result.Add(c);
                    }
                }
            }
            return result;
        }

        private void CreateDeckCardTile(Transform parent, CardData card, Vector2 pos)
        {
            RectTransform tile = CreateRoyalFramedBox(
                parent, $"DeckTile_{card.cardName}",
                new Vector2(236f, 258f), pos,
                new Color(0.92f, 0.76f, 0.28f, 0.92f),
                new Color(0.11f, 0.17f, 0.30f, 1f), 2.5f);

            Button btn = tile.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("ui_click");
                ShowCardInspectorDetails(card);
            });

            GameObject art = new GameObject("Art");
            art.transform.SetParent(tile, false);
            RectTransform artRt = art.AddComponent<RectTransform>();
            artRt.anchorMin = new Vector2(0.04f, 0.28f);
            artRt.anchorMax = new Vector2(0.96f, 0.96f);
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            Image artImg = art.AddComponent<Image>();
            Sprite sp = GetCardPortraitSprite(card);
            if (sp != null)
            {
                artImg.sprite = sp;
                artImg.color = Color.white;
            }
            else
            {
                artImg.color = new Color(0.22f, 0.30f, 0.45f);
            }

            GameObject badge = new GameObject("ManaBadge");
            badge.transform.SetParent(tile, false);
            RectTransform bRt = badge.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(0f, 1f);
            bRt.pivot = new Vector2(0f, 1f);
            bRt.anchoredPosition = new Vector2(6f, -6f);
            bRt.sizeDelta = new Vector2(48f, 48f);
            Image bImg = badge.AddComponent<Image>();
            bImg.color = new Color(0.75f, 0.16f, 0.98f, 1f);
            AddOutline(badge, new Color(1f, 0.86f, 0.35f, 1f), 2f);
            CreateStyledText(badge.transform, "Cost", card.manaCost.ToString(), 25, Color.white, Vector2.zero, new Vector2(48f, 48f));

            string statLine = (card.cardType == CardType.Spell)
                ? $"Радіус: {card.spellRadius:0.0}м • Сила: {card.spellValue:0}"
                : (card.unitData != null ? $"HP: {card.unitData.maxHealth:0}  •  Урон: {card.unitData.attackDamage:0}" : "");

            CreateStyledText(tile, "Name", card.cardName, 22, Color.white, new Vector2(0f, -78f), new Vector2(220f, 30f));
            Text st = CreateStyledText(tile, "Stats", statLine, 16, new Color(0.74f, 0.90f, 1f), new Vector2(0f, -106f), new Vector2(224f, 26f));
            st.fontStyle = FontStyle.Normal;
        }

        private void ShowCardInspectorDetails(CardData card)
        {
            if (card == null || cardInspectorTitle == null || cardInspectorDesc == null) return;

            cardInspectorTitle.text = $"[{card.manaCost} Еліксиру]  —  {card.cardName.ToUpperInvariant()}";

            if (card.cardType == CardType.Spell)
            {
                string kind = (card.spellType == SpellType.Damage)
                    ? "Ударне заклинання по площі: викликає вогняний метеорит із неба, що завдає шкоди ворогам та спорудам у радіусі."
                    : "Магічна аура відновлення: зцілює союзні бойові війська в радіусі дії (не діє на вежі та споруди).";
                cardInspectorDesc.text = $"{kind}\nЕфект: {card.spellValue:0} од.  |  Радіус дії: {card.spellRadius:0.0} м";
            }
            else if (card.unitData != null)
            {
                UnitData u = card.unitData;
                string moveDesc = u.isBuilding ? $"Оборонна споруда ({u.buildingLifetime:0}с)"
                    : (u.movementType == UnitMovementType.Flying ? "Літаючий" : "Наземний");
                string targetDesc = u.targetType == UnitTargetType.BuildingsOnly ? "Тільки споруди"
                    : (u.targetType == UnitTargetType.All ? "Земля та Повітря" : "Наземні цілі");
                string splashDesc = u.splashRadius > 0.1f ? $"  |  Сплеш: {u.splashRadius:0.0} м" : "";
                string countDesc = card.spawnCount > 1 ? $"  |  Загін: x{card.spawnCount}" : "";

                cardInspectorDesc.text =
                    $"Тип: {moveDesc}  |  Цілі: {targetDesc}{countDesc}{splashDesc}\n" +
                    $"Здоров'я: {u.maxHealth:0} HP  |  Урон: {u.attackDamage:0} (кожні {u.attackInterval:0.00}с)  |  Дальність: {u.attackRange:0.0} м";
            }
        }

        private void BuildPauseModal()
        {
            pauseModalObj = CreatePanel(transform, "PauseMenuModal", new Color(0.02f, 0.05f, 0.12f, 0.88f));

            RectTransform box = CreateRoyalFramedBox(
                pauseModalObj.transform, "PauseBox",
                new Vector2(680f, 730f), Vector2.zero,
                new Color(0.95f, 0.78f, 0.26f, 0.96f),
                new Color(0.06f, 0.11f, 0.22f, 0.98f), 4f);

            CreateStyledText(box, "PauseTitle", "II   ПАУЗА МАТЧУ",
                38, new Color(1f, 0.86f, 0.28f), new Vector2(0f, 278f), new Vector2(580f, 56f));

            CreateStyledButton(box, "ResumeBtn", "▶  ПРОДОВЖИТИ БІЙ",
                new Vector2(0f, 168f), new Vector2(540f, 78f),
                new Color(0.15f, 0.68f, 0.34f, 1f), 25, TogglePauseMenu);

            Button ptBtn = CreateStyledButton(box, "PauseThemeBtn", "★ АТМОСФЕРА: ВЕЧІРНЯ АРЕНА (НІЧ)",
                new Vector2(0f, 68f), new Vector2(540f, 64f),
                new Color(0.28f, 0.20f, 0.58f, 1f), 19, ToggleLightingTheme);
            pauseThemeBtnText = ptBtn.GetComponentInChildren<Text>();

            Button pmBtn = CreateStyledButton(box, "PauseMusicBtn", "Музика: УВІМК",
                new Vector2(-140f, -20f), new Vector2(260f, 60f),
                new Color(0.14f, 0.22f, 0.38f, 1f), 19, ToggleMusic);
            pauseMusicBtnText = pmBtn.GetComponentInChildren<Text>();

            Button psBtn = CreateStyledButton(box, "PauseSfxBtn", "Звуки: УВІМК",
                new Vector2(140f, -20f), new Vector2(260f, 60f),
                new Color(0.14f, 0.22f, 0.38f, 1f), 19, ToggleSfx);
            pauseSfxBtnText = psBtn.GetComponentInChildren<Text>();

            CreateStyledButton(box, "RestartFromPauseBtn", "ПОЧАТИ МАТЧ ЗНОВУ",
                new Vector2(0f, -118f), new Vector2(540f, 70f),
                new Color(0.16f, 0.50f, 0.86f, 1f), 23, () =>
                {
                    isPaused = false;
                    Time.timeScale = 1f;
                    if (GameManager.Instance != null) GameManager.Instance.RestartMatch();
                });

            CreateStyledButton(box, "ExitToMenuBtn", "ВИЙТИ В ГОЛОВНЕ МЕНЮ",
                new Vector2(0f, -212f), new Vector2(540f, 70f),
                new Color(0.58f, 0.18f, 0.20f, 1f), 23, () =>
                {
                    isPaused = false;
                    Time.timeScale = 1f;
                    if (GameManager.Instance != null) GameManager.Instance.ReturnToMainMenu();
                });

            pauseModalObj.SetActive(false);
        }

        private GameObject CreatePanel(Transform parent, string name, Color bgColor)
        {
            GameObject panel = new GameObject(name);
            panel.transform.SetParent(parent, false);
            RectTransform rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            Image img = panel.AddComponent<Image>();
            img.color = bgColor;
            return panel;
        }

        private Text CreateStyledText(Transform parent, string name, string content, int fontSize, Color color, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            Text txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            AddOutline(go, new Color(0f, 0f, 0f, 0.92f), 1.6f);
            return txt;
        }

        private Button CreateStyledButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Image img = go.AddComponent<Image>();
            img.color = new Color(bgColor.r, bgColor.g, bgColor.b, 1f);
            AddOutline(go, new Color(0.96f, 0.80f, 0.32f, 0.95f), 2.0f);

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            CreateStyledText(go.transform, "Text", label, fontSize, Color.white, Vector2.zero, size);
            return btn;
        }

        private static void AddOutline(GameObject go, Color color, float dist)
        {
            Outline o = go.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(dist, -dist);
        }

        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
