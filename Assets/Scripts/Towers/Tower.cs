using System.Collections;
using UnityEngine;

namespace ArcaneTowers
{
    // Бойова логіка вежі: активація Короля, пошук цілі через TargetScanner та ведення вогню (SRP)
    [RequireComponent(typeof(Health))]
    public class Tower : MonoBehaviour
    {
        [Header("Налаштування башти")]
        public Team team = Team.Player;
        public TowerType towerType = TowerType.Princess;
        public bool isKingTower = false;

        [Range(3f, 15f)] public float attackRange = 7.0f;
        [Range(10f, 300f)] public float attackDamage = 45f;
        [Range(0.25f, 3.5f)] public float attackInterval = 1.0f;
        [Range(0f, 20f)] public float towerLightIntensity = 9.5f;

        [Header("Стрільба")]
        public GameObject projectilePrefab;
        public Transform shotPoint;
        public Transform firePoint
        {
            get => (shotPoint != null) ? shotPoint : transform;
            set => shotPoint = value;
        }

        [Header("Ефекти руйнування")]
        public GameObject destroyVfxPrefab;

        [Header("Зв'язки Королівської башти")]
        public Tower leftPrincessTower;
        public Tower rightPrincessTower;

        [field: SerializeField]
        public bool IsActive { get; private set; } = true;

        public bool IsDestroyed => myHealth == null || myHealth.IsDead;

        private float attackTimer;
        private float recoilTimer;
        private float kingAttackAnimTimer;
        private Health currentTarget;
        private Health myHealth;
        private readonly Collider[] scanBuffer = new Collider[64];

        private TowerVisualState visuals;
        private Quaternion defaultForwardRot;

        private void Awake()
        {
            myHealth = GetComponent<Health>();
            if (myHealth != null)
            {
                myHealth.isBuilding = true;
                myHealth.isTower = true;
                myHealth.team = team;
                myHealth.OnDeath += HandleTowerDeath;
            }
        }

        private void OnEnable()
        {
            BattleRegistry.RegisterTower(this);
        }

        private void OnDisable()
        {
            BattleRegistry.UnregisterTower(this);
        }

        private void Start()
        {
            if (myHealth == null) myHealth = GetComponent<Health>();
            if (myHealth != null)
            {
                myHealth.team = team;
                myHealth.isTower = true;
            }

            defaultForwardRot = (team == Team.Player) ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            visuals = TowerVisualBuilder.BuildAll(this);
            if (visuals.resolvedShotPoint != null) shotPoint = visuals.resolvedShotPoint;
            else if (shotPoint == null) shotPoint = transform;

            ApplyTowerLightingMode(ArenaVisualPolisher.IsEveningMode);

            if (isKingTower)
            {
                IsActive = false;
                SetKingCannonVisualState(false);

                if (leftPrincessTower != null && leftPrincessTower.TryGetComponent<Health>(out var lh))
                {
                    lh.OnDeath += OnLinkedPrincessDeath;
                }
                if (rightPrincessTower != null && rightPrincessTower.TryGetComponent<Health>(out var rh))
                {
                    rh.OnDeath += OnLinkedPrincessDeath;
                }
                if (myHealth != null)
                {
                    myHealth.OnDamaged += OnKingDamaged;
                }
            }
            else
            {
                IsActive = true;
            }
        }

        private void OnDestroy()
        {
            if (myHealth != null)
            {
                myHealth.OnDeath -= HandleTowerDeath;
                myHealth.OnDamaged -= OnKingDamaged;
            }
            if (leftPrincessTower != null && leftPrincessTower.TryGetComponent<Health>(out var lh))
            {
                lh.OnDeath -= OnLinkedPrincessDeath;
            }
            if (rightPrincessTower != null && rightPrincessTower.TryGetComponent<Health>(out var rh))
            {
                rh.OnDeath -= OnLinkedPrincessDeath;
            }
        }

        private void OnLinkedPrincessDeath(Health h) => ActivateTower();
        private void OnKingDamaged(float dmg) => ActivateTower();

        public void ApplyTowerLightingMode(bool evening)
        {
            TowerVisualBuilder.ApplyLightingMode(visuals, team, towerLightIntensity, evening);
        }

        public void Setup(Team newTeam, TowerType newType, float newHp, float newDamage, float newRange, float newInterval)
        {
            team = newTeam;
            towerType = newType;
            isKingTower = (newType == TowerType.King);
            IsActive = !isKingTower;
            attackDamage = newDamage;
            attackRange = newRange;
            attackInterval = newInterval;

            if (myHealth == null) myHealth = GetComponent<Health>();
            if (myHealth != null)
            {
                myHealth.isTower = true;
                myHealth.Initialize(newHp, team, building: true, flying: false);
            }
        }

        public void ActivateTower()
        {
            if (IsDestroyed) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            if (!IsActive)
            {
                IsActive = true;
                SetKingCannonVisualState(true);
                StartCoroutine(KingWakeUpPulseRoutine());
            }
        }

