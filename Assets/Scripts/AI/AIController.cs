using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Тактичний контролер ШІ: працює через CardDeckBuffer, BattleRegistry, ArenaLayout та BattleSpawnService (SOLID: SRP / DRY)
    public class AIController : MonoBehaviour
    {
        [Header("Параметри прийняття рішень ШІ")]
        [Range(0.4f, 6.0f)]
        [SerializeField] private float thinkInterval = 2.0f;
        [Range(1.0f, 9.0f)]
        [SerializeField] private float minOffenseMana = 4.0f;
        [Range(4.0f, 15.0f)]
        [SerializeField] private float towerThreatRadius = 9.0f;

        [Header("Колода ШІ")]
        [SerializeField] private List<CardData> aiDeck = new List<CardData>();

        [Header("Енергія ШІ")]
        [SerializeField] private float startingEnergy = 5.0f;
        [SerializeField] private float currentEnergy = 5.0f;
        [SerializeField] private float maxEnergy = 10.0f;
        [SerializeField] private float baseRegenRate = 0.5f;
        [SerializeField] private float doubleRegenRate = 1.0f;
        [SerializeField] private bool isDoubleEnergy = false;

        [Header("Шляхи ШІ")]
        public WaypointPath enemyLeftPath;
        public WaypointPath enemyRightPath;

        public IReadOnlyList<CardData> AIDeck => aiDeck;
        public float CurrentEnergy => currentEnergy;
        public float MaxEnergy => maxEnergy;

        private readonly CardDeckBuffer deckBuffer = new CardDeckBuffer(DeckManager.HAND_SIZE);
        private readonly Collider[] aiScanBuffer = new Collider[128];
        private float thinkTimer;

        private Tower playerLeft;
        private Tower playerRight;

        private void Awake()
        {
            currentEnergy = Mathf.Clamp(startingEnergy, 0f, maxEnergy);
        }

        private void Start()
        {
            if (enemyLeftPath == null) enemyLeftPath = GameObject.Find("Path_Enemy_Left")?.GetComponent<WaypointPath>();
            if (enemyRightPath == null) enemyRightPath = GameObject.Find("Path_Enemy_Right")?.GetComponent<WaypointPath>();
            playerLeft = GameObject.Find("Tower_Princess_Left_Player")?.GetComponent<Tower>();
            playerRight = GameObject.Find("Tower_Princess_Right_Player")?.GetComponent<Tower>();

            InitializeAIDeck();
        }

        public void InitializeAIDeck()
        {
            List<CardData> source = new List<CardData>();
            if (aiDeck != null)
            {
                for (int i = 0; i < aiDeck.Count; i++)
                {
                    if (aiDeck[i] != null) source.Add(aiDeck[i]);
                }
            }

            if (source.Count == 0 && DeckManager.Instance != null && DeckManager.Instance.AllCards != null)
            {
                for (int i = 0; i < DeckManager.Instance.AllCards.Count; i++)
                {
                    if (DeckManager.Instance.AllCards[i] != null) source.Add(DeckManager.Instance.AllCards[i]);
                }
            }

            if (source.Count == 0)
            {
                var loaded = Resources.LoadAll<CardData>("Cards");
                if (loaded == null || loaded.Length == 0) loaded = Resources.FindObjectsOfTypeAll<CardData>();
                if (loaded != null)
                {
                    for (int i = 0; i < loaded.Length; i++)
                    {
                        if (loaded[i] != null) source.Add(loaded[i]);
                    }
                }
            }

            if (source.Count == 0)
            {
                Debug.LogWarning("[AIController] Колода ШІ порожня — додайте CardData у список aiDeck.");
                deckBuffer.Initialize(null, warnIfUndersized: false);
                return;
            }

            deckBuffer.Initialize(source, shuffle: true);
        }

        public void SetDifficulty(int difficultyIndex)
        {
            switch (difficultyIndex)
            {
                case 0:
                    thinkInterval = 2.6f;
                    minOffenseMana = 4.5f;
                    baseRegenRate = 0.44f;
                    doubleRegenRate = 0.88f;
                    break;
                case 2:
                    thinkInterval = 1.25f;
                    minOffenseMana = 3.5f;
                    baseRegenRate = 0.58f;
                    doubleRegenRate = 1.15f;
                    break;
                default:
                    thinkInterval = 1.9f;
                    minOffenseMana = 4.0f;
                    baseRegenRate = 0.50f;
                    doubleRegenRate = 1.00f;
                    break;
            }
        }

        private void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            RegenEnergy();

            thinkTimer += Time.deltaTime;
            if (thinkTimer >= thinkInterval)
            {
                thinkTimer = 0f;
                MakeDecision();
            }
        }

        private void RegenEnergy()
        {
            isDoubleEnergy = (GameManager.Instance != null && GameManager.Instance.IsDoubleEnergy);
            float rate = isDoubleEnergy ? doubleRegenRate : baseRegenRate;

            if (currentEnergy < maxEnergy)
            {
                currentEnergy = Mathf.Min(maxEnergy, currentEnergy + rate * Time.deltaTime);
            }
        }

        private void MakeDecision()
        {
            IReadOnlyList<CardData> handCards = deckBuffer.CurrentHand;
            if (handCards == null || handCards.Count == 0) return;

            int leftThreats = CountPlayerUnitsNear(ArenaLayout.EnemyLeftPrincessPos, towerThreatRadius);
            int rightThreats = CountPlayerUnitsNear(ArenaLayout.EnemyRightPrincessPos, towerThreatRadius);
            int kingThreats = CountPlayerUnitsNear(ArenaLayout.EnemyKingPos, towerThreatRadius);

            int fireballIndex = FindHandCardIndex(CardType.Spell, SpellType.Damage);
            if (fireballIndex != -1 && CanAfford(handCards[fireballIndex]))
            {
                if (kingThreats >= 2)
                {
                    PlayAICard(fireballIndex, FindClusterCenter(ArenaLayout.EnemyKingPos, towerThreatRadius), LaneType.Left);
                    return;
                }
                if (leftThreats >= 2)
                {
                    PlayAICard(fireballIndex, FindClusterCenter(ArenaLayout.EnemyLeftPrincessPos, towerThreatRadius), LaneType.Left);
                    return;
                }
                if (rightThreats >= 2)
                {
                    PlayAICard(fireballIndex, FindClusterCenter(ArenaLayout.EnemyRightPrincessPos, towerThreatRadius), LaneType.Right);
                    return;
                }
            }

            if (leftThreats > 0 || rightThreats > 0 || kingThreats > 0)
            {
                LaneType defLane = (leftThreats >= rightThreats) ? LaneType.Left : LaneType.Right;
                int defCardIndex = ChooseBestDefenseCard();
                if (defCardIndex != -1 && CanAfford(handCards[defCardIndex]))
                {
                    PlayAICard(defCardIndex, GetDefensiveSpawnPosition(defLane), defLane);
                    return;
                }
            }

            int healIndex = FindHandCardIndex(CardType.Spell, SpellType.Heal);
            if (healIndex != -1 && CanAfford(handCards[healIndex]))
            {
                if (FindWoundedAllyCluster(out Vector3 healTarget))
                {
                    PlayAICard(healIndex, healTarget, LaneType.Left);
                    return;
                }
            }

            float threshold = isDoubleEnergy ? 4.0f : minOffenseMana;
            if (currentEnergy >= threshold)
            {
                LaneType targetLane = ChooseTargetLane();
                int offCardIndex = ChooseBestOffensiveCard();
                if (offCardIndex != -1 && CanAfford(handCards[offCardIndex]))
                {
                    PlayAICard(offCardIndex, GetOffensiveSpawnPosition(targetLane), targetLane);
                }
            }
        }

        private bool CanAfford(CardData card)
        {
            return DeploymentValidator.IsCardConfigured(card, Team.Enemy) && currentEnergy >= card.manaCost;
        }

        private static bool HasActiveEnemyDefensiveBuilding()
        {
            IReadOnlyList<Unit> units = BattleRegistry.Units;
            for (int i = 0; i < units.Count; i++)
            {
                Unit u = units[i];
                if (u != null && u.team == Team.Enemy && u.Health != null && !u.Health.IsDead && u.Health.isBuilding)
                {
                    return true;
                }
            }
            return false;
        }

        private int ChooseBestDefenseCard()
        {
            IReadOnlyList<CardData> handCards = deckBuffer.CurrentHand;
            bool buildingAlreadyActive = HasActiveEnemyDefensiveBuilding();

            for (int i = 0; i < handCards.Count; i++)
            {
                var c = handCards[i];
                if (c == null || c.cardType != CardType.Unit || c.unitData == null || !CanAfford(c)) continue;
                if (c.unitData.isBuilding && buildingAlreadyActive) continue;
                if (c.unitData.isRanged) return i;
            }
            for (int i = 0; i < handCards.Count; i++)
            {
                var c = handCards[i];
                if (c == null || c.cardType != CardType.Unit || c.unitData == null || !CanAfford(c)) continue;
                if (c.unitData.isBuilding && buildingAlreadyActive) continue;
                if (c.unitData.targetType != UnitTargetType.BuildingsOnly) return i;
            }
            for (int i = 0; i < handCards.Count; i++)
            {
                var c = handCards[i];
                if (c == null || c.cardType != CardType.Unit || !CanAfford(c)) continue;
                if (c.unitData != null && c.unitData.isBuilding && buildingAlreadyActive) continue;
                return i;
            }
            return -1;
        }

        private int ChooseBestOffensiveCard()
        {
            IReadOnlyList<CardData> handCards = deckBuffer.CurrentHand;
            for (int i = 0; i < handCards.Count; i++)
            {
                var c = handCards[i];
                if (c != null && c.cardType == CardType.Unit && c.unitData != null &&
                    c.unitData.targetType == UnitTargetType.BuildingsOnly &&
                    CanAfford(c) && (currentEnergy >= 6.0f || isDoubleEnergy))
                {
                    return i;
                }
            }

            for (int i = 0; i < handCards.Count; i++)
            {
                var c = handCards[i];
                if (c != null && c.cardType == CardType.Unit && (c.unitData == null || !c.unitData.isBuilding) && CanAfford(c))
                    return i;
            }
            return -1;
        }

        private LaneType ChooseTargetLane()
        {
            float leftHp = (playerLeft != null && playerLeft.TryGetComponent<Health>(out var lh)) ? lh.CurrentHealth : 0f;
            float rightHp = (playerRight != null && playerRight.TryGetComponent<Health>(out var rh)) ? rh.CurrentHealth : 0f;

            if (leftHp <= 0f && rightHp > 0f) return LaneType.Right;
            if (rightHp <= 0f && leftHp > 0f) return LaneType.Left;
            return (leftHp <= rightHp) ? LaneType.Left : LaneType.Right;
        }

        private static Vector3 GetOffensiveSpawnPosition(LaneType lane)
        {
            return new Vector3(ArenaLayout.GetLaneX(lane), 0f, Random.Range(3.2f, 5.2f));
        }

        private static Vector3 GetDefensiveSpawnPosition(LaneType lane)
        {
            return new Vector3(ArenaLayout.GetLaneX(lane), 0f, Random.Range(6.2f, 7.8f));
        }

        private static bool TryFindEnemyBuildingSpot(LaneType lane, out Vector3 buildingPos)
        {
            float sideSign = (lane == LaneType.Left) ? -1f : 1f;
            Vector3[] candidates = {
                new Vector3(sideSign * 1.6f, 0f, 5.6f),
                new Vector3(0f, 0f, 6.2f),
                new Vector3(sideSign * 2.5f, 0f, 6.4f)
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (!DeploymentValidator.IsBlockedByTowerOrBuilding(candidates[i], isBuildingCard: true))
                {
                    buildingPos = candidates[i];
                    return true;
                }
            }

            buildingPos = Vector3.zero;
            return false;
        }

        private void PlayAICard(int handIndex, Vector3 targetPos, LaneType lane)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            CardData card = deckBuffer.GetCardInSlot(handIndex);
            if (card == null) return;

            if (!DeploymentValidator.IsCardConfigured(card, Team.Enemy))
            {
                deckBuffer.RotateSlot(handIndex);
                return;
            }

            if (currentEnergy < card.manaCost) return;

            bool spawned = false;
            if (card.cardType == CardType.Unit)
            {
                Vector3 spawnPos = targetPos;
                if (card.unitData.isBuilding && !TryFindEnemyBuildingSpot(lane, out spawnPos))
                {
                    return;
                }

                WaypointPath path = (lane == LaneType.Left) ? enemyLeftPath : enemyRightPath;
                spawned = BattleSpawnService.SpawnUnitSquad(card, Team.Enemy, lane, spawnPos, path);
            }
            else if (card.cardType == CardType.Spell)
            {
                spawned = BattleSpawnService.CastSpell(card, Team.Enemy, targetPos);
            }

            if (spawned)
            {
                currentEnergy -= card.manaCost;
                deckBuffer.RotateSlot(handIndex);
            }
        }

        private int CountPlayerUnitsNear(Vector3 center, float radius)
        {
            int hitCount = Physics.OverlapSphereNonAlloc(center, radius, aiScanBuffer);
            HashSet<Health> counted = new HashSet<Health>();
            for (int i = 0; i < hitCount; i++)
            {
                Collider h = aiScanBuffer[i];
                if (h == null) continue;
                var health = h.GetComponentInParent<Health>();
                if (health != null && health.team == Team.Player && !health.isBuilding && !health.IsDead)
                {
                    counted.Add(health);
                }
            }
            return counted.Count;
        }

        private Vector3 FindClusterCenter(Vector3 center, float radius)
        {
            int hitCount = Physics.OverlapSphereNonAlloc(center, radius, aiScanBuffer);
            HashSet<Health> counted = new HashSet<Health>();
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < hitCount; i++)
            {
                Collider h = aiScanBuffer[i];
                if (h == null) continue;
                var health = h.GetComponentInParent<Health>();
                if (health != null && health.team == Team.Player && !health.isBuilding && !health.IsDead && counted.Add(health))
                {
                    sum += health.transform.position;
                }
            }
            return (counted.Count > 0) ? (sum / counted.Count) : center;
        }

        private static bool FindWoundedAllyCluster(out Vector3 target)
        {
            target = Vector3.zero;
            IReadOnlyList<Unit> units = BattleRegistry.Units;
            for (int i = 0; i < units.Count; i++)
            {
                Unit u = units[i];
                if (u != null && u.team == Team.Enemy && u.Health != null && !u.Health.IsDead &&
                    !u.Health.isBuilding && (u.data == null || !u.data.isBuilding))
                {
                    if (u.Health.CurrentHealth < u.Health.MaxHealth * 0.7f)
                    {
                        target = u.transform.position;
                        return true;
                    }
                }
            }
            return false;
        }

        private int FindHandCardIndex(CardType type, SpellType spellType)
        {
            IReadOnlyList<CardData> handCards = deckBuffer.CurrentHand;
            for (int i = 0; i < handCards.Count; i++)
            {
                if (handCards[i] != null && handCards[i].cardType == type && handCards[i].spellType == spellType)
                    return i;
            }
            return -1;
        }
    }
}
