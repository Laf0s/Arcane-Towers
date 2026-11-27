using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    public class SpellEffect : MonoBehaviour
    {
        [Header("Параметри заклинання")]
        public SpellType spellType = SpellType.Damage;
        public float radius = 3.5f;
        public float power = 180f;
        public Team casterTeam = Team.Player;
        public float duration = 2.8f;

        [Header("Візуальний ефект")]
        public GameObject vfxPrefab;

        private readonly Collider[] hitBuffer = new Collider[40];

        public void Cast(Vector3 center, Team team, SpellType type, float spellRadius, float spellPower)
        {
            casterTeam = team;
            spellType = type;
            radius = spellRadius;
            power = spellPower;
            transform.position = center;

            if (spellType == SpellType.Damage)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("fireball", center);
                StartCoroutine(ExecuteFireballSequence(center));
            }
            else
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySound("heal", center);
                ApplyEffect(center);
                StartCoroutine(ExecuteHealSequence(center));
            }

            Destroy(gameObject, duration);
        }

        private void ApplyEffect(Vector3 center)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;

            int count = Physics.OverlapSphereNonAlloc(center, radius, hitBuffer);
            HashSet<Health> processed = new HashSet<Health>();

            for (int i = 0; i < count; i++)
            {
                Collider col = hitBuffer[i];
                if (col == null) continue;

                Health target = col.GetComponentInParent<Health>();
                if (target == null || target.IsDead || !processed.Add(target)) continue;

                if (spellType == SpellType.Damage)
                {
                    if (target.team != casterTeam) target.TakeDamage(power, casterTeam);
                }
                else if (spellType == SpellType.Heal)
                {
                    if (target.team == casterTeam && !target.isBuilding) target.Heal(power);
                }
            }
        }

        private IEnumerator ExecuteFireballSequence(Vector3 center)
        {
            GameObject targetRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            targetRing.name = "FireballTargetRing";
            targetRing.transform.position = new Vector3(center.x, 0.04f, center.z);
            targetRing.transform.localScale = new Vector3(radius * 2f, 0.015f, radius * 2f);
            Destroy(targetRing.GetComponent<Collider>());
            targetRing.GetComponent<Renderer>().material = CreateTransparentMaterial(new Color(1f, 0.35f, 0.05f, 0.35f));

            // Падіння метеора з неба
            GameObject meteor = new GameObject("FireballMeteor");
            Vector3 startPos = center + new Vector3((casterTeam == Team.Player) ? -1.8f : 1.8f, 12.5f, (casterTeam == Team.Player) ? -3.5f : 3.5f);
            Vector3 endPos = center + Vector3.up * 0.35f;
            meteor.transform.position = startPos;

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.transform.SetParent(meteor.transform, false);
            core.transform.localScale = Vector3.one * 1.35f;
            Destroy(core.GetComponent<Collider>());
            core.GetComponent<Renderer>().material = CreateEmissiveMaterial(new Color(1f, 0.85f, 0.25f), new Color(1f, 0.55f, 0.1f) * 4.5f);

            GameObject outerFlame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            outerFlame.transform.SetParent(meteor.transform, false);
            outerFlame.transform.localScale = Vector3.one * 1.85f;
            Destroy(outerFlame.GetComponent<Collider>());
            outerFlame.GetComponent<Renderer>().material = CreateTransparentMaterial(new Color(1f, 0.28f, 0.04f, 0.55f));

            TrailRenderer trail = meteor.AddComponent<TrailRenderer>();
            trail.time = 0.22f;
            trail.startWidth = 1.3f;
            trail.endWidth = 0.1f;
            trail.material = CreateEmissiveMaterial(new Color(1f, 0.45f, 0.08f), new Color(1f, 0.35f, 0.05f) * 3.5f);

            Light meteorLight = meteor.AddComponent<Light>();
            meteorLight.type = LightType.Point;
            meteorLight.color = new Color(1f, 0.5f, 0.1f);
            meteorLight.range = 9f;
            meteorLight.intensity = 4.5f;

            float fallDur = 0.30f;
            float elapsed = 0f;
            while (elapsed < fallDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fallDur);
                meteor.transform.position = Vector3.Lerp(startPos, endPos, t * t);
                yield return null;
            }

            if (meteor != null) Destroy(meteor);
            if (targetRing != null) Destroy(targetRing);

            ApplyEffect(center);

            if (vfxPrefab != null)
            {
                GameObject vfxInstance = Instantiate(vfxPrefab, center + Vector3.up * 0.4f, Quaternion.identity);
                vfxInstance.transform.localScale = Vector3.one * 2.2f;
                Destroy(vfxInstance, 2.2f);
            }

            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "ExplosionDome";
            dome.transform.position = center + Vector3.up * 0.2f;
            Destroy(dome.GetComponent<Collider>());
            dome.GetComponent<Renderer>().material = CreateEmissiveMaterial(new Color(1f, 0.65f, 0.15f), new Color(1f, 0.4f, 0.05f) * 5.0f);

            GameObject shockwave = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shockwave.name = "ShockwaveRing";
            shockwave.transform.position = new Vector3(center.x, 0.08f, center.z);
            Destroy(shockwave.GetComponent<Collider>());
            shockwave.GetComponent<Renderer>().material = CreateEmissiveMaterial(new Color(1f, 0.35f, 0.05f), new Color(1f, 0.3f, 0.02f) * 3.5f);

            GameObject scorch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            scorch.name = "ScorchCrater";
            scorch.transform.position = new Vector3(center.x, 0.02f, center.z);
            scorch.transform.localScale = new Vector3(radius * 1.75f, 0.01f, radius * 1.75f);
            Destroy(scorch.GetComponent<Collider>());
            scorch.GetComponent<Renderer>().material = CreateTransparentMaterial(new Color(0.12f, 0.08f, 0.05f, 0.65f));
            Destroy(scorch, 2.2f);

            int emberCount = 18;
            Transform[] embers = new Transform[emberCount];
            Vector3[] velocities = new Vector3[emberCount];
            Material emberMat = CreateEmissiveMaterial(new Color(1f, 0.75f, 0.2f), new Color(1f, 0.45f, 0.05f) * 4.0f);

            for (int i = 0; i < emberCount; i++)
            {
                GameObject e = GameObject.CreatePrimitive(PrimitiveType.Cube);
                e.name = "FireEmber";
                e.transform.position = center + Vector3.up * 0.4f;
                e.transform.localScale = Vector3.one * Random.Range(0.18f, 0.36f);
                e.transform.rotation = Random.rotation;
                Destroy(e.GetComponent<Collider>());
                e.GetComponent<Renderer>().material = emberMat;
                embers[i] = e.transform;

                float angle = (i / (float)emberCount) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                float hSpeed = Random.Range(3.5f, 8.5f);
                velocities[i] = new Vector3(Mathf.Cos(angle) * hSpeed, Random.Range(4.5f, 9.5f), Mathf.Sin(angle) * hSpeed);
                Destroy(e, 0.95f);
            }

            float blastDur = 0.45f;
            float bt = 0f;
            while (bt < blastDur)
            {
                bt += Time.deltaTime;
                float p = Mathf.Clamp01(bt / blastDur);

                if (dome != null)
                {
                    dome.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, radius * 1.85f, Mathf.Sin(p * Mathf.PI));
                }

                if (shockwave != null)
                {
                    float ringScale = Mathf.Lerp(0.5f, radius * 2.3f, p);
                    shockwave.transform.localScale = new Vector3(ringScale, 0.04f * (1f - p), ringScale);
                }

                for (int i = 0; i < emberCount; i++)
                {
                    if (embers[i] == null) continue;
                    velocities[i].y -= 18f * Time.deltaTime;
                    embers[i].position += velocities[i] * Time.deltaTime;
                    if (embers[i].position.y < 0.1f)
                    {
                        Vector3 pos = embers[i].position;
                        pos.y = 0.1f;
                        embers[i].position = pos;
                        velocities[i].y = Mathf.Abs(velocities[i].y) * 0.35f;
                    }
                    embers[i].Rotate(240f * Time.deltaTime, 180f * Time.deltaTime, 0f);
                }

                yield return null;
            }

            if (dome != null) Destroy(dome);
            if (shockwave != null) Destroy(shockwave);
        }

        private IEnumerator ExecuteHealSequence(Vector3 center)
        {
            if (vfxPrefab != null)
            {
                GameObject vfxInstance = Instantiate(vfxPrefab, center + Vector3.up * 0.15f, Quaternion.identity);
                vfxInstance.transform.localScale = Vector3.one * 1.65f;
                Destroy(vfxInstance, duration);
            }

            GameObject aura = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            aura.name = "HealAuraDisc";
            aura.transform.position = new Vector3(center.x, 0.05f, center.z);
            aura.transform.localScale = new Vector3(radius * 2f, 0.025f, radius * 2f);
            Destroy(aura.GetComponent<Collider>());
            aura.GetComponent<Renderer>().material = CreateTransparentMaterial(new Color(0.15f, 0.98f, 0.45f, 0.38f));

            int moteCount = 14;
            Transform[] motes = new Transform[moteCount];
            Material moteMat = CreateEmissiveMaterial(new Color(0.25f, 1.0f, 0.55f), new Color(0.2f, 1.0f, 0.45f) * 3.5f);
            for (int i = 0; i < moteCount; i++)
            {
                GameObject m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                m.name = "HealMote";
                float ang = (i / (float)moteCount) * Mathf.PI * 2f;
                float r = Random.Range(0.4f, radius * 0.88f);
                m.transform.position = center + new Vector3(Mathf.Cos(ang) * r, Random.Range(0.1f, 0.6f), Mathf.Sin(ang) * r);
                m.transform.localScale = Vector3.one * 0.24f;
                Destroy(m.GetComponent<Collider>());
                m.GetComponent<Renderer>().material = moteMat;
                motes[i] = m.transform;
                Destroy(m, 1.6f);
            }

            float dur = 1.6f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                for (int i = 0; i < moteCount; i++)
                {
                    if (motes[i] != null)
                    {
                        motes[i].position += Vector3.up * (1.8f * Time.deltaTime);
                        motes[i].localScale = Vector3.one * (0.24f * (1f - t / dur));
                    }
                }
                yield return null;
            }

            if (aura != null) Destroy(aura);
        }

        private static Material CreateEmissiveMaterial(Color baseColor, Color emissionColor)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Sprites/Default");

            Material mat = new Material(sh);
            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emissionColor);
                mat.EnableKeyword("_EMISSION");
            }
            return mat;
        }

        private static Material CreateTransparentMaterial(Color color)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Sprites/Default");

            Material mat = new Material(sh);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1);
            mat.SetFloat("_Blend", 0);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = (spellType == SpellType.Damage) ? Color.red : Color.green;
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