        private void SetKingCannonVisualState(bool awake)
        {
            Transform cannon = (visuals != null && visuals.kingCannonTransform != null)
                ? visuals.kingCannonTransform
                : transform.Find("KingRoyalCannon");
            if (cannon != null)
            {
                cannon.localScale = awake ? new Vector3(0.56f, 0.72f, 0.56f) : new Vector3(0.44f, 0.28f, 0.44f);
            }
        }

        private IEnumerator KingWakeUpPulseRoutine()
        {
            Material mat = MaterialCache.GetLit(new Color(1.0f, 0.82f, 0.20f), new Color(1.0f, 0.82f, 0.20f) * 3.5f, 0.5f);
            if (mat == null) yield break;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "KingWakeShockwave";
            ring.transform.position = transform.position + Vector3.up * 3.8f;
            Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().sharedMaterial = mat;

            const float dur = 0.45f;
            float elapsed = 0f;
            while (elapsed < dur && ring != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float r = Mathf.Lerp(1.5f, 5.8f, t);
                ring.transform.localScale = new Vector3(r, 0.08f * (1f - t), r);
                yield return null;
            }
            if (ring != null) Destroy(ring);
        }

        private void Update()
        {
            if (myHealth != null && myHealth.IsDead) return;
            if (myHealth != null && myHealth.team != team) myHealth.team = team;

            if (recoilTimer > 0f)
            {
                recoilTimer = Mathf.Max(0f, recoilTimer - Time.deltaTime);
            }

            if (kingAttackAnimTimer > 0f)
            {
                kingAttackAnimTimer -= Time.deltaTime;
                if (kingAttackAnimTimer <= 0f && visuals != null && visuals.defenderAnimator != null && visuals.defenderIdleHash != 0)
                {
                    visuals.defenderAnimator.CrossFadeInFixedTime(visuals.defenderIdleHash, 0.15f, 0);
                }
            }

            AnimateDefenderAndWeapons();

            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;
            if (!IsActive) return;

            attackTimer = Mathf.Min(attackTimer + Time.deltaTime, attackInterval);

            if (currentTarget == null || currentTarget.IsDead || !currentTarget.gameObject.activeInHierarchy ||
                GetFlatDistance(transform.position, currentTarget.transform.position) > attackRange)
            {
                FindTarget();
            }

            if (currentTarget != null)
            {
                AimDefenderAtTarget(currentTarget.transform.position);
                if (attackTimer >= attackInterval)
                {
                    ShootAtTarget();
                    attackTimer = 0f;
                }
            }
            else if (visuals != null && visuals.defenderRoot != null)
            {
                visuals.defenderRoot.rotation = Quaternion.Slerp(visuals.defenderRoot.rotation, defaultForwardRot, Time.deltaTime * 4.5f);
                if (visuals.princessBowTransform != null)
                {
                    visuals.princessBowTransform.localRotation = Quaternion.Slerp(
                        visuals.princessBowTransform.localRotation,
                        Quaternion.Euler(14f, 0f, -6f),
                        Time.deltaTime * 6f);
                }
            }
        }

        private void AnimateDefenderAndWeapons()
        {
            if (visuals == null || visuals.defenderRoot == null) return;

            if (isKingTower)
            {
                if (IsActive && visuals.kingCannonTransform != null)
                {
                    float kickRatio = recoilTimer > 0f ? Mathf.Sin((recoilTimer / 0.24f) * Mathf.PI) : 0f;
                    visuals.kingCannonTransform.localPosition = visuals.kingCannonAwakePos + new Vector3(0f, 0f, -kickRatio * 0.26f);
                }
            }
            else
            {
                Transform sp = visuals.defenderRoot.Find("Pelvis/Spine/Chest/Shoulder_R/UpperArm_R/LowerArm_R/Hand_R/Spear");
                if (sp != null) sp.localScale = Vector3.zero;

                float recoilBack = recoilTimer > 0f ? Mathf.Sin((recoilTimer / 0.22f) * Mathf.PI) * 0.08f : 0f;
                visuals.defenderRoot.localPosition = visuals.defenderInitialLocalPos + new Vector3(0f, 0f, -recoilBack * 0.5f);

                if (visuals.princessNockedArrow != null)
                {
                    bool hasTarget = currentTarget != null && !currentTarget.IsDead;
                    if (!hasTarget)
                    {
                        visuals.princessNockedArrow.gameObject.SetActive(true);
                        visuals.princessNockedArrow.localPosition = visuals.princessArrowBaseLocalPos;
                    }
                    else
                    {
                        bool arrowVisible = recoilTimer <= 0.02f;
                        visuals.princessNockedArrow.gameObject.SetActive(arrowVisible);
                        if (arrowVisible)
                        {
                            float charge = Mathf.Clamp01(attackTimer / Mathf.Max(0.2f, attackInterval));
                            visuals.princessNockedArrow.localPosition = visuals.princessArrowBaseLocalPos + new Vector3(0f, 0f, -0.18f * charge);
                        }
                    }
                }
            }
        }

