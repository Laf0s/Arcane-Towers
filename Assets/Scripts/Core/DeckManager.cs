using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Менеджер колоди гравця: працює через абстракції IManaProvider та IBattleStateProvider (SOLID: SRP / DIP)
    public class DeckManager : MonoBehaviour
    {
        public static DeckManager Instance { get; private set; }

        [Header("Колода карт")]
        [SerializeField] private List<CardData> allCards = new List<CardData>();

        [Header("Шляхи ліній")]
        public WaypointPath playerLeftPath;
        public WaypointPath playerRightPath;

        public const int HAND_SIZE = 4;
        private readonly CardDeckBuffer deckBuffer = new CardDeckBuffer(HAND_SIZE);

        private IManaProvider manaProvider;
        private IBattleStateProvider battleStateProvider;

        public event Action<int, CardData, CardData> OnHandCardReplaced;
        public event Action OnDeckInitialized;

        public IReadOnlyList<CardData> AllCards => allCards;
        public IReadOnlyList<CardData> CurrentHand => deckBuffer.CurrentHand;
        public CardData NextCard => deckBuffer.NextCard;

        private IManaProvider ActiveMana => manaProvider ?? ManaSystem.Instance;
        private IBattleStateProvider ActiveBattleState => battleStateProvider ?? GameManager.Instance;

        public void ConfigureDependencies(IManaProvider customMana, IBattleStateProvider customBattleState)
        {
            manaProvider = customMana;
            battleStateProvider = customBattleState;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (playerLeftPath == null) playerLeftPath = GameObject.Find("Path_Player_Left")?.GetComponent<WaypointPath>();
            if (playerRightPath == null) playerRightPath = GameObject.Find("Path_Player_Right")?.GetComponent<WaypointPath>();
            InitializeDeck();
        }

        public void InitializeDeck()
        {
            deckBuffer.Initialize(allCards, shuffle: true);
            OnDeckInitialized?.Invoke();
        }

        public bool CanDeployAt(CardData card, Vector3 worldPos)
        {
            return DeploymentValidator.CanDeployPlayerCardAt(card, worldPos, ActiveBattleState);
        }

        public static bool IsBlockedByTowerOrBuilding(Vector3 worldPos, bool isBuildingCard)
        {
            return DeploymentValidator.IsBlockedByTowerOrBuilding(worldPos, isBuildingCard);
        }

        public static Vector3 PushOutOfObstacles(Vector3 pos, bool isFlying = false)
        {
            return DeploymentValidator.PushOutOfObstacles(pos, isFlying);
        }

        public bool TryPlayCard(int handIndex, Vector3 targetWorldPos)
        {
            IBattleStateProvider state = ActiveBattleState;
            if (state != null && !state.IsBattleActive) return false;
            if (Time.timeScale <= 0.01f) return false;

            CardData card = deckBuffer.GetCardInSlot(handIndex);
            if (card == null || !CanDeployAt(card, targetWorldPos)) return false;

            IManaProvider mana = ActiveMana;
            if (mana != null && !mana.TrySpendMana(card.manaCost))
            {
                return false;
            }

            bool spawned = false;
            if (card.cardType == CardType.Unit)
            {
                LaneType lane = (targetWorldPos.x < 0f) ? LaneType.Left : LaneType.Right;
                WaypointPath path = (lane == LaneType.Left) ? playerLeftPath : playerRightPath;
                spawned = BattleSpawnService.SpawnUnitSquad(card, Team.Player, lane, targetWorldPos, path);
            }
            else if (card.cardType == CardType.Spell)
            {
                spawned = BattleSpawnService.CastSpell(card, Team.Player, targetWorldPos);
            }

            if (!spawned)
            {
                mana?.AddMana(card.manaCost);
                return false;
            }

            CardData newCard = deckBuffer.RotateSlot(handIndex);
            OnHandCardReplaced?.Invoke(handIndex, newCard, NextCard);
            return true;
        }

        public void SetCards(List<CardData> cards)
        {
            allCards = (cards != null) ? new List<CardData>(cards) : new List<CardData>();
            InitializeDeck();
        }
    }
}
