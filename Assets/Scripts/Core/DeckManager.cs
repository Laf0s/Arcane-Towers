using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    public class DeckManager : MonoBehaviour
    {
        public static DeckManager Instance { get; private set; }

        [Header("Колода карт")]
        [SerializeField] private List<CardData> allCards = new List<CardData>();

        [Header("Шляхи ліній")]
        public WaypointPath playerLeftPath;
        public WaypointPath playerRightPath;

        public const int HAND_SIZE = 4;
        private readonly List<CardData> currentHand = new List<CardData>();
        private readonly Queue<CardData> cardQueue = new Queue<CardData>();

        public event Action<int, CardData, CardData> OnHandCardReplaced;
        public event Action OnDeckInitialized;

        public IReadOnlyList<CardData> AllCards => allCards;
        public IReadOnlyList<CardData> CurrentHand => currentHand;
        public CardData NextCard => (cardQueue.Count > 0) ? cardQueue.Peek() : null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (playerLeftPath == null) playerLeftPath = GameObject.Find("Path_Player_Left")?.GetComponent<WaypointPath>();
            if (playerRightPath == null) playerRightPath = GameObject.Find("Path_Player_Right")?.GetComponent<WaypointPath>();
            InitializeDeck();
        }

        public void InitializeDeck()
        {
            if (allCards == null || allCards.Count == 0) return;

            // Перемішування стартової колоди
            List<CardData> shuffled = new List<CardData>(allCards);
            for (int i = 0; i < shuffled.Count; i++)
            {
                int r = UnityEngine.Random.Range(i, shuffled.Count);
                var temp = shuffled[i];
                shuffled[i] = shuffled[r];
                shuffled[r] = temp;
            }

            currentHand.Clear();
            cardQueue.Clear();

            for (int i = 0; i < Mathf.Min(HAND_SIZE, shuffled.Count); i++)
            {
                currentHand.Add(shuffled[i]);
            }

            for (int i = HAND_SIZE; i < shuffled.Count; i++)
            {
                cardQueue.Enqueue(shuffled[i]);
            }

            OnDeckInitialized?.Invoke();
        }

        public bool CanDeployAt(CardData card, Vector3 worldPos)
        {
            if (card == null) return false;

            // Межі ігрового поля
            if (Mathf.Abs(worldPos.x) > 7.9f || Mathf.Abs(worldPos.z) > 14.0f)
            {
                return false;
            }

            if (card.cardType == CardType.Spell)
            {
                return true;
            }

            bool isFlyingUnit = (card.unitData != null && card.unitData.movementType == UnitMovementType.Flying);
            bool isDefensiveBuilding = (card.unitData != null && card.unitData.isBuilding);

            if (IsBlockedByTowerOrBuilding(worldPos, isDefensiveBuilding))
            {
                return false;
            }

            // Захисні споруди ставляться лише на власній половині
            if (isDefensiveBuilding)
            {
                return worldPos.z <= -2.1f && worldPos.z >= -11.5f;
            }

            // Заборона висадки наземних військ у воду поза мостами
            if (!isFlyingUnit && Mathf.Abs(worldPos.z) < 1.85f)
            {
                bool onLeftBridge = Mathf.Abs(worldPos.x - (-4.8f)) <= 0.88f;
                bool onRightBridge = Mathf.Abs(worldPos.x - 4.8f) <= 0.88f;
                if (!onLeftBridge && !onRightBridge) return false;
            }

            if (worldPos.z <= -1.85f || (isFlyingUnit && worldPos.z <= 0.0f))
            {
                return true;
            }

            // Розширення зони висадки після знищення бічної вежі ворога
            if (GameManager.Instance != null && worldPos.z >= 1.85f && worldPos.z <= 5.5f)
            {
                if (worldPos.x <= 0.25f && GameManager.Instance.IsEnemyLeftTowerDestroyed) return true;
                if (worldPos.x >= -0.25f && GameManager.Instance.IsEnemyRightTowerDestroyed) return true;
            }

            return false;
        }

        public static bool IsBlockedByTowerOrBuilding(Vector3 worldPos, bool isBuildingCard)
        {
            Vector2 pt = new Vector2(worldPos.x, worldPos.z);

            Tower[] towers = FindObjectsByType<Tower>();
            foreach (var t in towers)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (t.TryGetComponent<Health>(out var h) && h.IsDead) continue;

                float minClearance = t.isKingTower
                    ? (isBuildingCard ? 2.55f : 2.05f)
                    : (isBuildingCard ? 2.15f : 1.65f);

                Vector2 tPos = new Vector2(t.transform.position.x, t.transform.position.z);
                if (Vector2.Distance(pt, tPos) < minClearance) return true;
            }

            Unit[] units = FindObjectsByType<Unit>();
            foreach (var u in units)
            {
                if (u == null || !u.gameObject.activeInHierarchy || u.Health == null || u.Health.IsDead) continue;
                if (!u.Health.isBuilding) continue;

                float minClearance = isBuildingCard ? 1.75f : 1.15f;
                Vector2 uPos = new Vector2(u.transform.position.x, u.transform.position.z);
                if (Vector2.Distance(pt, uPos) < minClearance) return true;
            }

            return false;
        }

        public static Vector3 PushOutOfObstacles(Vector3 pos)
        {
            Vector2 pt = new Vector2(pos.x, pos.z);
            Tower[] towers = FindObjectsByType<Tower>();
            foreach (var t in towers)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (t.TryGetComponent<Health>(out var h) && h.IsDead) continue;

                float minR = t.isKingTower ? 2.10f : 1.70f;
                Vector2 tPos = new Vector2(t.transform.position.x, t.transform.position.z);
                Vector2 diff = pt - tPos;
                float dist = diff.magnitude;
                if (dist < minR)
                {
                    Vector2 dir = (dist > 0.01f) ? (diff / dist) : Vector2.up;
                    pt = tPos + dir * minR;
                }
            }
            return new Vector3(Mathf.Clamp(pt.x, -7.5f, 7.5f), pos.y, Mathf.Clamp(pt.y, -13.8f, 13.8f));
        }

        public bool TryPlayCard(int handIndex, Vector3 targetWorldPos)
        {
            if (handIndex < 0 || handIndex >= currentHand.Count) return false;
            CardData card = currentHand[handIndex];
            if (card == null || !CanDeployAt(card, targetWorldPos)) return false;

            if (ManaSystem.Instance != null && !ManaSystem.Instance.TrySpendMana(card.manaCost))
            {
                return false;
            }

            if (card.cardType == CardType.Unit) SpawnUnit(card, targetWorldPos);
            else if (card.cardType == CardType.Spell) CastSpell(card, targetWorldPos);

            // Ротація карти в чергу
            CardData playedCard = currentHand[handIndex];
            CardData newCard = cardQueue.Dequeue();
            currentHand[handIndex] = newCard;
            cardQueue.Enqueue(playedCard);

            OnHandCardReplaced?.Invoke(handIndex, newCard, NextCard);
            return true;
        }

        private void SpawnUnit(CardData card, Vector3 worldPos)
        {
            if (card.unitPrefab == null) return;

            LaneType lane = (worldPos.x < 0) ? LaneType.Left : LaneType.Right;
            WaypointPath path = (lane == LaneType.Left) ? playerLeftPath : playerRightPath;

            int count = Mathf.Max(1, card.spawnCount);
            for (int i = 0; i < count; i++)
            {
                float xOffset = (count > 1) ? ((i - (count - 1) * 0.5f) * 1.15f) : 0f;
                Vector3 spawnPos = new Vector3(Mathf.Clamp(worldPos.x + xOffset, -7.5f, 7.5f), 0f, worldPos.z);
                spawnPos = PushOutOfObstacles(spawnPos);

                GameObject unitObj = Instantiate(card.unitPrefab, spawnPos, Quaternion.identity);
                unitObj.tag = "Player";
                foreach (var t in unitObj.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.tag = "Player";
                }

                Unit unit = unitObj.GetComponent<Unit>();
                if (unit == null) unit = unitObj.AddComponent<Unit>();

                var waypoints = (path != null) ? path.waypoints : new List<Transform>();
                unit.Initialize(card.unitData, Team.Player, lane, waypoints);
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("spawn", worldPos);
            }
        }

        private void CastSpell(CardData card, Vector3 targetPos)
        {
            if (card.spellVfxPrefab == null) return;

            Vector3 castPos = new Vector3(targetPos.x, 0.1f, targetPos.z);
            GameObject vfx = Instantiate(card.spellVfxPrefab, castPos, Quaternion.identity);
            SpellEffect spell = vfx.GetComponent<SpellEffect>();
            if (spell != null)
            {
                spell.Cast(castPos, Team.Player, card.spellType, card.spellRadius, card.spellValue);
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("spell", castPos);
            }
        }

        public void SetCards(List<CardData> cards)
        {
            allCards = new List<CardData>(cards);
            InitializeDeck();
        }
    }
}
