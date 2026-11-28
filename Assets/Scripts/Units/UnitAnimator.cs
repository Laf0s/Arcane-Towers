using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Контролер анімацій юніта: керує станами Animator, левітацією дронів та рухом зброї (SRP)
    public class UnitAnimator : MonoBehaviour
    {
        [Header("Модель")]
        public Transform modelTransform;
        public Transform weaponTransform;

        [Header("Тип юніта")]
        public bool isHumanoid = true;
        public bool isArcher = false;
        public bool isGolem = false;
        public bool isFlying = false;

        [Header("Параметри руху")]
        public float walkSpeed = 10f;
        public float stepHeight = 0.12f;

        public Transform leftArmHolder;
        public Transform rightArmHolder;
        public Transform rotorHolder;

        private UnitMovement movement;
        private UnitCombat combat;
        private Health health;
        private Vector3 initialModelPos;
        private Quaternion initialModelRot;

        private bool isAttacking = false;
        private float attackTimer = 0f;
        private float attackDuration = 0.85f;
        private float attackClipLength = 1.0f;
        private int currentDrivenStateHash = 0;

        private Renderer[] renderers;
        private Color[] originalColors;
        private MaterialPropertyBlock flashPropBlock;
        private float hitFlashTimer = 0f;
        private Animator unityAnimator;

        private Transform spearBoneToHide;
        private Renderer spearRendererToHide;
        private Transform shieldBoneToHide;
        private Renderer shieldRendererToHide;
        private Transform handLeftBone;
        private Transform spineBone;
        private Transform headBone;
        private Transform staffBone;

        private Transform archerBowVisual;
        private Transform archerQuiverVisual;
        private Transform archerPlumeVisual;
        private Transform nockedArrowVisual;
        private Vector3 nockedArrowBaseLocalPos;
        private float bowAimBlend = 0f;

        private UnitEquipmentRefs equipment;
        private Transform cannonBarrelPivot;
        private Transform cannonBarrelMesh;
        private Vector3 cannonBarrelInitialLocalPos;

        private readonly List<Transform> droneRotors = new List<Transform>();

        private int idleHash;
        private int moveHash;
        private int attackHash;

        private static readonly string[] IdleStateCandidates = { "Idle", "idle", "Idle_SwordShield" };
        private static readonly string[] MoveStateCandidates = { "Run", "run", "Run_SwordShield", "Walk", "walk", "Walk_SwordShield" };
        private static readonly string[] AttackStateCandidates = { "Attack01", "attack01", "NormalAttack01_SwordShield", "Attack02", "attack02", "Attack" };

        private void Awake()
        {
            movement = GetComponent<UnitMovement>();
            combat = GetComponent<UnitCombat>();
            health = GetComponent<Health>();
            flashPropBlock = new MaterialPropertyBlock();

            if (modelTransform == null)
            {
                var m = transform.Find("Model");
                modelTransform = (m != null) ? m : transform;
            }

            initialModelPos = modelTransform.localPosition;
            initialModelRot = modelTransform.localRotation;

            unityAnimator = GetComponentInChildren<Animator>();
            if (unityAnimator != null)
            {
                unityAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                unityAnimator.applyRootMotion = false;
                ResolveAnimatorStateHashesAndClipLengths();
            }

            CacheSpecialSubTransforms();
        }

        private void Start()
        {
            if (health != null)
            {
                health.OnDamaged += OnDamaged;
            }

            Team myTeam = (health != null) ? health.team : Team.Player;
            equipment = UnitEquipmentBuilder.BuildEquipment(
                transform, myTeam, isArcher, isGolem, isFlying,
                headBone, spineBone, staffBone, archerBowVisual,
                spearRendererToHide, shieldRendererToHide, droneRotors, combat);

            renderers = modelTransform.GetComponentsInChildren<Renderer>();
            if (renderers != null && renderers.Length > 0)
            {
                originalColors = new Color[renderers.Length];
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null && renderers[i].sharedMaterial != null)
                    {
                        if (renderers[i].sharedMaterial.HasProperty("_BaseColor"))
                            originalColors[i] = renderers[i].sharedMaterial.GetColor("_BaseColor");
                        else if (renderers[i].sharedMaterial.HasProperty("_Color"))
                            originalColors[i] = renderers[i].sharedMaterial.color;
                        else
                            originalColors[i] = Color.white;
                    }
                }
            }
        }

        private void CacheSpecialSubTransforms()
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            droneRotors.Clear();

            foreach (var t in all)
            {
                if (t == null) continue;
                string n = t.name;

                if (n == "Spear")
                {
                    spearBoneToHide = t;
                    spearRendererToHide = t.GetComponent<Renderer>();
                }
                else if (n == "Shield")
                {
                    shieldBoneToHide = t;
                    shieldRendererToHide = t.GetComponent<Renderer>();
                }
                else if (n == "Hand_L" || n == "hand_l") handLeftBone = t;
                else if (n == "Spine" || n == "spine_03" || n == "spine_02") spineBone = t;
                else if (n == "Head" || n == "head") headBone = t;
                else if (n == "Staff") staffBone = t;
                else if (n == "ArcherBowVisual") archerBowVisual = t;
                else if (n == "ArcherQuiver") archerQuiverVisual = t;
                else if (n == "RangerPlume") archerPlumeVisual = t;
                else if (n == "NockedArrow")
                {
                    nockedArrowVisual = t;
                    nockedArrowBaseLocalPos = t.localPosition;
                }
                else if (n == "CannonBarrelPivot")
                {
                    cannonBarrelPivot = t;
                    cannonBarrelMesh = t.Find("CannonBarrel");
                    if (cannonBarrelMesh != null) cannonBarrelInitialLocalPos = cannonBarrelMesh.localPosition;
                }
                else if (n.StartsWith("Rotor_"))
                {
                    droneRotors.Add(t);
                }
            }
        }

        private void ResolveAnimatorStateHashesAndClipLengths()
        {
            if (unityAnimator == null || unityAnimator.runtimeAnimatorController == null) return;

            idleHash = FindFirstValidState(IdleStateCandidates);
            moveHash = FindFirstValidState(MoveStateCandidates);
            attackHash = FindFirstValidState(AttackStateCandidates);

            AnimationClip[] clips = unityAnimator.runtimeAnimatorController.animationClips;
            if (clips != null)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    AnimationClip c = clips[i];
                    if (c == null) continue;
                    string cn = c.name.ToLowerInvariant();
                    if (cn.Contains("attack01") || cn.Contains("normalattack01"))
                    {
                        attackClipLength = Mathf.Max(0.35f, c.length);
                        break;
                    }
                }
            }
        }

        private int FindFirstValidState(string[] candidates)
        {
            foreach (var name in candidates)
            {
                int hash = Animator.StringToHash(name);
                if (unityAnimator.HasState(0, hash)) return hash;
            }
            return 0;
        }

        private void OnDestroy()
        {
            if (health != null) health.OnDamaged -= OnDamaged;
        }

        private void OnDamaged(float amount)
        {
            hitFlashTimer = 0.14f;
        }

        private void Update()
        {
            HandleHitFlash();

            if (isAttacking)
            {
                attackTimer += Time.deltaTime;
                if (attackTimer >= attackDuration)
                {
                    isAttacking = false;
                    attackTimer = 0f;
                }
            }
        }

        public void TriggerAttack(float interval)
        {
            isAttacking = true;
            attackTimer = 0f;
            attackDuration = Mathf.Clamp(interval * 0.85f, 0.45f, 1.35f);

            if (unityAnimator != null && unityAnimator.runtimeAnimatorController != null && attackHash != 0 && !isArcher)
            {
                unityAnimator.speed = Mathf.Clamp(attackClipLength / attackDuration, 0.75f, 2.35f);
                unityAnimator.CrossFadeInFixedTime(attackHash, 0.06f, 0, 0f);
                currentDrivenStateHash = attackHash;
            }

            if (cannonBarrelPivot != null)
            {
                SpawnCannonMuzzleSmoke();
            }
        }

        private void SpawnCannonMuzzleSmoke()
        {
            if (cannonBarrelPivot == null) return;
            Material flashMat = MaterialCache.GetLit(new Color(1f, 0.72f, 0.2f), new Color(1f, 0.5f, 0.1f) * 4.0f, 0.3f);
            Material smokeMat = MaterialCache.GetLit(new Color(0.85f, 0.85f, 0.88f), Color.black, 0.15f);
            if (flashMat == null) return;

            Vector3 muzzlePos = cannonBarrelPivot.TransformPoint(new Vector3(0f, 0f, 1.05f));

            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "CannonMuzzleFlash";
            flash.transform.position = muzzlePos;
            flash.transform.localScale = Vector3.one * 0.48f;
            Destroy(flash.GetComponent<Collider>());
            flash.GetComponent<Renderer>().sharedMaterial = flashMat;
            Destroy(flash, 0.10f);

            GameObject smoke = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            smoke.name = "CannonSmokePuff";
            smoke.transform.position = muzzlePos + cannonBarrelPivot.forward * 0.25f + Vector3.up * 0.12f;
            smoke.transform.localScale = Vector3.one * 0.62f;
            Destroy(smoke.GetComponent<Collider>());
            if (smokeMat != null) smoke.GetComponent<Renderer>().sharedMaterial = smokeMat;
            Destroy(smoke, 0.28f);
        }

        private void LateUpdate()
        {
            if (rotorHolder != null)
            {
                rotorHolder.Rotate(Vector3.up, 220f * Time.deltaTime, Space.Self);
            }

            if (droneRotors.Count > 0)
            {
                float spin = 1800f * Time.deltaTime;
                for (int i = 0; i < droneRotors.Count; i++)
                {
                    if (droneRotors[i] != null)
                    {
                        droneRotors[i].Rotate(Vector3.up, (i % 2 == 0) ? spin : -spin, Space.Self);
                    }
                }
            }

            if (isFlying && modelTransform != null)
            {
                bool moving = movement != null && movement.IsMoving;
                float hoverY = Mathf.Sin(Time.time * 4.2f) * 0.14f;
                float recoilZ = isAttacking ? -Mathf.Sin(Mathf.Clamp01(attackTimer / 0.25f) * Mathf.PI) * 0.18f : 0f;
                modelTransform.localPosition = initialModelPos + new Vector3(0f, hoverY, recoilZ);

                float targetPitch = moving ? 14f : (isAttacking ? -5f : 0f);
                float rollWave = Mathf.Sin(Time.time * 2.7f) * 4.5f;
                Quaternion desiredRot = initialModelRot * Quaternion.Euler(targetPitch, 0f, rollWave);
                modelTransform.localRotation = Quaternion.Slerp(modelTransform.localRotation, desiredRot, Time.deltaTime * 8f);
            }

            if (cannonBarrelPivot != null)
            {
                if (combat != null && combat.CurrentTarget != null)
                {
                    Vector3 dir = combat.CurrentTarget.transform.position - transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        Quaternion lookYaw = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, lookYaw, Time.deltaTime * 10f);
                    }
                }

                if (cannonBarrelMesh != null)
                {
                    float kick = isAttacking ? -Mathf.Sin(Mathf.Clamp01(attackTimer / 0.22f) * Mathf.PI) * 0.24f : 0f;
                    cannonBarrelMesh.localPosition = cannonBarrelInitialLocalPos + new Vector3(0f, 0f, kick);
                }
            }

            if (unityAnimator != null && unityAnimator.runtimeAnimatorController != null)
            {
                if (idleHash == 0 && moveHash == 0) ResolveAnimatorStateHashesAndClipLengths();

                bool isMoving = movement != null && movement.IsMoving;
                if (isAttacking && attackHash != 0 && !isArcher)
                {
                    if (currentDrivenStateHash != attackHash)
                    {
                        unityAnimator.speed = Mathf.Clamp(attackClipLength / Mathf.Max(0.4f, attackDuration), 0.75f, 2.35f);
                        unityAnimator.CrossFadeInFixedTime(attackHash, 0.06f, 0, 0f);
                        currentDrivenStateHash = attackHash;
                    }
                }
                else if (isMoving && moveHash != 0)
                {
                    unityAnimator.speed = isGolem ? 1.15f : 1.05f;
                    if (currentDrivenStateHash != moveHash)
                    {
                        unityAnimator.CrossFadeInFixedTime(moveHash, 0.10f, 0);
                        currentDrivenStateHash = moveHash;
                    }
                }
                else if (idleHash != 0)
                {
                    unityAnimator.speed = 1.0f;
                    if (currentDrivenStateHash != idleHash)
                    {
                        unityAnimator.CrossFadeInFixedTime(idleHash, 0.12f, 0);
                        currentDrivenStateHash = idleHash;
                    }
                }
            }

            if (isArcher)
            {
                if (spearBoneToHide != null) spearBoneToHide.localScale = Vector3.zero;
                if (spearRendererToHide != null) spearRendererToHide.enabled = false;
                if (shieldBoneToHide != null) shieldBoneToHide.localScale = Vector3.zero;
                if (shieldRendererToHide != null) shieldRendererToHide.enabled = false;

                bool moving = movement != null && movement.IsMoving;
                bool aiming = isAttacking || (!moving && combat != null && combat.CurrentTarget != null);
                bowAimBlend = Mathf.MoveTowards(bowAimBlend, aiming ? 1f : 0f, Time.deltaTime * 9f);

                if (archerBowVisual != null)
                {
                    Vector3 runPos = (handLeftBone != null)
                        ? (handLeftBone.position + transform.forward * 0.08f + Vector3.up * 0.02f)
                        : (transform.position + Vector3.up * 0.95f + transform.forward * 0.25f);
                    Quaternion runRot = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(20f, -14f, -56f);

                    Vector3 chestGripPos = transform.position + Vector3.up * 1.14f + transform.forward * 0.44f;
                    if (handLeftBone != null) chestGripPos = Vector3.Lerp(handLeftBone.position, chestGripPos, 0.72f);

                    float recoilKick = isAttacking && attackTimer < 0.18f
                        ? Mathf.Sin((attackTimer / 0.18f) * Mathf.PI) * 0.06f
                        : 0f;
                    Quaternion aimRot = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(-recoilKick * 90f, 0f, -8f);

                    archerBowVisual.position = Vector3.Lerp(runPos, chestGripPos - transform.forward * recoilKick, bowAimBlend);
                    archerBowVisual.rotation = Quaternion.Slerp(runRot, aimRot, bowAimBlend);
                }

                if (nockedArrowVisual != null)
                {
                    if (bowAimBlend > 0.45f)
                    {
                        bool arrowOnString = !isAttacking || attackTimer > attackDuration * 0.30f;
                        nockedArrowVisual.gameObject.SetActive(arrowOnString);
                        float drawProgress = isAttacking
                            ? Mathf.Clamp01((attackTimer - attackDuration * 0.30f) / (attackDuration * 0.70f))
                            : 0.75f;
                        nockedArrowVisual.localPosition = nockedArrowBaseLocalPos + new Vector3(0f, 0f, -0.15f * drawProgress);
                    }
                    else
                    {
                        nockedArrowVisual.gameObject.SetActive(false);
                    }
                }

                if (archerQuiverVisual != null && spineBone != null)
                {
                    archerQuiverVisual.position = spineBone.position - transform.forward * 0.18f - transform.right * 0.08f + Vector3.up * 0.12f;
                    archerQuiverVisual.rotation = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(16f, 0f, -24f);
                }

                if (archerPlumeVisual != null && headBone != null)
                {
                    archerPlumeVisual.position = headBone.position + Vector3.up * 0.24f - transform.forward * 0.07f;
                    archerPlumeVisual.rotation = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(-26f, 0f, 0f);
                }

                if (equipment != null && equipment.archerHoodRoot != null && headBone != null)
                {
                    equipment.archerHoodRoot.position = headBone.position;
                    equipment.archerHoodRoot.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
                }
            }

            if (equipment != null)
            {
                if (equipment.mageStaffOrbVisual != null && staffBone != null)
                {
                    equipment.mageStaffOrbVisual.position = staffBone.position + Vector3.up * 0.56f + transform.forward * 0.12f;
                    if (equipment.mageStaffRingVisual != null)
                    {
                        equipment.mageStaffRingVisual.Rotate(45f * Time.deltaTime, 160f * Time.deltaTime, 0f, Space.Self);
                    }
                }

                if (equipment.knightCapeVisual != null && spineBone != null)
                {
                    bool moving = movement != null && movement.IsMoving;
                    float flutter = moving ? (18f + Mathf.Sin(Time.time * 11f) * 8f) : 6f;
                    equipment.knightCapeVisual.position = spineBone.position - transform.forward * 0.16f + Vector3.up * 0.18f;
                    equipment.knightCapeVisual.rotation = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(flutter, 0f, 0f);
                }

                if (equipment.barbarianHornsVisual != null && headBone != null)
                {
                    equipment.barbarianHornsVisual.position = headBone.position + Vector3.up * 0.11f;
                    equipment.barbarianHornsVisual.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
                }

                if (equipment.golemEyesVisual != null && headBone != null)
                {
                    equipment.golemEyesVisual.position = headBone.position + Vector3.up * 0.06f;
                    equipment.golemEyesVisual.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
                }
            }
        }

        // Використання MaterialPropertyBlock замість renderer.material, щоб не дублювати матеріали під час спалаху удару
        private void HandleHitFlash()
        {
            if (renderers == null || originalColors == null || hitFlashTimer <= 0f) return;

            hitFlashTimer -= Time.deltaTime;
            Color flashColor = new Color(1f, 0.25f, 0.25f);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r.sharedMaterial == null) continue;
                if (!r.sharedMaterial.HasProperty("_BaseColor")) continue;

                if (hitFlashTimer > 0f)
                {
                    r.GetPropertyBlock(flashPropBlock);
                    flashPropBlock.SetColor("_BaseColor", Color.Lerp(originalColors[i], flashColor, 0.65f));
                    r.SetPropertyBlock(flashPropBlock);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
            }
        }
    }
}
