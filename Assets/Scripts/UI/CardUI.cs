using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ArcaneTowers
{
    public class CardUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("Індекс слота (0..3)")]
        public int slotIndex = 0;
        public bool isNextCardPreview = false;

        [Header("UI елементи")]
        public Image cardArtwork;
        public Image cardFrame;
        public Image manaBadge;
        public Text manaCostText;
        public Text cardNameText;
        public Image disabledOverlay;
        public Outline cardOutline;

        private CardData currentCard;
        private Canvas canvas;
        private RectTransform rectTransform;
        private CanvasGroup canvasGroup;
        private Vector2 originalAnchoredPosition;
        private Vector2 dragPointerAnchoredPos;
        private bool isDragging = false;
        private bool isSelected = false;

        public static CardUI SelectedCard { get; private set; }

        private bool IsInteractionAllowed()
        {
            if (isNextCardPreview || currentCard == null) return false;
            if (Time.timeScale <= 0.01f) return false;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return false;
            return true;
        }

        private void Awake()
        {
            if (SelectedCard == null) SelectedCard = null;
            rectTransform = GetComponent<RectTransform>();
            canvas = GetComponentInParent<Canvas>();
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();

            if (cardOutline == null) cardOutline = GetComponent<Outline>();
            if (cardOutline != null) cardOutline.enabled = false;

            if (!isNextCardPreview && rectTransform != null)
            {
                originalAnchoredPosition = new Vector2(rectTransform.anchoredPosition.x, -10f);
                rectTransform.anchoredPosition = originalAnchoredPosition;
            }
            else if (rectTransform != null)
            {
                originalAnchoredPosition = rectTransform.anchoredPosition;
            }

            Transform badgeTr = transform.Find("ManaBadge");
            if (badgeTr != null && badgeTr.TryGetComponent<RectTransform>(out var badgeRect))
            {
                badgeRect.pivot = new Vector2(0.06f, 0.94f);
                badgeRect.anchoredPosition = new Vector2(2f, -2f);
            }

            // Події кліку та перетягування приймає лише кореневий елемент слота картки
            Image rootImg = GetComponent<Image>();
            if (rootImg != null) rootImg.raycastTarget = !isNextCardPreview;

            Graphic[] childGraphics = GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < childGraphics.Length; i++)
            {
                if (childGraphics[i] != null && childGraphics[i].gameObject != gameObject)
                {
                    childGraphics[i].raycastTarget = false;
                }
            }
        }

        private void OnDisable()
        {
            CancelInteraction();
        }

        private void OnDestroy()
        {
            if (SelectedCard == this) SelectedCard = null;
        }

        private void Update()
        {
            if (currentCard == null || isNextCardPreview) return;

            if ((isDragging || isSelected) && !IsInteractionAllowed())
            {
                CancelInteraction();
                return;
            }

            bool hasEnoughMana = ManaSystem.Instance != null && ManaSystem.Instance.HasMana(currentCard.manaCost);
            if (disabledOverlay != null)
            {
                disabledOverlay.gameObject.SetActive(!hasEnoughMana);
            }

            if (!isDragging && rectTransform != null)
            {
                float targetY = originalAnchoredPosition.y + (isSelected ? 12f : (hasEnoughMana ? 4f : -3f));
                Vector2 pos = rectTransform.anchoredPosition;
                pos.y = Mathf.Lerp(pos.y, targetY, Time.deltaTime * 12f);
                rectTransform.anchoredPosition = pos;
            }
        }

        public void CancelInteraction()
        {
            isDragging = false;
            isSelected = false;
            if (SelectedCard == this) SelectedCard = null;
            if (cardOutline != null) cardOutline.enabled = false;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1.0f;
                canvasGroup.blocksRaycasts = true;
            }
            transform.localScale = Vector3.one;
            if (rectTransform != null) rectTransform.anchoredPosition = originalAnchoredPosition;

            if (DeploymentIndicator.Instance != null)
            {
                DeploymentIndicator.Instance.Hide();
            }

            if (BattleHUD.Instance != null)
            {
                BattleHUD.Instance.SyncArenaClickCatcherState();
            }
        }

        public void Setup(CardData card)
        {
            SetupCard(card);
        }

        public void SetupCard(CardData card)
        {
            currentCard = card;
            if (card == null)
            {
                CancelInteraction();
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            if (cardArtwork != null)
            {
                Sprite iconSprite = ResolveCardSprite(card);
                if (iconSprite != null)
                {
                    cardArtwork.sprite = iconSprite;
                    cardArtwork.color = Color.white;
                    cardArtwork.enabled = true;
                }
                else
                {
                    cardArtwork.sprite = null;
                    cardArtwork.color = new Color(0.2f, 0.25f, 0.35f, 1f);
                    cardArtwork.enabled = true;
                }
            }

            if (manaCostText != null) manaCostText.text = card.manaCost.ToString();
            if (cardNameText != null) cardNameText.text = card.cardName;

            CancelInteraction();
        }

        private static Sprite ResolveCardSprite(CardData card)
        {
            if (card == null) return null;
            if (card.cardIcon != null) return card.cardIcon;

            string key = card.name.Replace("Card_", "").ToLowerInvariant();
            Sprite sp = Resources.Load<Sprite>($"CardIcons/{key}");
            if (sp != null) return sp;

            Texture2D tex = Resources.Load<Texture2D>($"CardIcons/{key}");
            if (tex != null)
            {
                return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return null;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsInteractionAllowed() || isDragging) return;
            transform.localScale = Vector3.one * 1.08f;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (isNextCardPreview || isDragging) return;
            if (!isSelected) transform.localScale = Vector3.one;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsInteractionAllowed() || isDragging) return;
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("ui_click");
            }

            if (isSelected) Deselect();
            else Select();
        }

        private void Select()
        {
            if (SelectedCard != null && SelectedCard != this)
            {
                SelectedCard.Deselect();
            }

            isSelected = true;
            SelectedCard = this;
            if (cardOutline != null) cardOutline.enabled = true;
            transform.localScale = Vector3.one * 1.12f;

            if (currentCard != null && DeploymentIndicator.Instance != null)
            {
                bool showZones = currentCard.cardType == CardType.Unit;
                bool allowPocket = showZones && (currentCard.unitData == null || !currentCard.unitData.isBuilding);
                DeploymentIndicator.Instance.ShowTerritoryOnly(showZones, allowPocket);
            }

            if (BattleHUD.Instance != null)
            {
                BattleHUD.Instance.SyncArenaClickCatcherState();
            }
        }

        public void Deselect()
        {
            isSelected = false;
            if (SelectedCard == this) SelectedCard = null;
            if (cardOutline != null) cardOutline.enabled = false;
            transform.localScale = Vector3.one;

            if (DeploymentIndicator.Instance != null)
            {
                DeploymentIndicator.Instance.Hide();
            }

            if (BattleHUD.Instance != null)
            {
                BattleHUD.Instance.SyncArenaClickCatcherState();
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!IsInteractionAllowed()) return;
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;

            if (SelectedCard != null && SelectedCard != this)
            {
                SelectedCard.Deselect();
            }

            isDragging = true;
            dragPointerAnchoredPos = rectTransform.anchoredPosition;
            canvasGroup.alpha = 0.72f;
            canvasGroup.blocksRaycasts = false;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("ui_click");
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isDragging || !IsInteractionAllowed())
            {
                if (isDragging) CancelInteraction();
                return;
            }

            if (canvas != null)
            {
                dragPointerAnchoredPos += eventData.delta / canvas.scaleFactor;
            }

            bool isOverArena = (BattleHUD.Instance != null)
                ? BattleHUD.Instance.IsScreenPointOverArena(eventData.position)
                : (eventData.position.y > Screen.height * 0.22f);
            if (isOverArena)
            {
                // Зменшуємо картку над полем бою, щоб не закривати зону висадки
                transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * 0.42f, Time.deltaTime * 18f);
                canvasGroup.alpha = 0.58f;
                rectTransform.anchoredPosition = dragPointerAnchoredPos + new Vector2(0f, -76f);
            }
            else
            {
                transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * 0.92f, Time.deltaTime * 18f);
                canvasGroup.alpha = 0.85f;
                rectTransform.anchoredPosition = dragPointerAnchoredPos;
            }

            if (Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(eventData.position);
                Plane groundPlane = new Plane(Vector3.up, Vector3.zero);

                if (groundPlane.Raycast(ray, out float enter))
                {
                    Vector3 worldPoint = ray.GetPoint(enter);
                    bool isValid = DeckManager.Instance != null && DeckManager.Instance.CanDeployAt(currentCard, worldPoint);
                    float radius = (currentCard.cardType == CardType.Spell) ? currentCard.spellRadius : 1.2f;
                    bool showZones = currentCard.cardType == CardType.Unit;
                    bool allowPocket = showZones && (currentCard.unitData == null || !currentCard.unitData.isBuilding);

                    if (DeploymentIndicator.Instance != null)
                    {
                        if (isOverArena)
                            DeploymentIndicator.Instance.Show(worldPoint, radius, isValid, showZones, allowPocket);
                        else if (isSelected)
                            DeploymentIndicator.Instance.ShowTerritoryOnly(showZones, allowPocket);
                        else
                            DeploymentIndicator.Instance.Hide();
                    }
                }
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!isDragging) return;
            isDragging = false;

            canvasGroup.alpha = 1.0f;
            canvasGroup.blocksRaycasts = true;
            rectTransform.anchoredPosition = originalAnchoredPosition;

            if (!IsInteractionAllowed())
            {
                CancelInteraction();
                return;
            }

            bool isOverArena = (BattleHUD.Instance != null)
                ? BattleHUD.Instance.IsScreenPointOverArena(eventData.position)
                : (eventData.position.y > Screen.height * 0.20f);

            if (!isOverArena)
            {
                // На тачпаді короткий клік часто має мікрозсув >10px і переходить у Drag замість Click
                float dragPixels = Vector2.Distance(eventData.pressPosition, eventData.position);
                if (dragPixels < 65f)
                {
                    if (isSelected) Deselect();
                    else Select();
                    return;
                }

                transform.localScale = isSelected ? (Vector3.one * 1.12f) : Vector3.one;
                if (!isSelected && DeploymentIndicator.Instance != null)
                {
                    DeploymentIndicator.Instance.Hide();
                }
                return;
            }

            if (DeploymentIndicator.Instance != null)
            {
                DeploymentIndicator.Instance.Hide();
            }

            if (Camera.main != null && currentCard != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(eventData.position);
                Plane groundPlane = new Plane(Vector3.up, Vector3.zero);

                if (groundPlane.Raycast(ray, out float enter))
                {
                    Vector3 worldPoint = ray.GetPoint(enter);
                    if (DeckManager.Instance != null && DeckManager.Instance.TryPlayCard(slotIndex, worldPoint))
                    {
                        Deselect();
                        return;
                    }
                }
            }

            transform.localScale = isSelected ? (Vector3.one * 1.12f) : Vector3.one;
            if (isSelected && currentCard != null && DeploymentIndicator.Instance != null)
            {
                bool showZones = currentCard.cardType == CardType.Unit;
                bool allowPocket = showZones && (currentCard.unitData == null || !currentCard.unitData.isBuilding);
                DeploymentIndicator.Instance.ShowTerritoryOnly(showZones, allowPocket);
            }
        }
    }
}
