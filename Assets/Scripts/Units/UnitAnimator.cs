using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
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
        private Transform archerHoodRoot;
        private Transform nockedArrowVisual;
        private Vector3 nockedArrowBaseLocalPos;
        private float bowAimBlend = 0f;

        private Transform mageStaffOrbVisual;
        private Transform mageStaffRingVisual;
        private Transform knightCapeVisual;
        private Transform barbarianHornsVisual;
        private Transform golemEyesVisual;
        private Transform cannonBarrelPivot;
        private Transform cannonBarrelMesh;
        private Vector3 cannonBarrelInitialLocalPos;

        private readonly List<Transform> droneRotors = new List<Transform>();

        private int idleHash;
        private int moveHash;
        private int attackHash;

        private static readonly string[] IdleStateCandidates = {
            "Idle", "idle", "Idle_SwordShield"
        };
        private static readonly string[] MoveStateCandidates = {
            "Run", "run", "Run_SwordShield", "Walk", "walk", "Walk_SwordShield"
        };
        private static readonly string[] AttackStateCandidates = {
            "Attack01", "attack01", "NormalAttack01_SwordShield", "Attack02", "attack02", "Attack"
        };

        private void Awake()
        {
            movement = GetComponent<UnitMovement>();
            combat = GetComponent<UnitCombat>();
            health = GetComponent<Health>();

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

            BuildUpgradedUnitVisuals();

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

        // Додаткові візуальні елементи зброї та екіпіровки юнітів
        private void BuildUpgradedUnitVisuals()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (litShader == null) return;

            Team myTeam = (health != null) ? health.team : Team.Player;
            Color teamCol = (myTeam == Team.Player) ? new Color(0.15f, 0.56f, 0.98f) : new Color(0.94f, 0.20f, 0.16f);
            Color glowCol = (myTeam == Team.Player) ? new Color(0.22f, 0.86f, 1.0f) : new Color(1.0f, 0.36f, 0.14f);
            string rootName = gameObject.name;

            if (isArcher)
            {
                if (spearRendererToHide != null) spearRendererToHide.enabled = false;
                if (shieldRendererToHide != null) shieldRendererToHide.enabled = false;

                if (archerBowVisual != null)
                {
                    archerBowVisual.localScale = Vector3.one * 0.94f;
                    if (combat != null) combat.shotPoint = archerBowVisual;
                }

                if (headBone != null && archerHoodRoot == null)
                {
                    GameObject hoodHolder = new GameObject("ArcherRangerHood");
                    hoodHolder.transform.SetParent(transform, false);
                    archerHoodRoot = hoodHolder.transform;

                    Material hoodMat = CreateLitMat(litShader, teamCol, Color.black);
                    Material goldMat = CreateLitMat(litShader, new Color(0.96f, 0.80f, 0.24f), Color.black);

                    GameObject cowl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    cowl.name = "RangerCowl";
                    cowl.transform.SetParent(hoodHolder.transform, false);
                    cowl.transform.localPosition = new Vector3(0f, 0.08f, -0.055f);
                    cowl.transform.localScale = new Vector3(0.31f, 0.28f, 0.30f);
                    Destroy(cowl.GetComponent<Collider>());
                    cowl.GetComponent<Renderer>().material = hoodMat;

                    GameObject browBand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    browBand.name = "RangerBrowBand";
                    browBand.transform.SetParent(hoodHolder.transform, false);
                    browBand.transform.localPosition = new Vector3(0f, 0.11f, 0.0f);
                    browBand.transform.localScale = new Vector3(0.28f, 0.024f, 0.28f);
                    Destroy(browBand.GetComponent<Collider>());
                    browBand.GetComponent<Renderer>().material = goldMat;
                }
            }

            if (staffBone != null && mageStaffOrbVisual == null)
            {
                GameObject orbRoot = new GameObject("MageStaffOrb");
                orbRoot.transform.SetParent(transform, false);
                mageStaffOrbVisual = orbRoot.transform;

                Material fireMat = CreateLitMat(litShader, new Color(1f, 0.55f, 0.12f), new Color(1f, 0.38f, 0.06f) * 4.2f);
                Material goldMat = CreateLitMat(litShader, new Color(1f, 0.84f, 0.25f), new Color(1f, 0.72f, 0.15f) * 1.8f);

                GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "FireCore";
                core.transform.SetParent(orbRoot.transform, false);
                core.transform.localScale = Vector3.one * 0.24f;
                Destroy(core.GetComponent<Collider>());
                core.GetComponent<Renderer>().material = fireMat;

                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "ArcaneHaloRing";
                ring.transform.SetParent(orbRoot.transform, false);
                ring.transform.localScale = new Vector3(0.40f, 0.015f, 0.40f);
                Destroy(ring.GetComponent<Collider>());
                ring.GetComponent<Renderer>().material = goldMat;
                mageStaffRingVisual = ring.transform;

                if (combat != null) combat.shotPoint = orbRoot.transform;
            }

            if (rootName.Contains("Warrior") && spineBone != null && knightCapeVisual == null)
            {
                GameObject capePivot = new GameObject("KnightRoyalCape");
                capePivot.transform.SetParent(transform, false);
                knightCapeVisual = capePivot.transform;

                Material capeMat = CreateLitMat(litShader, teamCol, Color.black);
                Material trimMat = CreateLitMat(litShader, new Color(0.96f, 0.80f, 0.24f), Color.black);

                GameObject cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cloth.name = "CapeCloth";
                cloth.transform.SetParent(capePivot.transform, false);
                cloth.transform.localPosition = new Vector3(0f, -0.35f, -0.03f);
                cloth.transform.localScale = new Vector3(0.50f, 0.70f, 0.042f);
                Destroy(cloth.GetComponent<Collider>());
                cloth.GetComponent<Renderer>().material = capeMat;

                GameObject goldHem = GameObject.CreatePrimitive(PrimitiveType.Cube);
                goldHem.name = "CapeGoldHem";
                goldHem.transform.SetParent(capePivot.transform, false);
                goldHem.transform.localPosition = new Vector3(0f, -0.69f, -0.03f);
                goldHem.transform.localScale = new Vector3(0.52f, 0.055f, 0.052f);
                Destroy(goldHem.GetComponent<Collider>());
                goldHem.GetComponent<Renderer>().material = trimMat;
            }

            if (rootName.Contains("Barbarian") && headBone != null && barbarianHornsVisual == null)
            {
                GameObject helmRoot = new GameObject("BarbarianWarHelm");
                helmRoot.transform.SetParent(transform, false);
                barbarianHornsVisual = helmRoot.transform;

                Material hornMat = CreateLitMat(litShader, new Color(0.94f, 0.90f, 0.78f), Color.black);
                Material bandMat = CreateLitMat(litShader, teamCol, Color.black);

                GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                band.transform.SetParent(helmRoot.transform, false);
                band.transform.localScale = new Vector3(0.29f, 0.038f, 0.29f);
                Destroy(band.GetComponent<Collider>());
                band.GetComponent<Renderer>().material = bandMat;

                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject horn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    horn.name = $"VikingHorn_{side}";
                    horn.transform.SetParent(helmRoot.transform, false);
                    horn.transform.localPosition = new Vector3(side * 0.19f, 0.07f, 0.01f);
                    horn.transform.localRotation = Quaternion.Euler(10f, 0f, -side * 48f);
                    horn.transform.localScale = new Vector3(0.058f, 0.14f, 0.058f);
                    Destroy(horn.GetComponent<Collider>());
                    horn.GetComponent<Renderer>().material = hornMat;
                }
            }

            if (isGolem && headBone != null && golemEyesVisual == null)
            {
                GameObject eyesRoot = new GameObject("GolemRuneEyes");
                eyesRoot.transform.SetParent(transform, false);
                golemEyesVisual = eyesRoot.transform;

                Material eyeMat = CreateLitMat(litShader, glowCol, glowCol * 4.5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    eye.transform.SetParent(eyesRoot.transform, false);
                    eye.transform.localPosition = new Vector3(side * 0.13f, 0.03f, 0.21f);
                    eye.transform.localScale = new Vector3(0.085f, 0.050f, 0.055f);
                    Destroy(eye.GetComponent<Collider>());
                    eye.GetComponent<Renderer>().material = eyeMat;
                }
            }

            if (isFlying && droneRotors.Count > 0)
            {
                Material jetMat = CreateLitMat(litShader, glowCol, glowCol * 3.8f);
                for (int i = 0; i < droneRotors.Count; i++)
                {
                    if (droneRotors[i] == null || droneRotors[i].parent == null) continue;
                    Transform pod = droneRotors[i].parent.Find($"MotorPod_{i}");
                    if (pod != null && pod.Find("PlasmaJet") == null)
                    {
                        GameObject jet = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        jet.name = "PlasmaJet";
                        jet.transform.SetParent(pod, false);
                        jet.transform.localPosition = new Vector3(0f, -1.4f, 0f);
                        jet.transform.localScale = new Vector3(0.52f, 1.1f, 0.52f);
                        Destroy(jet.GetComponent<Collider>());
                        jet.GetComponent<Renderer>().material = jetMat;
                    }
                }
            }
        }

        private static Material CreateLitMat(Shader sh, Color baseCol, Color emissionCol)
        {
            Material m = new Material(sh);
            m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_EmissionColor") && emissionCol.maxColorComponent > 0.01f)
            {
                m.SetColor("_EmissionColor", emissionCol);
                m.EnableKeyword("_EMISSION");
            }
            return m;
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
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (sh == null || cannonBarrelPivot == null) return;

            Vector3 muzzlePos = cannonBarrelPivot.TransformPoint(new Vector3(0f, 0f, 1.05f));

            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "CannonMuzzleFlash";
            flash.transform.position = muzzlePos;
            flash.transform.localScale = Vector3.one * 0.48f;
            Destroy(flash.GetComponent<Collider>());
            flash.GetComponent<Renderer>().material = CreateLitMat(sh, new Color(1f, 0.72f, 0.2f), new Color(1f, 0.5f, 0.1f) * 4.0f);
            Destroy(flash, 0.10f);

            GameObject smoke = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            smoke.name = "CannonSmokePuff";
            smoke.transform.position = muzzlePos + cannonBarrelPivot.forward * 0.25f + Vector3.up * 0.12f;
            smoke.transform.localScale = Vector3.one * 0.62f;
            Destroy(smoke.GetComponent<Collider>());
            smoke.GetComponent<Renderer>().material = CreateLitMat(sh, new Color(0.85f, 0.85f, 0.88f), Color.black);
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

            // Плавна левітація для літаючих дронів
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

            // Поворот та віддача ствола гармати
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

            // Керування скелетними станами Animator
            if (unityAnimator != null && unityAnimator.runtimeAnimatorController != null)
            {
                if (idleHash == 0 && moveHash == 0)
                {
                    ResolveAnimatorStateHashesAndClipLengths();
                }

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

            // Позиціонування лука та стріли для лучника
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
                    if (handLeftBone != null)
                    {
                        chestGripPos = Vector3.Lerp(handLeftBone.position, chestGripPos, 0.72f);
                    }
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

                if (archerHoodRoot != null && headBone != null)
                {
                    archerHoodRoot.position = headBone.position;
                    archerHoodRoot.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
                }
            }

            if (mageStaffOrbVisual != null && staffBone != null)
            {
                mageStaffOrbVisual.position = staffBone.position + Vector3.up * 0.56f + transform.forward * 0.12f;
                if (mageStaffRingVisual != null)
                {
                    mageStaffRingVisual.Rotate(45f * Time.deltaTime, 160f * Time.deltaTime, 0f, Space.Self);
                }
            }

            if (knightCapeVisual != null && spineBone != null)
            {
                bool moving = movement != null && movement.IsMoving;
                float flutter = moving ? (18f + Mathf.Sin(Time.time * 11f) * 8f) : 6f;
                knightCapeVisual.position = spineBone.position - transform.forward * 0.16f + Vector3.up * 0.18f;
                knightCapeVisual.rotation = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(flutter, 0f, 0f);
            }

            if (barbarianHornsVisual != null && headBone != null)
            {
                barbarianHornsVisual.position = headBone.position + Vector3.up * 0.11f;
                barbarianHornsVisual.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
            }

            if (golemEyesVisual != null && headBone != null)
            {
                golemEyesVisual.position = headBone.position + Vector3.up * 0.06f;
                golemEyesVisual.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
            }
        }

        private void HandleHitFlash()
        {
            if (renderers == null || originalColors == null || hitFlashTimer <= 0f) return;

            hitFlashTimer -= Time.deltaTime;
            Color flashColor = new Color(1f, 0.25f, 0.25f);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || renderers[i].material == null) continue;
                if (renderers[i].material.HasProperty("_BaseColor"))
                {
                    Color target = (hitFlashTimer > 0f)
                        ? Color.Lerp(originalColors[i], flashColor, 0.65f)
                        : originalColors[i];
                    renderers[i].material.SetColor("_BaseColor", target);
                }
            }
        }
    }
}
