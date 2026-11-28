using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Окремий будівник процедурного спорядження та аксесуарів юнітів (SRP, із кешуванням матеріалів через MaterialCache)
    public class UnitEquipmentRefs
    {
        public Transform archerHoodRoot;
        public Transform mageStaffOrbVisual;
        public Transform mageStaffRingVisual;
        public Transform knightCapeVisual;
        public Transform barbarianHornsVisual;
        public Transform golemEyesVisual;
    }

    public static class UnitEquipmentBuilder
    {
        public static UnitEquipmentRefs BuildEquipment(
            Transform unitRoot,
            Team team,
            bool isArcher,
            bool isGolem,
            bool isFlying,
            Transform headBone,
            Transform spineBone,
            Transform staffBone,
            Transform archerBowVisual,
            Renderer spearRendererToHide,
            Renderer shieldRendererToHide,
            List<Transform> droneRotors,
            UnitCombat combat)
        {
            UnitEquipmentRefs refs = new UnitEquipmentRefs();
            if (unitRoot == null || MaterialCache.GetLitShader() == null) return refs;

            Color teamCol = (team == Team.Player) ? new Color(0.15f, 0.56f, 0.98f) : new Color(0.94f, 0.20f, 0.16f);
            Color glowCol = (team == Team.Player) ? new Color(0.22f, 0.86f, 1.0f) : new Color(1.0f, 0.36f, 0.14f);
            string rootName = unitRoot.gameObject.name;

            if (isArcher)
            {
                if (spearRendererToHide != null) spearRendererToHide.enabled = false;
                if (shieldRendererToHide != null) shieldRendererToHide.enabled = false;

                if (archerBowVisual != null)
                {
                    archerBowVisual.localScale = Vector3.one * 0.94f;
                    if (combat != null) combat.shotPoint = archerBowVisual;
                }

                if (headBone != null)
                {
                    GameObject hoodHolder = new GameObject("ArcherRangerHood");
                    hoodHolder.transform.SetParent(unitRoot, false);
                    refs.archerHoodRoot = hoodHolder.transform;

                    Material hoodMat = MaterialCache.GetLit(teamCol, Color.black, 0.2f);
                    Material goldMat = MaterialCache.GetLit(new Color(0.96f, 0.80f, 0.24f), Color.black, 0.55f);

                    GameObject cowl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    cowl.name = "RangerCowl";
                    cowl.transform.SetParent(hoodHolder.transform, false);
                    cowl.transform.localPosition = new Vector3(0f, 0.08f, -0.055f);
                    cowl.transform.localScale = new Vector3(0.31f, 0.28f, 0.30f);
                    Object.Destroy(cowl.GetComponent<Collider>());
                    if (hoodMat != null) cowl.GetComponent<Renderer>().sharedMaterial = hoodMat;

                    GameObject browBand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    browBand.name = "RangerBrowBand";
                    browBand.transform.SetParent(hoodHolder.transform, false);
                    browBand.transform.localPosition = new Vector3(0f, 0.11f, 0.0f);
                    browBand.transform.localScale = new Vector3(0.28f, 0.024f, 0.28f);
                    Object.Destroy(browBand.GetComponent<Collider>());
                    if (goldMat != null) browBand.GetComponent<Renderer>().sharedMaterial = goldMat;
                }
            }

            if (staffBone != null)
            {
                GameObject orbRoot = new GameObject("MageStaffOrb");
                orbRoot.transform.SetParent(unitRoot, false);
                refs.mageStaffOrbVisual = orbRoot.transform;

                Material fireMat = MaterialCache.GetLit(new Color(1f, 0.55f, 0.12f), new Color(1f, 0.38f, 0.06f) * 4.2f, 0.4f);
                Material goldMat = MaterialCache.GetLit(new Color(1f, 0.84f, 0.25f), new Color(1f, 0.72f, 0.15f) * 1.8f, 0.6f);

                GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "FireCore";
                core.transform.SetParent(orbRoot.transform, false);
                core.transform.localScale = Vector3.one * 0.24f;
                Object.Destroy(core.GetComponent<Collider>());
                if (fireMat != null) core.GetComponent<Renderer>().sharedMaterial = fireMat;

                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "ArcaneHaloRing";
                ring.transform.SetParent(orbRoot.transform, false);
                ring.transform.localScale = new Vector3(0.40f, 0.015f, 0.40f);
                Object.Destroy(ring.GetComponent<Collider>());
                if (goldMat != null) ring.GetComponent<Renderer>().sharedMaterial = goldMat;
                refs.mageStaffRingVisual = ring.transform;

                if (combat != null) combat.shotPoint = orbRoot.transform;
            }

            if (rootName.Contains("Warrior") && spineBone != null)
            {
                GameObject capePivot = new GameObject("KnightRoyalCape");
                capePivot.transform.SetParent(unitRoot, false);
                refs.knightCapeVisual = capePivot.transform;

                Material capeMat = MaterialCache.GetLit(teamCol, Color.black, 0.2f);
                Material trimMat = MaterialCache.GetLit(new Color(0.96f, 0.80f, 0.24f), Color.black, 0.55f);

                GameObject cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cloth.name = "CapeCloth";
                cloth.transform.SetParent(capePivot.transform, false);
                cloth.transform.localPosition = new Vector3(0f, -0.35f, -0.03f);
                cloth.transform.localScale = new Vector3(0.50f, 0.70f, 0.042f);
                Object.Destroy(cloth.GetComponent<Collider>());
                if (capeMat != null) cloth.GetComponent<Renderer>().sharedMaterial = capeMat;

                GameObject goldHem = GameObject.CreatePrimitive(PrimitiveType.Cube);
                goldHem.name = "CapeGoldHem";
                goldHem.transform.SetParent(capePivot.transform, false);
                goldHem.transform.localPosition = new Vector3(0f, -0.69f, -0.03f);
                goldHem.transform.localScale = new Vector3(0.52f, 0.055f, 0.052f);
                Object.Destroy(goldHem.GetComponent<Collider>());
                if (trimMat != null) goldHem.GetComponent<Renderer>().sharedMaterial = trimMat;
            }

            if (rootName.Contains("Barbarian") && headBone != null)
            {
                GameObject helmRoot = new GameObject("BarbarianWarHelm");
                helmRoot.transform.SetParent(unitRoot, false);
                refs.barbarianHornsVisual = helmRoot.transform;

                Material hornMat = MaterialCache.GetLit(new Color(0.94f, 0.90f, 0.78f), Color.black, 0.25f);
                Material bandMat = MaterialCache.GetLit(teamCol, Color.black, 0.25f);

                GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                band.transform.SetParent(helmRoot.transform, false);
                band.transform.localScale = new Vector3(0.29f, 0.038f, 0.29f);
                Object.Destroy(band.GetComponent<Collider>());
                if (bandMat != null) band.GetComponent<Renderer>().sharedMaterial = bandMat;

                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject horn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    horn.name = $"VikingHorn_{side}";
                    horn.transform.SetParent(helmRoot.transform, false);
                    horn.transform.localPosition = new Vector3(side * 0.19f, 0.07f, 0.01f);
                    horn.transform.localRotation = Quaternion.Euler(10f, 0f, -side * 48f);
                    horn.transform.localScale = new Vector3(0.058f, 0.14f, 0.058f);
                    Object.Destroy(horn.GetComponent<Collider>());
                    if (hornMat != null) horn.GetComponent<Renderer>().sharedMaterial = hornMat;
                }
            }

            if (isGolem && headBone != null)
            {
                GameObject eyesRoot = new GameObject("GolemRuneEyes");
                eyesRoot.transform.SetParent(unitRoot, false);
                refs.golemEyesVisual = eyesRoot.transform;

                Material eyeMat = MaterialCache.GetLit(glowCol, glowCol * 4.5f, 0.6f);
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    eye.transform.SetParent(eyesRoot.transform, false);
                    eye.transform.localPosition = new Vector3(side * 0.13f, 0.03f, 0.21f);
                    eye.transform.localScale = new Vector3(0.085f, 0.050f, 0.055f);
                    Object.Destroy(eye.GetComponent<Collider>());
                    if (eyeMat != null) eye.GetComponent<Renderer>().sharedMaterial = eyeMat;
                }
            }

            if (isFlying && droneRotors != null && droneRotors.Count > 0)
            {
                Material jetMat = MaterialCache.GetLit(glowCol, glowCol * 3.8f, 0.5f);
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
                        Object.Destroy(jet.GetComponent<Collider>());
                        if (jetMat != null) jet.GetComponent<Renderer>().sharedMaterial = jetMat;
                    }
                }
            }

            return refs;
        }
    }
}
