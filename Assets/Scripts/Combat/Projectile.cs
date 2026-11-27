using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    public class Projectile : MonoBehaviour
    {
        [Header("Параметри польоту")]
        public float speed = 12.0f;
        public float maxLifetime = 4.0f;
        public float splashRadius = 0f;
        public GameObject hitVfxPrefab;

        private Health target;
        private Vector3 targetLastPos;
        private float damage;
        private Team sourceTeam;
        private float timer;

        private void Awake()
        {
            EnsureMaterialsValid();
        }

        public void Initialize(Health targetHealth, float damageAmount, Team fromTeam, float aoeRadius = 0f)
        {
            target = targetHealth;
            damage = damageAmount;
            sourceTeam = fromTeam;
            if (aoeRadius > 0f) splashRadius = aoeRadius;

            if (target != null)
            {
                targetLastPos = target.transform.position + Vector3.up * 1.0f;
            }

            EnsureMaterialsValid();
        }

        private void EnsureMaterialsValid()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (sh == null) return;

            bool isArrow = gameObject.name.Contains("Arrow");
            bool isPlasma = gameObject.name.Contains("MagicOrb") || gameObject.name.Contains("Plasma");
            bool isFireOrb = splashRadius > 0.1f || gameObject.name.Contains("Mage") || gameObject.name.Contains("Fire");

            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r is TrailRenderer tr)
                {
                    if (tr.sharedMaterial == null || tr.sharedMaterial.shader == null || tr.sharedMaterial.shader.name.Contains("InternalError"))
                    {
                        Material tMat = new Material(sh);
                        Color tCol = isArrow ? new Color(1.0f, 0.92f, 0.65f)
                                   : isPlasma ? new Color(0.20f, 0.88f, 1.0f)
                                   : isFireOrb ? new Color(1.0f, 0.42f, 0.10f)
                                   : new Color(1.0f, 0.68f, 0.22f);
                        tMat.SetColor("_BaseColor", tCol);
                        if (tMat.HasProperty("_EmissionColor"))
                        {
                            tMat.SetColor("_EmissionColor", tCol * 2.5f);
                            tMat.EnableKeyword("_EMISSION");
                        }
                        tr.material = tMat;
                    }
                    continue;
                }

                if (r.sharedMaterial == null || r.sharedMaterial.shader == null || r.sharedMaterial.shader.name.Contains("InternalError"))
                {
                    Material m = new Material(sh);
                    Color baseCol = new Color(0.26f, 0.28f, 0.32f);
                    Color emCol = Color.black;

                    if (r.name.Contains("Shaft"))
                    {
                        baseCol = new Color(0.55f, 0.35f, 0.16f);
                    }
                    else if (r.name.Contains("Head") || r.name.Contains("Tip"))
                    {
                        baseCol = new Color(0.85f, 0.88f, 0.94f);
                        emCol = new Color(0.95f, 0.85f, 0.45f) * 1.2f;
                    }
                    else if (r.name.Contains("Feather") || r.name.Contains("Fletch"))
                    {
                        baseCol = new Color(0.95f, 0.96f, 1.0f);
                    }
                    else if (isPlasma)
                    {
                        baseCol = new Color(0.20f, 0.90f, 1.0f);
                        emCol = new Color(0.15f, 0.82f, 1.0f) * 3.2f;
                    }
                    else if (isFireOrb || r.name.Contains("Spark") || r.name.Contains("Flame") || r.name.Contains("Fire"))
                    {
                        baseCol = new Color(1.0f, 0.48f, 0.12f);
                        emCol = new Color(1.0f, 0.38f, 0.08f) * 3.5f;
                    }
                    else
                    {
                        baseCol = new Color(0.22f, 0.24f, 0.28f);
                        emCol = new Color(0.95f, 0.45f, 0.10f) * 0.6f;
                    }

                    m.SetColor("_BaseColor", baseCol);
                    if (m.HasProperty("_EmissionColor") && emCol.maxColorComponent > 0.01f)
                    {
                        m.SetColor("_EmissionColor", emCol);
                        m.EnableKeyword("_EMISSION");
                    }
                    r.material = m;
                }
            }
        }

        private void Update()
        {
            timer += Time.deltaTime;
            if (timer >= maxLifetime)
            {
                Destroy(gameObject);
                return;
            }

            if (target != null && !target.IsDead)
            {
                targetLastPos = target.transform.position + Vector3.up * 1.0f;
            }

            Vector3 dir = (targetLastPos - transform.position).normalized;
            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(dir);
            }

            transform.position = Vector3.MoveTowards(transform.position, targetLastPos, speed * Time.deltaTime);

            if (Vector3.Distance(transform.position, targetLastPos) <= 0.4f)
            {
                Hit();
            }
        }

        private void Hit()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive)
            {
                Destroy(gameObject);
                return;
            }

            if (hitVfxPrefab != null)
            {
                GameObject vfx = Instantiate(hitVfxPrefab, transform.position, Quaternion.identity);
                if (splashRadius > 0.1f) vfx.transform.localScale = Vector3.one * 1.6f;
                Destroy(vfx, 1.5f);
            }

            bool isSplash = splashRadius > 0.1f;

            // Спалах при влучанні снаряда
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = isSplash ? "SplashExplosionFlash" : "ProjectileHitFlash";
            flash.transform.position = transform.position;
            flash.transform.localScale = Vector3.one * (isSplash ? splashRadius * 1.35f : 0.48f);
            Destroy(flash.GetComponent<Collider>());

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            Material mat = new Material(sh);
            Color col = isSplash
                ? new Color(1.0f, 0.45f, 0.12f)
                : ((sourceTeam == Team.Player) ? new Color(0.3f, 0.85f, 1f) : new Color(1f, 0.38f, 0.2f));
            mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", col * 3.5f);
                mat.EnableKeyword("_EMISSION");
            }
            flash.GetComponent<Renderer>().material = mat;
            Destroy(flash, isSplash ? 0.20f : 0.12f);

            if (isSplash)
            {
                Collider[] cols = Physics.OverlapSphere(transform.position, splashRadius);
                HashSet<Health> hitTargets = new HashSet<Health>();
                foreach (var c in cols)
                {
                    if (c == null) continue;
                    Health h = c.GetComponentInParent<Health>();
                    if (h != null && !h.IsDead && h.team != sourceTeam && !hitTargets.Contains(h))
                    {
                        hitTargets.Add(h);
                        h.TakeDamage(damage, sourceTeam);
                    }
                }
            }
            else if (target != null && !target.IsDead)
            {
                target.TakeDamage(damage, sourceTeam);
            }

            Destroy(gameObject);
        }
    }
}
