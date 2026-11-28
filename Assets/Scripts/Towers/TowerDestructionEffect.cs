using System.Collections;
using UnityEngine;

namespace ArcaneTowers
{
    // Окремий компонент візуалізації вибуху та руїн вежі або оборонної споруди (SRP)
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

            GameObject rubbleObj = CreatePermanentRubbleFoundation(center, isKing, towerTeam, !leavePermanentRubble);
            if (!leavePermanentRubble && rubbleObj != null)
            {
                StartCoroutine(FadeAndDestroyTemporaryRubble(rubbleObj, 2.2f));
            }

            Material blastMat = MaterialCache.GetLit(new Color(1f, 0.65f, 0.15f), new Color(1f, 0.45f, 0.08f) * 5.5f, 0.3f);
            Material stoneMat = MaterialCache.GetLit(new Color(0.42f, 0.40f, 0.37f), Color.black, 0.15f);
            Material emberMat = MaterialCache.GetLit(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.35f, 0.05f) * 4.0f, 0.3f);

            GameObject fireball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fireball.name = "TowerBlastSphere";
            fireball.transform.SetParent(transform);
            fireball.transform.position = center + Vector3.up * 1.8f;
            Destroy(fireball.GetComponent<Collider>());
            if (blastMat != null) fireball.GetComponent<Renderer>().sharedMaterial = blastMat;

            GameObject wave = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wave.name = "TowerShockwave";
            wave.transform.SetParent(transform);
            wave.transform.position = new Vector3(center.x, 0.08f, center.z);
            Destroy(wave.GetComponent<Collider>());
            if (blastMat != null) wave.GetComponent<Renderer>().sharedMaterial = blastMat;

            const int debrisCount = 24;
            Transform[] debris = new Transform[debrisCount];
            Vector3[] vel = new Vector3[debrisCount];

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

                Material chosenMat = (i % 3 == 0) ? emberMat : stoneMat;
                if (chosenMat != null) chunk.GetComponent<Renderer>().sharedMaterial = chosenMat;

                debris[i] = chunk.transform;
                float ang = (i / (float)debrisCount) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                float spd = Random.Range(3.5f, 8.5f) * sizeMult;
                vel[i] = new Vector3(Mathf.Cos(ang) * spd, Random.Range(5.5f, 11.5f), Mathf.Sin(ang) * spd);
            }

            const float duration = 1.25f;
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

        private static GameObject CreatePermanentRubbleFoundation(Vector3 center, bool isKing, Team towerTeam, bool isTemporaryBuilding)
        {
            GameObject rubbleRoot = new GameObject(isTemporaryBuilding ? "TemporaryCannonWreckage" : "RuinedTowerFoundation");
            rubbleRoot.transform.position = new Vector3(center.x, -0.45f, center.z);

            Material darkStone = MaterialCache.GetLit(
                isTemporaryBuilding ? new Color(0.36f, 0.25f, 0.16f) : new Color(0.26f, 0.24f, 0.22f),
                Color.black, 0.15f);

            Color teamCol = (towerTeam == Team.Player) ? new Color(0.15f, 0.45f, 0.85f) : new Color(0.85f, 0.20f, 0.15f);
            Material teamBannerMat = MaterialCache.GetLit(teamCol, Color.black, 0.25f);

            float baseRadius = isKing ? 2.6f : (isTemporaryBuilding ? 1.15f : 2.0f);
            int blockCount = isTemporaryBuilding ? 4 : 7;

            GameObject crater = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            crater.name = "CraterBase";
            crater.transform.SetParent(rubbleRoot.transform, false);
            crater.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            crater.transform.localScale = new Vector3(baseRadius, 0.05f, baseRadius);
            Destroy(crater.GetComponent<Collider>());
            if (darkStone != null) crater.GetComponent<Renderer>().sharedMaterial = darkStone;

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

                Material m = (i == 0) ? teamBannerMat : darkStone;
                if (m != null) block.GetComponent<Renderer>().sharedMaterial = m;
            }

            return rubbleRoot;
        }
    }
}