        private void AimDefenderAtTarget(Vector3 targetPos)
        {
            if (visuals == null || visuals.defenderRoot == null) return;

            Vector3 flatDir = targetPos - transform.position;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.01f) return;

            Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized);
            visuals.defenderRoot.rotation = Quaternion.Slerp(visuals.defenderRoot.rotation, targetRot, Time.deltaTime * 11f);

            if (isKingTower && visuals.kingCannonTransform != null)
            {
                Vector3 localDir = transform.InverseTransformDirection(flatDir.normalized);
                float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                visuals.kingCannonTransform.localRotation = Quaternion.Slerp(
                    visuals.kingCannonTransform.localRotation,
                    Quaternion.Euler(82f, yaw, 0f),
                    Time.deltaTime * 10f);
            }

            if (!isKingTower && visuals.princessBowTransform != null)
            {
                Vector3 bowWorldPos = visuals.princessBowTransform.position;
                Vector3 toTarget = (targetPos + Vector3.up * 0.9f) - bowWorldPos;
                float horizDist = Mathf.Max(0.5f, new Vector2(toTarget.x, toTarget.z).magnitude);
                float pitchDown = Mathf.Clamp(-Mathf.Atan2(toTarget.y, horizDist) * Mathf.Rad2Deg, 4f, 44f);
                float kickUp = recoilTimer > 0f ? Mathf.Sin((recoilTimer / 0.22f) * Mathf.PI) * 12f : 0f;

                visuals.princessBowTransform.localRotation = Quaternion.Slerp(
                    visuals.princessBowTransform.localRotation,
                    Quaternion.Euler(pitchDown - kickUp, 0f, -6f),
                    Time.deltaTime * 14f);
            }
        }

        private static float GetFlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        private void FindTarget()
        {
            currentTarget = TargetScanner.FindBestTarget(
                origin: transform.position,
                scanRadius: attackRange + 1.5f,
                maxFlatDistance: attackRange,
                attackerTeam: team,
                attackerTag: gameObject.tag,
                targetFilter: UnitTargetType.All,
                prioritizeDefensiveBuildings: false,
                buffer: scanBuffer);
        }

        private void ShootAtTarget()
        {
            if (currentTarget == null || currentTarget.team == team)
            {
                currentTarget = null;
                return;
            }

            recoilTimer = isKingTower ? 0.24f : 0.22f;
            Vector3 spawnPos = shotPoint != null ? shotPoint.position : transform.position + Vector3.up * 4.0f;

            if (isKingTower && visuals != null && visuals.defenderAnimator != null && visuals.defenderAttackHash != 0)
            {
                visuals.defenderAnimator.CrossFadeInFixedTime(visuals.defenderAttackHash, 0.08f, 0, 0f);
                kingAttackAnimTimer = 0.55f;
            }

            if (isKingTower)
            {
                Material fm = MaterialCache.GetLit(new Color(1f, 0.72f, 0.22f), new Color(1f, 0.52f, 0.12f) * 4.2f, 0.3f);
                if (fm != null)
                {
                    GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    flash.name = "KingCannonFlash";
                    flash.transform.position = spawnPos;
                    flash.transform.localScale = Vector3.one * 0.55f;
                    Destroy(flash.GetComponent<Collider>());
                    flash.GetComponent<Renderer>().sharedMaterial = fm;
                    Destroy(flash, 0.11f);
                }
            }

            if (projectilePrefab != null)
            {
                GameObject projObj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
                Projectile proj = projObj.GetComponent<Projectile>();
                if (proj != null)
                {
                    proj.Initialize(currentTarget, attackDamage, team);
                }
            }
            else
            {
                currentTarget.TakeDamage(attackDamage, team);
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound(isKingTower ? "tower_shot" : "bow", spawnPos);
            }
        }

        private void HandleTowerDeath(Health h)
        {
            Vector3 basePos = transform.position;
            float scaleMult = isKingTower ? 1.35f : 1.0f;

            if (destroyVfxPrefab != null)
            {
                GameObject vfx1 = Instantiate(destroyVfxPrefab, basePos + Vector3.up * 1.4f, Quaternion.identity);
                vfx1.transform.localScale = Vector3.one * (2.6f * scaleMult);
                Destroy(vfx1, 3.0f);

                GameObject vfx2 = Instantiate(destroyVfxPrefab, basePos + Vector3.up * 3.2f, Quaternion.identity);
                vfx2.transform.localScale = Vector3.one * (2.2f * scaleMult);
                Destroy(vfx2, 3.0f);
            }

            TowerDestructionEffect.Spawn(basePos, isKingTower, team);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("tower_destroy", basePos);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = team == Team.Player ? Color.cyan : Color.red;
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
