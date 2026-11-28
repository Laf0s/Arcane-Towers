using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(UnitMovement))]
    [RequireComponent(typeof(UnitCombat))]
    public class Unit : MonoBehaviour
    {
        [Header("Дані юніта")]
        public UnitData data;
        public Team team = Team.Player;
        public LaneType lane = LaneType.Left;

        public Health Health { get; private set; }
        public UnitMovement Movement { get; private set; }
        public UnitCombat Combat { get; private set; }

        private float decayRatePerSec;

        private void Awake()
        {
            Health = GetComponent<Health>();
            Movement = GetComponent<UnitMovement>();
            Combat = GetComponent<UnitCombat>();
        }

        private void OnEnable()
        {
            BattleRegistry.RegisterUnit(this);
        }

        private void OnDisable()
        {
            BattleRegistry.UnregisterUnit(this);
        }

        public void Initialize(UnitData unitData, Team unitTeam, LaneType unitLane, List<Transform> waypoints)
        {
            if (unitData == null)
            {
                Debug.LogError($"[Unit] Спроба ініціалізувати {name} без UnitData — об'єкт знищено.");
                Destroy(gameObject);
                return;
            }

            data = unitData;
            team = unitTeam;
            lane = unitLane;

            bool isFlying = (data.movementType == UnitMovementType.Flying);
            bool isBld = data.isBuilding;
            float maxHp = data.maxHealth;
            float speed = isBld ? 0f : data.moveSpeed;

            decayRatePerSec = (isBld && data.buildingLifetime > 0.1f)
                ? (maxHp / data.buildingLifetime)
                : 0f;

            if (Health != null)
            {
                Health.Initialize(maxHp, team, building: isBld, flying: isFlying);
                Health.OnDeath -= OnBuildingUnitDestroyed;
                if (isBld) Health.OnDeath += OnBuildingUnitDestroyed;
            }

            if (Movement != null)
            {
                Movement.Setup(waypoints, team == Team.Player, speed, isFlying, lane);
                if (isBld) Movement.Stop();
            }

            if (Combat != null)
            {
                Combat.Setup(data, team);
            }

            StartCoroutine(SpawnRingPulseRoutine(unitTeam));
        }

        private void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            if (decayRatePerSec > 0f && Health != null && !Health.IsDead)
            {
                Health.DecayHealth(decayRatePerSec * Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            if (Health != null)
            {
                Health.OnDeath -= OnBuildingUnitDestroyed;
            }
        }

        private void OnBuildingUnitDestroyed(Health h)
        {
            TowerDestructionEffect.Spawn(transform.position, false, team, leavePermanentRubble: false);
        }

        private IEnumerator SpawnRingPulseRoutine(Team unitTeam)
        {
            Color col = (unitTeam == Team.Player) ? new Color(0.25f, 0.78f, 1.0f) : new Color(1.0f, 0.32f, 0.22f);
            Material mat = MaterialCache.GetLit(col, col * 2.2f, 0.3f);
            if (mat == null) yield break;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "SpawnDeployRing";
            ring.transform.position = new Vector3(transform.position.x, 0.05f, transform.position.z);
            ring.transform.localScale = new Vector3(0.2f, 0.02f, 0.2f);
            Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().sharedMaterial = mat;

            const float dur = 0.28f;
            float elapsed = 0f;
            while (elapsed < dur && ring != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float d = Mathf.Lerp(0.3f, 2.1f, t);
                ring.transform.localScale = new Vector3(d, 0.02f * (1f - t), d);
                yield return null;
            }
            if (ring != null) Destroy(ring);
        }
    }
}
