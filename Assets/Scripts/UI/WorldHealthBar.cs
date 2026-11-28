using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    public class WorldHealthBar : MonoBehaviour
    {
        [Header("Налаштування")]
        public float heightOffset = 4.2f;
        public Vector2 barSize = new Vector2(160f, 22f);
        public Color playerColor = new Color(0.15f, 0.85f, 0.35f);
        public Color enemyColor = new Color(0.95f, 0.25f, 0.2f);

        private Health health;
        private Canvas canvas;
        private Slider slider;
        private Image fillImage;
        private Text hpText;
        private Camera mainCamera;

        private void Awake()
        {
            health = GetComponentInParent<Health>();
            mainCamera = Camera.main;
            BuildBarVisuals();
        }

        private void Start()
        {
            if (health != null)
            {
                health.OnHealthChanged += HandleHealthChanged;
                health.OnDeath += HandleDeath;
                UpdateDisplay(health.currentHealth, health.maxHealth);
            }
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.OnHealthChanged -= HandleHealthChanged;
                health.OnDeath -= HandleDeath;
            }
        }

        private void BuildBarVisuals()
        {
            GameObject canvasObj = new GameObject("HealthCanvas");
            canvasObj.transform.SetParent(transform, false);

            Tower tower = GetComponentInParent<Tower>();
            if (tower != null && tower.isKingTower && tower.team == Team.Enemy)
            {
                // Зміщуємо шкалу HP ворожого Короля трохи вперед і нижче, щоб верхня панель таймера ніколи її не перекривала
                canvasObj.transform.localPosition = new Vector3(0f, 4.95f, -0.75f);
            }
            else
            {
                canvasObj.transform.localPosition = new Vector3(0f, heightOffset, 0f);
            }

            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
            canvasRect.sizeDelta = barSize;
            canvasRect.localScale = Vector3.one * 0.02f;

            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            Image bg = canvasObj.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.1f, 0.14f, 0.95f);

            Outline outline = canvasObj.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            slider = canvasObj.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = (health != null) ? health.maxHealth : 1000f;
            slider.value = slider.maxValue;

            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(canvasObj.transform, false);
            RectTransform fillAreaRect = fillArea.AddComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0.02f, 0.1f);
            fillAreaRect.anchorMax = new Vector2(0.98f, 0.9f);
            fillAreaRect.offsetMin = Vector2.zero;
            fillAreaRect.offsetMax = Vector2.zero;

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform fillRect = fill.AddComponent<RectTransform>();
            fillRect.sizeDelta = Vector2.zero;

            fillImage = fill.AddComponent<Image>();
            bool isPlayer = health == null || health.team == Team.Player;
            fillImage.color = isPlayer ? playerColor : enemyColor;

            slider.targetGraphic = fillImage;
            slider.fillRect = fillRect;

            GameObject textObj = new GameObject("HPText");
            textObj.transform.SetParent(canvasObj.transform, false);
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            hpText = textObj.AddComponent<Text>();
            hpText.font = defaultFont;
            hpText.fontSize = 15;
            hpText.fontStyle = FontStyle.Bold;
            hpText.alignment = TextAnchor.MiddleCenter;
            hpText.color = Color.white;

            Outline textOutline = textObj.AddComponent<Outline>();
            textOutline.effectColor = Color.black;
            textOutline.effectDistance = new Vector2(1f, -1f);
        }

        private void LateUpdate()
        {
            if (canvas == null) return;

            bool showBar = (health == null || !health.IsDead) &&
                           (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.NotStarted);
            if (canvas.gameObject.activeSelf != showBar)
            {
                canvas.gameObject.SetActive(showBar);
            }
            if (!showBar) return;

            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null)
            {
                canvas.transform.rotation = mainCamera.transform.rotation;
            }
        }

        private void HandleHealthChanged(float cur, float max)
        {
            UpdateDisplay(cur, max);
        }

        private void HandleDeath(Health h)
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        public void UpdateDisplay(float current, float max)
        {
            if (slider != null)
            {
                slider.maxValue = max;
                slider.value = current;
            }

            if (hpText != null)
            {
                hpText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
        }
    }
}
