using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    [RequireComponent(typeof(UnitMovement))]
    [RequireComponent(typeof(Health))]
    public class UnitCombat : MonoBehaviour
    {
        [Header("Параметри атаки")]
        public float detectionRadius = 7.5f;
        public float attackRange = 1.8f;
        public float attackDamage = 45f;
        public float attackInterval = 1.2f;
        public UnitTargetType targetType = UnitTargetType.GroundOnly;
        public float splashRadius = 0f;
        public bool isStationaryBuilding = false;

        [Header("Дистанційна атака")]
        public bool isRanged = false;
        public GameObject projectilePrefab;
        public Transform shotPoint;

        private float attackTimer;
        private float retargetTimer;
        private bool isEngagedInRange;
        private Health currentTarget;
        private UnitMovement movement;
        private Health myHealth;
        private readonly Collider[] hitBuffer = new Collider[40];

        public Health CurrentTarget => currentTarget;

        private void Awake()
        {
            movement = GetComponent<UnitMovement>();
            myHealth = GetComponent<Health>();
        }

        private void Start()
        {
            if (shotPoint == null) shotPoint = transform;
        }

        public void Setup(UnitData data, Team team)
        {
            if (data == null) return;

            detectionRadius = data.detectionRadius > 0 ? data.detectionRadius : 7.5f;
            attackRange = data.attackRange > 0 ? data.attackRange : 1.8f;
            attackDamage = data.attackDamage;
            attackInterval = data.attackInterval;
            targetType = data.targetType;
            splashRadius = data.splashRadius;
            isStationaryBuilding = data.isBuilding;
            isRanged = data.isRanged;
            projectilePrefab = data.projectilePrefab;

            if (myHealth == null) myHealth = GetComponent<Health>();
            if (myHealth != null) myHealth.team = team;
        }

        private void Update()
        {
            if (myHealth != null && myHealth.IsDead) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive)
            {
                if (movement != null) movement.Stop();
                return;
            }

            attackTimer += Time.deltaTime;
            retargetTimer += Time.deltaTime;

            // Періодичний перегляд ближчої цілі
            if (retargetTimer >= 0.35f)
            {
                retargetTimer = 0f;
                FindTarget();
            }

            if (currentTarget == null || currentTarget.IsDead || !currentTarget.gameObject.activeInHierarchy ||
                (myHealth != null && currentTarget.team == myHealth.team))
            {
                currentTarget = null;
                isEngagedInRange = false;
                FindTarget();

                if (currentTarget == null)
                {
                    if (!isStationaryBuilding && movement != null) movement.Resume();
                    return;
                }
            }

            Vector3 targetPos = currentTarget.transform.position;
            float flatDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(targetPos.x, targetPos.z));

            // Врахування фізичного радіуса споруди або цілі
            float effectiveRange = attackRange;
            if (movement != null && movement.CollisionRadius > 0.35f)
            {
                effectiveRange += (movement.CollisionRadius - 0.32f);
            }

            if (currentTarget.isBuilding)
            {
                Tower t = currentTarget.GetComponent<Tower>();
                if (t != null) effectiveRange += t.isKingTower ? 1.65f : 1.25f;
                else effectiveRange += 0.95f;
            }
            else if (!isRanged)
            {
                effectiveRange += 0.55f;
            }

            float stopThreshold = isEngagedInRange ? (effectiveRange + 0.30f) : effectiveRange;

            if (flatDist <= stopThreshold)
            {
                isEngagedInRange = true;
                if (movement != null) movement.Stop();

                Vector3 dir = (targetPos - transform.position).normalized;
                dir.y = 0;
                if (dir.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 12f);
                }

                if (attackTimer >= attackInterval)
                {
                    ExecuteAttack();
                    attackTimer = 0f;
                }
            }
            else
            {
                isEngagedInRange = false;
                if (isStationaryBuilding)
                {
                    if (movement != null) movement.Stop();
                }
                else if (movement != null)
                {
                    movement.Chase(targetPos);
                }
            }
        }

        private void FindTarget()
        {
            if (myHealth == null) myHealth = GetComponent<Health>();

            int count = Physics.OverlapSphereNonAlloc(transform.position, detectionRadius, hitBuffer);
            float minScore = float.MaxValue;
            Health best = null;
            Vector2 myFlat = new Vector2(transform.position.x, transform.position.z);

            for (int i = 0; i < count; i++)
            {
                Collider col = hitBuffer[i];
                if (col == null) continue;

                Health candidate = col.GetComponentInParent<Health>();
                if (candidate == null || candidate.IsDead || !candidate.gameObject.activeInHierarchy) continue;
                if (myHealth != null && candidate.team == myHealth.team) continue;
                if (!gameObject.CompareTag("Untagged") &&
                    (col.CompareTag(gameObject.tag) || col.transform.root.CompareTag(gameObject.tag)))
                {
                    continue;
                }

                if (targetType == UnitTargetType.BuildingsOnly && !candidate.isBuilding) continue;
                if (targetType == UnitTargetType.GroundOnly && candidate.isFlying) continue;

                Vector2 candFlat = new Vector2(candidate.transform.position.x, candidate.transform.position.z);
                float score = Vector2.Distance(myFlat, candFlat);

                // Пріоритет на захисні споруди для облогових юнітів
                if (targetType == UnitTargetType.BuildingsOnly && candidate.isBuilding && candidate.GetComponent<Tower>() == null)
                {
                    score -= 1.2f;
                }

                if (score < minScore)
                {
                    minScore = score;
                    best = candidate;
                }
            }

            currentTarget = best;
        }

        private void ExecuteAttack()
        {
            if (currentTarget == null) return;
            if (myHealth != null && currentTarget.team == myHealth.team)
            {
                currentTarget = null;
                return;
            }

            var anim = GetComponent<UnitAnimator>();
            if (anim != null) anim.TriggerAttack(attackInterval);

            if (AudioManager.Instance != null)
            {
                string soundKey;
                if (isStationaryBuilding) soundKey = "tower_shot";
                else if (movement != null && movement.isFlying) soundKey = "drone";
                else if (isRanged && splashRadius > 0.1f) soundKey = "mage";
                else if (isRanged) soundKey = "bow";
                else if (targetType == UnitTargetType.BuildingsOnly) soundKey = "golem";
                else soundKey = "sword";

                AudioManager.Instance.PlaySound(soundKey, transform.position);
            }

            Team myTeam = (myHealth != null) ? myHealth.team : Team.Player;

            if (isRanged && projectilePrefab != null)
            {
                Vector3 spawnPos = shotPoint != null ? shotPoint.position : transform.position + Vector3.up * 1.2f;
                GameObject projObj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
                Projectile proj = projObj.GetComponent<Projectile>();
                if (proj != null)
                {
                    proj.Initialize(currentTarget, attackDamage, myTeam, splashRadius);
                }
            }
            else
            {
                SpawnMeleeHitSpark(currentTarget.transform.position + Vector3.up * 0.9f, targetType == UnitTargetType.BuildingsOnly);
                if (splashRadius > 0.1f)
                {
                    Collider[] cols = Physics.OverlapSphere(currentTarget.transform.position, splashRadius);
                    HashSet<Health> hitSet = new HashSet<Health>();
                    foreach (var c in cols)
                    {
                        if (c == null) continue;
                        Health h = c.GetComponentInParent<Health>();
                        if (h != null && !h.IsDead && h.team != myTeam && !hitSet.Contains(h))
                        {
                            hitSet.Add(h);
                            h.TakeDamage(attackDamage, myTeam);
                        }
                    }
                }
                else
                {
                    currentTarget.TakeDamage(attackDamage, myTeam);
                }
            }
        }

        private void SpawnMeleeHitSpark(Vector3 pos, bool isHeavySlam)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (sh == null) return;

            Team myTeam = (myHealth != null) ? myHealth.team : Team.Player;
            Color col = isHeavySlam
                ? new Color(1.0f, 0.58f, 0.16f)
                : (myTeam == Team.Player ? new Color(0.55f, 0.92f, 1.0f) : new Color(1.0f, 0.52f, 0.25f));

            Material mat = new Material(sh);
            mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", col * 3.2f);
                mat.EnableKeyword("_EMISSION");
            }

            if (isHeavySlam)
            {
                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "GolemSlamWave";
                ring.transform.position = new Vector3(pos.x, 0.08f, pos.z);
                ring.transform.localScale = new Vector3(2.2f, 0.04f, 2.2f);
                Destroy(ring.GetComponent<Collider>());
                ring.GetComponent<Renderer>().material = mat;
                Destroy(ring, 0.18f);
            }
            else
            {
                GameObject slashArc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                slashArc.name = "WeaponSlashArc";
                slashArc.transform.position = transform.position + Vector3.up * 1.05f + transform.forward * 0.65f;
                slashArc.transform.rotation = transform.rotation * Quaternion.Euler(0f, 0f, 28f);
                slashArc.transform.localScale = new Vector3(1.15f, 0.025f, 0.55f);
                Destroy(slashArc.GetComponent<Collider>());
                slashArc.GetComponent<Renderer>().material = mat;
                Destroy(slashArc, 0.12f);

                GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                spark.name = "MeleeHitSpark";
                spark.transform.position = transform.position + Vector3.up * 1.05f + transform.forward * 0.85f;
                spark.transform.localScale = Vector3.one * 0.34f;
                Destroy(spark.GetComponent<Collider>());
                spark.GetComponent<Renderer>().material = mat;
                Destroy(spark, 0.12f);
            }
        }
    }
}
