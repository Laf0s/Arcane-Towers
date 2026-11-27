using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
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
        private readonly Collider[] scanBuffer = new Collider[30];

        private Transform defenderRoot;
        private Animator defenderAnimator;
        private int defenderIdleHash;
        private int defenderAttackHash;

        private Transform kingCannonTransform;
        private Vector3 kingCannonAwakePos;

        private Transform princessBowTransform;
        private Transform princessNockedArrow;
        private Vector3 princessArrowBaseLocalPos;
        private Vector3 defenderInitialLocalPos;
        private Quaternion defaultForwardRot;

        private Light towerWarmPointLight;
        private Material towerWindowMat;
        private Material towerTeamGlowMat;
        private readonly List<GameObject> towerTorchFlames = new List<GameObject>();

        private void Awake()
        {
            myHealth = GetComponent<Health>();
            if (myHealth != null)
            {
                myHealth.isBuilding = true;
                myHealth.team = team;
                myHealth.OnDeath += HandleTowerDeath;
            }
        }

        private void Start()
        {
            if (myHealth == null) myHealth = GetComponent<Health>();
            if (myHealth != null) myHealth.team = team;
            if (shotPoint == null) shotPoint = transform;

            defaultForwardRot = (team == Team.Player) ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            UpgradeTowerAndDefenderVisuals();
            BuildTowerLanternsAndGlowingWindows();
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

        // Налаштування текстур вежі, анімації захисників даху та їхньої зброї
        private void UpgradeTowerAndDefenderVisuals()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (litShader == null) return;

            Texture2D stoneTex = Resources.Load<Texture2D>("Textures/synty_stone_tex");
            Transform towerModel = transform.Find("Model");
            if (towerModel != null && stoneTex != null)
            {
                Material stoneMat = new Material(litShader);
                Color stoneTint = (team == Team.Player)
                    ? new Color(0.92f, 0.96f, 1.0f)
                    : new Color(1.0f, 0.88f, 0.85f);
                stoneMat.SetColor("_BaseColor", stoneTint);
                if (stoneMat.HasProperty("_BaseMap")) stoneMat.SetTexture("_BaseMap", stoneTex);
                if (stoneMat.HasProperty("_MainTex")) stoneMat.SetTexture("_MainTex", stoneTex);
                if (stoneMat.HasProperty("_Smoothness")) stoneMat.SetFloat("_Smoothness", 0.20f);

                Renderer[] modelRends = towerModel.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < modelRends.Length; i++)
                {
                    if (modelRends[i] != null) modelRends[i].sharedMaterial = stoneMat;
                }
            }

            Color teamBaseCol = (team == Team.Player) ? new Color(0.10f, 0.48f, 0.98f) : new Color(0.92f, 0.16f, 0.16f);
            towerTeamGlowMat = CreateSimpleLitMat(litShader, teamBaseCol, teamBaseCol * 1.45f, 0.45f);

            string[] teamPartNames = { "TowerTeamBaseRing", "TowerTeamBelt", "WallShield_0", "WallShield_1", "WallShield_2", "KingTurretBase" };
            for (int i = 0; i < teamPartNames.Length; i++)
            {
                Transform part = transform.Find(teamPartNames[i]);
                if (part != null && part.TryGetComponent<Renderer>(out var pr))
                {
                    pr.sharedMaterial = towerTeamGlowMat;
                }
            }

            Color charTint = (team == Team.Player) ? new Color(0.90f, 0.96f, 1.0f) : new Color(1.0f, 0.78f, 0.74f);
            Material goldMat = CreateSimpleLitMat(litShader, new Color(0.98f, 0.80f, 0.24f), new Color(0.98f, 0.76f, 0.20f) * 0.55f, 0.65f);
            Material gemMat = CreateSimpleLitMat(litShader, teamBaseCol, teamBaseCol * 2.8f, 0.75f);

            defenderRoot = transform.Find(isKingTower ? "KingPawnDefender" : "TowerArcherDefender");
            if (defenderRoot == null) return;

            defenderInitialLocalPos = defenderRoot.localPosition;

            defenderAnimator = defenderRoot.GetComponentInChildren<Animator>(true);
            if (defenderAnimator != null)
            {
                RuntimeAnimatorController cleanCtrl = Resources.Load<RuntimeAnimatorController>(
                    isKingTower ? "Animators/Tower_King_Clean" : "Animators/Tower_Princess_Clean");
                if (cleanCtrl != null)
                {
                    defenderAnimator.runtimeAnimatorController = cleanCtrl;
                }

                defenderAnimator.enabled = true;
                defenderAnimator.applyRootMotion = false;
                defenderAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                defenderIdleHash = Animator.StringToHash(isKingTower ? "Idle_SwordShield" : "Idle");
                defenderAttackHash = Animator.StringToHash(isKingTower ? "NormalAttack01_SwordShield" : "Idle");

                if (defenderAnimator.HasState(0, defenderIdleHash))
                {
                    defenderAnimator.Play(defenderIdleHash, 0, Random.Range(0f, 0.8f));
                    defenderAnimator.Update(0.02f);
                }
            }

            Transform[] childTransforms = defenderRoot.GetComponentsInChildren<Transform>(true);
            Transform rightHandBone = null;
            for (int i = 0; i < childTransforms.Length; i++)
            {
                Transform ct = childTransforms[i];
                if (ct == null || ct == defenderRoot) continue;
                string ln = ct.name.ToLowerInvariant();

                if (ln == "hand_r" || ln.EndsWith("r_hand") || ln.EndsWith("righthand"))
                {
                    rightHandBone = ct;
                }

                if (ln.Contains("sword") || ln.Contains("shield") || ln.Contains("spear") || ln.Contains("weapon"))
                {
                    ct.localScale = Vector3.zero;
                    Renderer r = ct.GetComponent<Renderer>();
                    if (r != null) r.enabled = false;
                    if (!ln.Contains("hand") && !ln.Contains("arm"))
                    {
                        ct.gameObject.SetActive(false);
                    }
                }
            }

            Texture2D defenderTex = Resources.Load<Texture2D>(
                isKingTower ? "Textures/king_hero_tex" : "Textures/princess_archer_tex");
            if (defenderTex != null)
            {
                Material charMat = new Material(litShader);
                charMat.SetColor("_BaseColor", charTint);
                if (charMat.HasProperty("_BaseMap")) charMat.SetTexture("_BaseMap", defenderTex);
                if (charMat.HasProperty("_MainTex")) charMat.SetTexture("_MainTex", defenderTex);
                if (charMat.HasProperty("_Smoothness")) charMat.SetFloat("_Smoothness", 0.25f);

                SkinnedMeshRenderer[] skinned = defenderRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < skinned.Length; i++)
                {
                    if (skinned[i] == null) continue;
                    string sn = skinned[i].name.ToLowerInvariant();
                    if (sn.Contains("sword") || sn.Contains("shield") || sn.Contains("spear"))
                    {
                        skinned[i].enabled = false;
                        continue;
                    }
                    skinned[i].sharedMaterial = charMat;
                }
            }

            if (isKingTower)
            {
                kingCannonTransform = transform.Find("KingRoyalCannon");
                if (kingCannonTransform != null)
                {
                    kingCannonAwakePos = new Vector3(0f, 4.17f, 0.62f);
                    shotPoint = kingCannonTransform.Find("CannonSilverMuzzle") ?? kingCannonTransform;
                }

                Transform crown = defenderRoot.Find("KingGoldenCrown");
                if (crown != null && crown.Find("CrownJewel") == null)
                {
                    crown.localPosition = new Vector3(0f, 1.78f, 0.02f);
                    crown.localScale = new Vector3(0.38f, 0.11f, 0.38f);
                    for (int p = 0; p < 5; p++)
                    {
                        float ang = p * (Mathf.PI * 2f / 5f);
                        GameObject spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        spike.name = $"CrownPoint_{p}";
                        spike.transform.SetParent(crown, false);
                        spike.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.38f, 1.05f, Mathf.Sin(ang) * 0.38f);
                        spike.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 45f);
                        spike.transform.localScale = new Vector3(0.24f, 0.85f, 0.24f);
                        Destroy(spike.GetComponent<Collider>());
                        spike.GetComponent<Renderer>().sharedMaterial = goldMat;
                    }

                    GameObject jewel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    jewel.name = "CrownJewel";
                    jewel.transform.SetParent(crown, false);
                    jewel.transform.localPosition = new Vector3(0f, 0.25f, 0.50f);
                    jewel.transform.localScale = new Vector3(0.26f, 0.55f, 0.20f);
                    Destroy(jewel.GetComponent<Collider>());
                    jewel.GetComponent<Renderer>().sharedMaterial = gemMat;
                }

                if (defenderRoot.Find("KingRoyalScepter") == null)
                {
                    GameObject scepterPivot = new GameObject("KingRoyalScepter");
                    if (rightHandBone != null)
                    {
                        scepterPivot.transform.SetParent(rightHandBone, false);
                        scepterPivot.transform.localPosition = new Vector3(0f, 0.05f, 0.04f);
                        scepterPivot.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
                    }
                    else
                    {
                        scepterPivot.transform.SetParent(defenderRoot, false);
                        scepterPivot.transform.localPosition = new Vector3(0.34f, 0.92f, 0.20f);
                        scepterPivot.transform.localRotation = Quaternion.Euler(14f, 0f, -8f);
                    }

                    GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    shaft.name = "ScepterShaft";
                    shaft.transform.SetParent(scepterPivot.transform, false);
                    shaft.transform.localPosition = new Vector3(0f, 0.26f, 0f);
                    shaft.transform.localScale = new Vector3(0.052f, 0.48f, 0.052f);
                    Destroy(shaft.GetComponent<Collider>());
                    shaft.GetComponent<Renderer>().sharedMaterial = goldMat;

                    GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    orb.name = "ScepterOrb";
                    orb.transform.SetParent(scepterPivot.transform, false);
                    orb.transform.localPosition = new Vector3(0f, 0.78f, 0f);
                    orb.transform.localScale = Vector3.one * 0.19f;
                    Destroy(orb.GetComponent<Collider>());
                    orb.GetComponent<Renderer>().sharedMaterial = gemMat;
                }
            }
            else
            {
                if (defenderRoot.Find("PrincessCirclet") == null)
                {
                    GameObject circlet = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    circlet.name = "PrincessCirclet";
                    circlet.transform.SetParent(defenderRoot, false);
                    circlet.transform.localPosition = new Vector3(0f, 1.66f, 0.01f);
                    circlet.transform.localScale = new Vector3(0.30f, 0.035f, 0.30f);
                    Destroy(circlet.GetComponent<Collider>());
                    circlet.GetComponent<Renderer>().sharedMaterial = goldMat;
                }

                princessBowTransform = defenderRoot.Find("PrincessBow");
                if (princessBowTransform != null)
                {
                    princessBowTransform.localPosition = new Vector3(0f, 1.16f, 0.42f);
                    princessBowTransform.localRotation = Quaternion.Euler(14f, 0f, -6f);
                    princessBowTransform.localScale = Vector3.one * 1.05f;

                    shotPoint = princessBowTransform;
                    princessNockedArrow = princessBowTransform.Find("NockedArrow");
                    if (princessNockedArrow != null)
                    {
                        princessArrowBaseLocalPos = princessNockedArrow.localPosition;
                    }
                }
            }
        }

        // Підсвічування вікон та настінних факелів вежі
        private void BuildTowerLanternsAndGlowingWindows()
        {
            if (transform.Find("TowerIlluminationRig") != null) return;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (litShader == null) return;

            GameObject rig = new GameObject("TowerIlluminationRig");
            rig.transform.SetParent(transform, false);

            float rScale = isKingTower ? 1.25f : 1.0f;
            float roofY = isKingTower ? 3.55f : 2.85f;

            towerWindowMat = CreateSimpleLitMat(
                litShader,
                new Color(1.0f, 0.78f, 0.28f),
                new Color(1.0f, 0.62f, 0.14f) * 3.6f,
                0.75f);
            Material frameMat = CreateSimpleLitMat(litShader, new Color(0.18f, 0.20f, 0.26f), Color.black, 0.4f);
            Material flameMat = CreateSimpleLitMat(
                litShader,
                new Color(1.0f, 0.58f, 0.12f),
                new Color(1.0f, 0.48f, 0.08f) * 4.2f,
                0.2f);

            float[] winAnglesDeg = { 42f, 138f, 222f, 318f };
            float winRadius = 1.18f * rScale;
            float winHeight = roofY * 0.56f;

            for (int i = 0; i < winAnglesDeg.Length; i++)
            {
                float rad = winAnglesDeg[i] * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));

                GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
                frame.name = $"TowerWindowFrame_{i}";
                frame.transform.SetParent(rig.transform, false);
                frame.transform.localPosition = dir * winRadius + new Vector3(0f, winHeight, 0f);
                frame.transform.localRotation = Quaternion.LookRotation(dir);
                frame.transform.localScale = new Vector3(0.38f * rScale, 0.66f * rScale, 0.12f);
                Destroy(frame.GetComponent<Collider>());
                frame.GetComponent<Renderer>().sharedMaterial = frameMat;

                GameObject pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pane.name = $"TowerWindowGlow_{i}";
                pane.transform.SetParent(frame.transform, false);
                pane.transform.localPosition = new Vector3(0f, 0f, 0.25f);
                pane.transform.localScale = new Vector3(0.72f, 0.78f, 0.65f);
                Destroy(pane.GetComponent<Collider>());
                pane.GetComponent<Renderer>().sharedMaterial = towerWindowMat;
            }

            towerTorchFlames.Clear();
            float[] torchSides = { -1f, 1f };
            for (int i = 0; i < torchSides.Length; i++)
            {
                float s = torchSides[i];
                Vector3 bracketPos = new Vector3(s * 0.92f * rScale, roofY * 0.76f, 0.92f * rScale);

                GameObject bracket = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bracket.name = $"TowerWallSconce_{i}";
                bracket.transform.SetParent(rig.transform, false);
                bracket.transform.localPosition = bracketPos;
                bracket.transform.localRotation = Quaternion.Euler(24f, s * 28f, 0f);
                bracket.transform.localScale = new Vector3(0.08f, 0.24f, 0.08f);
                Destroy(bracket.GetComponent<Collider>());
                bracket.GetComponent<Renderer>().sharedMaterial = frameMat;

                GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                flame.name = $"TowerSconceFlame_{i}";
                flame.transform.SetParent(bracket.transform, false);
                flame.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                flame.transform.localScale = new Vector3(2.4f, 3.6f, 2.4f);
                Destroy(flame.GetComponent<Collider>());
                flame.GetComponent<Renderer>().sharedMaterial = flameMat;
                towerTorchFlames.Add(flame);
            }

            GameObject lightObj = new GameObject("TowerWarmAuraLight");
            lightObj.transform.SetParent(rig.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, roofY + 1.45f, 1.15f);
            towerWarmPointLight = lightObj.AddComponent<Light>();
            towerWarmPointLight.type = LightType.Point;
            towerWarmPointLight.color = (team == Team.Player)
                ? new Color(0.88f, 0.78f, 0.55f)
                : new Color(1.0f, 0.65f, 0.38f);
            towerWarmPointLight.range = isKingTower ? 10.5f : 8.5f;
            towerWarmPointLight.intensity = towerLightIntensity;
            towerWarmPointLight.shadows = LightShadows.None;
        }

        public void ApplyTowerLightingMode(bool evening)
        {
            if (towerWarmPointLight != null)
            {
                towerWarmPointLight.enabled = evening;
                towerWarmPointLight.intensity = towerLightIntensity;
            }

            if (towerWindowMat != null && towerWindowMat.HasProperty("_EmissionColor"))
            {
                Color winEmis = evening
                    ? new Color(1.0f, 0.64f, 0.16f) * 3.8f
                    : new Color(1.0f, 0.78f, 0.35f) * 0.45f;
                towerWindowMat.SetColor("_EmissionColor", winEmis);
                towerWindowMat.EnableKeyword("_EMISSION");
            }

            if (towerTeamGlowMat != null && towerTeamGlowMat.HasProperty("_EmissionColor"))
            {
                Color teamCol = (team == Team.Player) ? new Color(0.12f, 0.56f, 1.0f) : new Color(1.0f, 0.22f, 0.16f);
                towerTeamGlowMat.SetColor("_EmissionColor", teamCol * (evening ? 1.55f : 0.35f));
                towerTeamGlowMat.EnableKeyword("_EMISSION");
            }

            for (int i = 0; i < towerTorchFlames.Count; i++)
            {
                if (towerTorchFlames[i] != null) towerTorchFlames[i].SetActive(evening);
            }
        }

        private static Material CreateSimpleLitMat(Shader sh, Color baseCol, Color emissionCol, float smoothness)
        {
            Material m = new Material(sh);
            m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_EmissionColor") && emissionCol.maxColorComponent > 0.01f)
            {
                m.SetColor("_EmissionColor", emissionCol);
                m.EnableKeyword("_EMISSION");
            }
            return m;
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
            Transform cannon = kingCannonTransform != null ? kingCannonTransform : transform.Find("KingRoyalCannon");
            if (cannon != null)
            {
                cannon.localScale = awake ? new Vector3(0.56f, 0.72f, 0.56f) : new Vector3(0.44f, 0.28f, 0.44f);
            }
        }

        private IEnumerator KingWakeUpPulseRoutine()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (sh == null) yield break;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "KingWakeShockwave";
            ring.transform.position = transform.position + Vector3.up * 3.8f;
            Destroy(ring.GetComponent<Collider>());

            Material mat = new Material(sh);
            Color col = new Color(1.0f, 0.82f, 0.20f);
            mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", col * 3.5f);
                mat.EnableKeyword("_EMISSION");
            }
            ring.GetComponent<Renderer>().material = mat;

            float dur = 0.45f;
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
                if (kingAttackAnimTimer <= 0f && defenderAnimator != null && defenderIdleHash != 0)
                {
                    defenderAnimator.CrossFadeInFixedTime(defenderIdleHash, 0.15f, 0);
                }
            }

            AnimateDefenderAndWeapons();

            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;
            if (!IsActive) return;

            attackTimer += Time.deltaTime;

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
            else if (defenderRoot != null)
            {
                defenderRoot.rotation = Quaternion.Slerp(defenderRoot.rotation, defaultForwardRot, Time.deltaTime * 4.5f);
                if (princessBowTransform != null)
                {
                    princessBowTransform.localRotation = Quaternion.Slerp(
                        princessBowTransform.localRotation,
                        Quaternion.Euler(14f, 0f, -6f),
                        Time.deltaTime * 6f);
                }
            }
        }

        private void AnimateDefenderAndWeapons()
        {
            if (defenderRoot == null) return;

            if (!isKingTower)
            {
                Transform sp = defenderRoot.Find("Pelvis/Spine/Chest/Shoulder_R/UpperArm_R/LowerArm_R/Hand_R/Spear");
                if (sp != null) sp.localScale = Vector3.zero;
            }

            if (isKingTower)
            {
                if (IsActive && kingCannonTransform != null)
                {
                    float kickRatio = recoilTimer > 0f ? Mathf.Sin((recoilTimer / 0.24f) * Mathf.PI) : 0f;
                    kingCannonTransform.localPosition = kingCannonAwakePos + new Vector3(0f, 0f, -kickRatio * 0.26f);
                }
            }
            else
            {
                float recoilBack = recoilTimer > 0f ? Mathf.Sin((recoilTimer / 0.22f) * Mathf.PI) * 0.08f : 0f;
                defenderRoot.localPosition = defenderInitialLocalPos + new Vector3(0f, 0f, -recoilBack * 0.5f);

                if (princessNockedArrow != null)
                {
                    bool hasTarget = currentTarget != null && !currentTarget.IsDead;
                    if (!hasTarget)
                    {
                        princessNockedArrow.gameObject.SetActive(true);
                        princessNockedArrow.localPosition = princessArrowBaseLocalPos;
                    }
                    else
                    {
                        bool arrowVisible = recoilTimer <= 0.02f;
                        princessNockedArrow.gameObject.SetActive(arrowVisible);
                        if (arrowVisible)
                        {
                            float charge = Mathf.Clamp01(attackTimer / Mathf.Max(0.2f, attackInterval));
                            princessNockedArrow.localPosition = princessArrowBaseLocalPos + new Vector3(0f, 0f, -0.18f * charge);
                        }
                    }
                }
            }
        }

        private void AimDefenderAtTarget(Vector3 targetPos)
        {
            if (defenderRoot == null) return;

            Vector3 flatDir = targetPos - transform.position;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.01f) return;

            Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized);
            defenderRoot.rotation = Quaternion.Slerp(defenderRoot.rotation, targetRot, Time.deltaTime * 11f);

            if (isKingTower && kingCannonTransform != null)
            {
                Vector3 localDir = transform.InverseTransformDirection(flatDir.normalized);
                float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                kingCannonTransform.localRotation = Quaternion.Slerp(
                    kingCannonTransform.localRotation,
                    Quaternion.Euler(82f, yaw, 0f),
                    Time.deltaTime * 10f);
            }

            if (!isKingTower && princessBowTransform != null)
            {
                Vector3 bowWorldPos = princessBowTransform.position;
                Vector3 toTarget = (targetPos + Vector3.up * 0.9f) - bowWorldPos;
                float horizDist = Mathf.Max(0.5f, new Vector2(toTarget.x, toTarget.z).magnitude);
                float pitchDown = Mathf.Clamp(-Mathf.Atan2(toTarget.y, horizDist) * Mathf.Rad2Deg, 4f, 44f);
                float kickUp = recoilTimer > 0f ? Mathf.Sin((recoilTimer / 0.22f) * Mathf.PI) * 12f : 0f;

                princessBowTransform.localRotation = Quaternion.Slerp(
                    princessBowTransform.localRotation,
                    Quaternion.Euler(pitchDown - kickUp, 0f, -6f),
                    Time.deltaTime * 14f);
            }
        }

        private float GetFlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        private void FindTarget()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, attackRange + 1.5f, scanBuffer);
            float minDistance = float.MaxValue;
            Health best = null;

            for (int i = 0; i < count; i++)
            {
                Collider col = scanBuffer[i];
                if (col == null) continue;

                Health candidate = col.GetComponentInParent<Health>();
                if (candidate == null || candidate.IsDead || !candidate.gameObject.activeInHierarchy) continue;
                if (candidate.team == team) continue;
                if (!gameObject.CompareTag("Untagged") &&
                    (col.CompareTag(gameObject.tag) || col.transform.root.CompareTag(gameObject.tag)))
                {
                    continue;
                }

                float dist = GetFlatDistance(transform.position, candidate.transform.position);
                if (dist <= attackRange && dist < minDistance)
                {
                    minDistance = dist;
                    best = candidate;
                }
            }

            currentTarget = best;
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

            if (isKingTower && defenderAnimator != null && defenderAttackHash != 0)
            {
                defenderAnimator.CrossFadeInFixedTime(defenderAttackHash, 0.08f, 0, 0f);
                kingAttackAnimTimer = 0.55f;
            }

            if (isKingTower)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                if (sh != null)
                {
                    GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    flash.name = "KingCannonFlash";
                    flash.transform.position = spawnPos;
                    flash.transform.localScale = Vector3.one * 0.55f;
                    Destroy(flash.GetComponent<Collider>());
                    Material fm = new Material(sh);
                    fm.SetColor("_BaseColor", new Color(1f, 0.72f, 0.22f));
                    if (fm.HasProperty("_EmissionColor"))
                    {
                        fm.SetColor("_EmissionColor", new Color(1f, 0.52f, 0.12f) * 4.2f);
                        fm.EnableKeyword("_EMISSION");
                    }
                    flash.GetComponent<Renderer>().material = fm;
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

    // Ефект вибуху та уламків при руйнуванні вежі або захисної споруди
    public class TowerDestructionEffect : MonoBehaviour
    {
        public static void Spawn(Vector3 position, bool isKing, Team towerTeam, bool leavePermanentRubble = true)
        {
            GameObject host = new GameObject($"TowerExplosion_{position.x:F0}_{position.z:F0}");
            host.transform.position = position;
            var runner = host.AddComponent<TowerDestructionEffect>();
            runner.StartCoroutine(runner.RunExplosion(position, isKing, towerTeam, leavePermanentRubble));
        }

        private IEnumerator RunExplosion(Vector3 center, bool isKing, Team towerTeam, bool leavePermanentRubble)
        {
            float sizeMult = isKing ? 1.4f : (leavePermanentRubble ? 1.0f : 0.65f);
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");

            GameObject rubbleObj = CreatePermanentRubbleFoundation(center, isKing, towerTeam, sh, isTemporaryBuilding: !leavePermanentRubble);
            if (!leavePermanentRubble && rubbleObj != null)
            {
                StartCoroutine(FadeAndDestroyTemporaryRubble(rubbleObj, 2.2f));
            }

            GameObject fireball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fireball.name = "TowerBlastSphere";
            fireball.transform.SetParent(transform);
            fireball.transform.position = center + Vector3.up * 1.8f;
            Destroy(fireball.GetComponent<Collider>());

            Material blastMat = new Material(sh);
            blastMat.SetColor("_BaseColor", new Color(1f, 0.65f, 0.15f));
            if (blastMat.HasProperty("_EmissionColor"))
            {
                blastMat.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.08f) * 5.5f);
                blastMat.EnableKeyword("_EMISSION");
            }
            fireball.GetComponent<Renderer>().material = blastMat;

            GameObject wave = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wave.name = "TowerShockwave";
            wave.transform.SetParent(transform);
            wave.transform.position = new Vector3(center.x, 0.08f, center.z);
            Destroy(wave.GetComponent<Collider>());
            wave.GetComponent<Renderer>().material = blastMat;

            int debrisCount = 24;
            Transform[] debris = new Transform[debrisCount];
            Vector3[] vel = new Vector3[debrisCount];

            Material stoneMat = new Material(sh);
            stoneMat.SetColor("_BaseColor", new Color(0.42f, 0.40f, 0.37f));

            Material emberMat = new Material(sh);
            emberMat.SetColor("_BaseColor", new Color(1f, 0.45f, 0.1f));
            if (emberMat.HasProperty("_EmissionColor"))
            {
                emberMat.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.05f) * 4.0f);
                emberMat.EnableKeyword("_EMISSION");
            }

            for (int i = 0; i < debrisCount; i++)
            {
                GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chunk.name = "TowerDebris";
                chunk.transform.SetParent(transform);
                chunk.transform.position = center + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.8f, 3.2f), Random.Range(-0.8f, 0.8f));
                chunk.transform.localScale = new Vector3(
                    Random.Range(0.28f, 0.65f) * sizeMult,
                    Random.Range(0.22f, 0.50f) * sizeMult,
                    Random.Range(0.28f, 0.65f) * sizeMult);
                chunk.transform.rotation = Random.rotation;
                Destroy(chunk.GetComponent<Collider>());
                chunk.GetComponent<Renderer>().material = (i % 3 == 0) ? emberMat : stoneMat;

                debris[i] = chunk.transform;
                float ang = (i / (float)debrisCount) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                float spd = Random.Range(3.5f, 8.5f) * sizeMult;
                vel[i] = new Vector3(Mathf.Cos(ang) * spd, Random.Range(5.5f, 11.5f), Mathf.Sin(ang) * spd);
            }

            float duration = 1.25f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                if (fireball != null)
                {
                    if (t < 0.45f)
                    {
                        float p = t / 0.45f;
                        fireball.transform.localScale = Vector3.one * Mathf.Lerp(1.0f, 5.2f * sizeMult, Mathf.Sin(p * Mathf.PI));
                    }
                    else Destroy(fireball);
                }

                if (wave != null)
                {
                    if (t < 0.5f)
                    {
                        float p = t / 0.5f;
                        float r = Mathf.Lerp(1.2f, 7.5f * sizeMult, p);
                        wave.transform.localScale = new Vector3(r, 0.06f * (1f - p), r);
                    }
                    else Destroy(wave);
                }

                for (int i = 0; i < debrisCount; i++)
                {
                    if (debris[i] == null) continue;
                    vel[i].y -= 20f * Time.deltaTime;
                    debris[i].position += vel[i] * Time.deltaTime;
                    if (debris[i].position.y < -0.35f)
                    {
                        Vector3 p = debris[i].position;
                        p.y = -0.35f;
                        debris[i].position = p;
                        vel[i].y = Mathf.Abs(vel[i].y) * 0.3f;
                        vel[i].x *= 0.65f;
                        vel[i].z *= 0.65f;
                    }
                    debris[i].Rotate(180f * Time.deltaTime, 220f * Time.deltaTime, 90f * Time.deltaTime);
                }

                yield return null;
            }

            Destroy(gameObject, leavePermanentRubble ? 0.5f : 2.5f);
        }

        private IEnumerator FadeAndDestroyTemporaryRubble(GameObject rubbleRoot, float delay)
        {
            yield return new WaitForSeconds(delay * 0.65f);
            float sinkDuration = delay * 0.35f;
            float t = 0f;
            Vector3 startPos = rubbleRoot != null ? rubbleRoot.transform.position : Vector3.zero;
            Vector3 startScale = rubbleRoot != null ? rubbleRoot.transform.localScale : Vector3.one;
            while (t < sinkDuration && rubbleRoot != null)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / sinkDuration);
                rubbleRoot.transform.position = startPos + Vector3.down * (0.45f * k);
                rubbleRoot.transform.localScale = Vector3.Lerp(startScale, Vector3.zero, k);
                yield return null;
            }
            if (rubbleRoot != null) Destroy(rubbleRoot);
        }

        private static GameObject CreatePermanentRubbleFoundation(Vector3 center, bool isKing, Team towerTeam, Shader sh, bool isTemporaryBuilding = false)
        {
            GameObject rubbleRoot = new GameObject(isTemporaryBuilding ? "TemporaryCannonWreckage" : "RuinedTowerFoundation");
            rubbleRoot.transform.position = new Vector3(center.x, -0.45f, center.z);

            Material darkStone = new Material(sh);
            darkStone.SetColor("_BaseColor", isTemporaryBuilding ? new Color(0.36f, 0.25f, 0.16f) : new Color(0.26f, 0.24f, 0.22f));

            Material teamBannerMat = new Material(sh);
            teamBannerMat.SetColor("_BaseColor", towerTeam == Team.Player
                ? new Color(0.15f, 0.45f, 0.85f)
                : new Color(0.85f, 0.20f, 0.15f));

            float baseRadius = isKing ? 2.6f : (isTemporaryBuilding ? 1.15f : 2.0f);
            int blockCount = isTemporaryBuilding ? 4 : 7;

            GameObject crater = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            crater.name = "CraterBase";
            crater.transform.SetParent(rubbleRoot.transform, false);
            crater.transform.localPosition = new Vector3(0, 0.04f, 0);
            crater.transform.localScale = new Vector3(baseRadius, 0.05f, baseRadius);
            Destroy(crater.GetComponent<Collider>());
            crater.GetComponent<Renderer>().material = darkStone;

            for (int i = 0; i < blockCount; i++)
            {
                GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = $"RubbleStone_{i}";
                block.transform.SetParent(rubbleRoot.transform, false);
                float ang = i * (Mathf.PI * 2f / blockCount);
                float r = baseRadius * 0.36f;
                block.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, 0.16f, Mathf.Sin(ang) * r);
                block.transform.localRotation = Quaternion.Euler(Random.Range(-22f, 22f), i * 50f, Random.Range(-18f, 18f));
                block.transform.localScale = isTemporaryBuilding ? new Vector3(0.32f, 0.18f, 0.26f) : new Vector3(0.55f, 0.35f, 0.45f);
                Destroy(block.GetComponent<Collider>());
                block.GetComponent<Renderer>().material = (i == 0) ? teamBannerMat : darkStone;
            }
            return rubbleRoot;
        }
    }
}
