using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Будівник візуальних елементів, захисників даху, ліхтарів та підсвічування башт (SRP)
    public class TowerVisualState
    {
        public Transform defenderRoot;
        public Animator defenderAnimator;
        public int defenderIdleHash;
        public int defenderAttackHash;
        public Vector3 defenderInitialLocalPos;

        public Transform kingCannonTransform;
        public Vector3 kingCannonAwakePos;
        public Transform resolvedShotPoint;

        public Transform princessBowTransform;
        public Transform princessNockedArrow;
        public Vector3 princessArrowBaseLocalPos;

        public Light towerWarmPointLight;
        public Material towerWindowMat;
        public Material towerTeamGlowMat;
        public readonly List<GameObject> towerTorchFlames = new List<GameObject>();
    }

    public static class TowerVisualBuilder
    {
        public static TowerVisualState BuildAll(Tower tower)
        {
            TowerVisualState state = new TowerVisualState();
            if (tower == null) return state;

            Shader litShader = MaterialCache.GetLitShader();
            if (litShader == null) return state;

            Transform root = tower.transform;
            Team team = tower.team;
            bool isKing = tower.isKingTower;

            ApplyStoneMaterials(root, team, litShader);

            Color teamBaseCol = (team == Team.Player) ? new Color(0.10f, 0.48f, 0.98f) : new Color(0.92f, 0.16f, 0.16f);
            state.towerTeamGlowMat = CreateInstanceLitMat(litShader, teamBaseCol, teamBaseCol * 1.45f, 0.45f);

            string[] teamPartNames = { "TowerTeamBaseRing", "TowerTeamBelt", "WallShield_0", "WallShield_1", "WallShield_2", "KingTurretBase" };
            for (int i = 0; i < teamPartNames.Length; i++)
            {
                Transform part = root.Find(teamPartNames[i]);
                if (part != null && part.TryGetComponent<Renderer>(out var pr))
                {
                    pr.sharedMaterial = state.towerTeamGlowMat;
                }
            }

            SetupDefenderAndWeapons(root, team, isKing, litShader, teamBaseCol, state);
            BuildLanternsAndWindows(root, team, isKing, tower.towerLightIntensity, litShader, state);
            return state;
        }

        public static void ApplyLightingMode(TowerVisualState state, Team team, float lightIntensity, bool evening)
        {
            if (state == null) return;

            if (state.towerWarmPointLight != null)
            {
                state.towerWarmPointLight.enabled = evening;
                state.towerWarmPointLight.intensity = lightIntensity;
            }

            if (state.towerWindowMat != null && state.towerWindowMat.HasProperty("_EmissionColor"))
            {
                Color winEmis = evening
                    ? new Color(1.0f, 0.64f, 0.16f) * 3.8f
                    : new Color(1.0f, 0.78f, 0.35f) * 0.45f;
                state.towerWindowMat.SetColor("_EmissionColor", winEmis);
                state.towerWindowMat.EnableKeyword("_EMISSION");
            }

            if (state.towerTeamGlowMat != null && state.towerTeamGlowMat.HasProperty("_EmissionColor"))
            {
                Color teamCol = (team == Team.Player) ? new Color(0.12f, 0.56f, 1.0f) : new Color(1.0f, 0.22f, 0.16f);
                state.towerTeamGlowMat.SetColor("_EmissionColor", teamCol * (evening ? 1.55f : 0.35f));
                state.towerTeamGlowMat.EnableKeyword("_EMISSION");
            }

            for (int i = 0; i < state.towerTorchFlames.Count; i++)
            {
                if (state.towerTorchFlames[i] != null) state.towerTorchFlames[i].SetActive(evening);
            }
        }

        private static void ApplyStoneMaterials(Transform root, Team team, Shader litShader)
        {
            Texture2D stoneTex = Resources.Load<Texture2D>("Textures/synty_stone_tex");
            Transform towerModel = root.Find("Model");
            if (towerModel == null || stoneTex == null) return;

            Material stoneMat = new Material(litShader);
            Color stoneTint = (team == Team.Player) ? new Color(0.92f, 0.96f, 1.0f) : new Color(1.0f, 0.88f, 0.85f);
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

        private static void SetupDefenderAndWeapons(
            Transform root, Team team, bool isKing, Shader litShader, Color teamBaseCol, TowerVisualState state)
        {
            state.defenderRoot = root.Find(isKing ? "KingPawnDefender" : "TowerArcherDefender");
            if (state.defenderRoot == null) return;

            state.defenderInitialLocalPos = state.defenderRoot.localPosition;
            state.defenderAnimator = state.defenderRoot.GetComponentInChildren<Animator>(true);
            if (state.defenderAnimator != null)
            {
                RuntimeAnimatorController cleanCtrl = Resources.Load<RuntimeAnimatorController>(
                    isKing ? "Animators/Tower_King_Clean" : "Animators/Tower_Princess_Clean");
                if (cleanCtrl != null) state.defenderAnimator.runtimeAnimatorController = cleanCtrl;

                state.defenderAnimator.enabled = true;
                state.defenderAnimator.applyRootMotion = false;
                state.defenderAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                state.defenderIdleHash = Animator.StringToHash(isKing ? "Idle_SwordShield" : "Idle");
                state.defenderAttackHash = Animator.StringToHash(isKing ? "NormalAttack01_SwordShield" : "Idle");

                if (state.defenderAnimator.HasState(0, state.defenderIdleHash))
                {
                    state.defenderAnimator.Play(state.defenderIdleHash, 0, Random.Range(0f, 0.8f));
                    state.defenderAnimator.Update(0.02f);
                }
            }

            Transform[] childTransforms = state.defenderRoot.GetComponentsInChildren<Transform>(true);
            Transform rightHandBone = null;
            for (int i = 0; i < childTransforms.Length; i++)
            {
                Transform ct = childTransforms[i];
                if (ct == null || ct == state.defenderRoot) continue;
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
                    if (!ln.Contains("hand") && !ln.Contains("arm")) ct.gameObject.SetActive(false);
                }
            }

            Texture2D defenderTex = Resources.Load<Texture2D>(isKing ? "Textures/king_hero_tex" : "Textures/princess_archer_tex");
            if (defenderTex != null)
            {
                Color charTint = (team == Team.Player) ? new Color(0.90f, 0.96f, 1.0f) : new Color(1.0f, 0.78f, 0.74f);
                Material charMat = new Material(litShader);
                charMat.SetColor("_BaseColor", charTint);
                if (charMat.HasProperty("_BaseMap")) charMat.SetTexture("_BaseMap", defenderTex);
                if (charMat.HasProperty("_MainTex")) charMat.SetTexture("_MainTex", defenderTex);
                if (charMat.HasProperty("_Smoothness")) charMat.SetFloat("_Smoothness", 0.25f);

                SkinnedMeshRenderer[] skinned = state.defenderRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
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

            Material goldMat = MaterialCache.GetLit(new Color(0.98f, 0.80f, 0.24f), new Color(0.98f, 0.76f, 0.20f) * 0.55f, 0.65f);
            Material gemMat = MaterialCache.GetLit(teamBaseCol, teamBaseCol * 2.8f, 0.75f);

            if (isKing)
            {
                state.kingCannonTransform = root.Find("KingRoyalCannon");
                if (state.kingCannonTransform != null)
                {
                    state.kingCannonAwakePos = new Vector3(0f, 4.17f, 0.62f);
                    state.resolvedShotPoint = state.kingCannonTransform.Find("CannonSilverMuzzle") ?? state.kingCannonTransform;
                }

                Transform crown = state.defenderRoot.Find("KingGoldenCrown");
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
                        Object.Destroy(spike.GetComponent<Collider>());
                        if (goldMat != null) spike.GetComponent<Renderer>().sharedMaterial = goldMat;
                    }

                    GameObject jewel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    jewel.name = "CrownJewel";
                    jewel.transform.SetParent(crown, false);
                    jewel.transform.localPosition = new Vector3(0f, 0.25f, 0.50f);
                    jewel.transform.localScale = new Vector3(0.26f, 0.55f, 0.20f);
                    Object.Destroy(jewel.GetComponent<Collider>());
                    if (gemMat != null) jewel.GetComponent<Renderer>().sharedMaterial = gemMat;
                }

                if (state.defenderRoot.Find("KingRoyalScepter") == null)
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
                        scepterPivot.transform.SetParent(state.defenderRoot, false);
                        scepterPivot.transform.localPosition = new Vector3(0.34f, 0.92f, 0.20f);
                        scepterPivot.transform.localRotation = Quaternion.Euler(14f, 0f, -8f);
                    }

                    GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    shaft.name = "ScepterShaft";
                    shaft.transform.SetParent(scepterPivot.transform, false);
                    shaft.transform.localPosition = new Vector3(0f, 0.26f, 0f);
                    shaft.transform.localScale = new Vector3(0.052f, 0.48f, 0.052f);
                    Object.Destroy(shaft.GetComponent<Collider>());
                    if (goldMat != null) shaft.GetComponent<Renderer>().sharedMaterial = goldMat;

                    GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    orb.name = "ScepterOrb";
                    orb.transform.SetParent(scepterPivot.transform, false);
                    orb.transform.localPosition = new Vector3(0f, 0.78f, 0f);
                    orb.transform.localScale = Vector3.one * 0.19f;
                    Object.Destroy(orb.GetComponent<Collider>());
                    if (gemMat != null) orb.GetComponent<Renderer>().sharedMaterial = gemMat;
                }
            }
            else
            {
                if (state.defenderRoot.Find("PrincessCirclet") == null)
                {
                    GameObject circlet = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    circlet.name = "PrincessCirclet";
                    circlet.transform.SetParent(state.defenderRoot, false);
                    circlet.transform.localPosition = new Vector3(0f, 1.66f, 0.01f);
                    circlet.transform.localScale = new Vector3(0.30f, 0.035f, 0.30f);
                    Object.Destroy(circlet.GetComponent<Collider>());
                    if (goldMat != null) circlet.GetComponent<Renderer>().sharedMaterial = goldMat;
                }

                state.princessBowTransform = state.defenderRoot.Find("PrincessBow");
                if (state.princessBowTransform != null)
                {
                    state.princessBowTransform.localPosition = new Vector3(0f, 1.16f, 0.42f);
                    state.princessBowTransform.localRotation = Quaternion.Euler(14f, 0f, -6f);
                    state.princessBowTransform.localScale = Vector3.one * 1.05f;
                    state.resolvedShotPoint = state.princessBowTransform;
                    state.princessNockedArrow = state.princessBowTransform.Find("NockedArrow");
                    if (state.princessNockedArrow != null)
                    {
                        state.princessArrowBaseLocalPos = state.princessNockedArrow.localPosition;
                    }
                }
            }
        }

        private static void BuildLanternsAndWindows(
            Transform root, Team team, bool isKing, float lightIntensity, Shader litShader, TowerVisualState state)
        {
            if (root.Find("TowerIlluminationRig") != null) return;

            GameObject rig = new GameObject("TowerIlluminationRig");
            rig.transform.SetParent(root, false);

            float rScale = isKing ? 1.25f : 1.0f;
            float roofY = isKing ? 3.55f : 2.85f;

            state.towerWindowMat = CreateInstanceLitMat(
                litShader, new Color(1.0f, 0.78f, 0.28f), new Color(1.0f, 0.62f, 0.14f) * 3.6f, 0.75f);
            Material frameMat = MaterialCache.GetLit(new Color(0.18f, 0.20f, 0.26f), Color.black, 0.4f);
            Material flameMat = MaterialCache.GetLit(new Color(1.0f, 0.58f, 0.12f), new Color(1.0f, 0.48f, 0.08f) * 4.2f, 0.2f);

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
                Object.Destroy(frame.GetComponent<Collider>());
                if (frameMat != null) frame.GetComponent<Renderer>().sharedMaterial = frameMat;

                GameObject pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pane.name = $"TowerWindowGlow_{i}";
                pane.transform.SetParent(frame.transform, false);
                pane.transform.localPosition = new Vector3(0f, 0f, 0.25f);
                pane.transform.localScale = new Vector3(0.72f, 0.78f, 0.65f);
                Object.Destroy(pane.GetComponent<Collider>());
                pane.GetComponent<Renderer>().sharedMaterial = state.towerWindowMat;
            }

            state.towerTorchFlames.Clear();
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
                Object.Destroy(bracket.GetComponent<Collider>());
                if (frameMat != null) bracket.GetComponent<Renderer>().sharedMaterial = frameMat;

                GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                flame.name = $"TowerSconceFlame_{i}";
                flame.transform.SetParent(bracket.transform, false);
                flame.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                flame.transform.localScale = new Vector3(2.4f, 3.6f, 2.4f);
                Object.Destroy(flame.GetComponent<Collider>());
                if (flameMat != null) flame.GetComponent<Renderer>().sharedMaterial = flameMat;
                state.towerTorchFlames.Add(flame);
            }

            GameObject lightObj = new GameObject("TowerWarmAuraLight");
            lightObj.transform.SetParent(rig.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, roofY + 1.45f, 1.15f);
            state.towerWarmPointLight = lightObj.AddComponent<Light>();
            state.towerWarmPointLight.type = LightType.Point;
            state.towerWarmPointLight.color = (team == Team.Player)
                ? new Color(0.88f, 0.78f, 0.55f)
                : new Color(1.0f, 0.65f, 0.38f);
            state.towerWarmPointLight.range = isKing ? 10.5f : 8.5f;
            state.towerWarmPointLight.intensity = lightIntensity;
            state.towerWarmPointLight.shadows = LightShadows.None;
        }

        private static Material CreateInstanceLitMat(Shader sh, Color baseCol, Color emissionCol, float smoothness)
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
    }
}
