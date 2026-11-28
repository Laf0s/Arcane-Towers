using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Налаштування розмітки поля, декоративних вогнів арени та перемикання вечірнього і денного освітлення
    public class ArenaVisualPolisher : MonoBehaviour
    {
        public static ArenaVisualPolisher Instance { get; private set; }
        public static bool IsEveningMode { get; private set; } = true;

        [Header("Освітлення арени")]
        [Range(0.4f, 1.8f)] public float eveningMoonIntensity = 0.90f;
        [Range(2f, 30f)] public float brazierLightIntensity = 15.0f;
        [Range(2f, 25f)] public float bridgeLanternIntensity = 11.5f;
        [Range(0.5f, 4.0f)] public float riverGlowIntensity = 1.85f;

        private struct TorchEntry
        {
            public Light pointLight;
            public Transform flameOuter;
            public Transform flameCore;
            public float baseIntensity;
            public float phase;
            public Vector3 outerScale;
            public Vector3 coreScale;
        }

        private struct WaterStreakEntry
        {
            public Transform tr;
            public float speed;
            public float baseZ;
            public float phase;
        }

        private readonly List<TorchEntry> torches = new List<TorchEntry>();
        private readonly List<WaterStreakEntry> waterStreaks = new List<WaterStreakEntry>();
        private readonly List<Transform> wavingFlags = new List<Transform>();
        private readonly List<Renderer> eveningGlowRenderers = new List<Renderer>();

        private Transform waterWheelTransform;
        private Transform rowBoatTransform;
        private Vector3 rowBoatBasePos;
        private Quaternion rowBoatBaseRot;

        private Material riverMatRuntime;
        private Material foamMatLeftRuntime;
        private Material foamMatRightRuntime;
        private Shader litShader;

        public static void EnsureExists()
        {
            if (Instance != null) return;
            var existing = FindAnyObjectByType<ArenaVisualPolisher>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            GameObject host = new GameObject("ArenaVisualPolisher");
            host.AddComponent<ArenaVisualPolisher>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            litShader = Shader.Find("Universal Render Pipeline/Lit")
                     ?? Shader.Find("Universal Render Pipeline/Simple Lit");

            RebuildPerfectCheckerboardTurf();
            CacheSceneAnimatedProps();
            BuildArenaTorchesAndBridgeGlow();
            BuildAnimatedRiverStreaks();
            ApplyLightingMode(IsEveningMode);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void ToggleEveningMode()
        {
            SetEveningMode(!IsEveningMode);
        }

        public static void SetEveningMode(bool evening)
        {
            IsEveningMode = evening;
            if (Instance != null)
            {
                Instance.ApplyLightingMode(evening);
            }
        }

        // Генерація рівномірної шахової сітки газону на обох половинах арени
        private void RebuildPerfectCheckerboardTurf()
        {
            if (litShader == null) return;

            GameObject oldChecker = GameObject.Find("CheckerboardTurfTiles");
            Transform parent = oldChecker != null ? oldChecker.transform.parent : null;
            if (oldChecker != null)
            {
                oldChecker.SetActive(false);
                Destroy(oldChecker);
            }

            GameObject pitchObj = GameObject.Find("ArenaPitch");
            if (pitchObj != null)
            {
                if (parent == null) parent = pitchObj.transform.parent;
                Renderer pitchRend = pitchObj.GetComponent<Renderer>();
                if (pitchRend != null) pitchRend.enabled = false;
            }

            GameObject root = new GameObject("PerfectCheckerboardTurf");
            if (parent != null) root.transform.SetParent(parent, false);

            Material darkGrassMat = CreateMat(new Color(0.19f, 0.47f, 0.21f), Color.black, 0.15f);
            Material lightGrassMat = CreateMat(new Color(0.26f, 0.57f, 0.26f), Color.black, 0.17f);
            Material borderGrassMat = CreateMat(new Color(0.15f, 0.38f, 0.18f), Color.black, 0.12f);

            GameObject baseBed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseBed.name = "TurfPerimeterBed";
            baseBed.transform.SetParent(root.transform, false);
            baseBed.transform.position = new Vector3(0f, -0.504f, 0f);
            baseBed.transform.localScale = new Vector3(16.90f, 0.012f, 29.10f);
            Destroy(baseBed.GetComponent<Collider>());
            baseBed.GetComponent<Renderer>().sharedMaterial = borderGrassMat;

            const int cols = 10;
            const int rowsPerHalf = 8;
            const float xMin = -8.10f;
            const float totalW = 16.20f;
            const float zInner = 1.86f;
            const float halfLen = 12.48f;

            float cellW = totalW / cols;
            float cellH = halfLen / rowsPerHalf;

            for (int half = 0; half < 2; half++)
            {
                float zStart = (half == 0) ? -14.34f : zInner;
                int parityOffset = (half == 0) ? 0 : 1;

                for (int r = 0; r < rowsPerHalf; r++)
                {
                    float zCenter = zStart + (r + 0.5f) * cellH;
                    for (int c = 0; c < cols; c++)
                    {
                        float xCenter = xMin + (c + 0.5f) * cellW;
                        bool isLight = ((r + c + parityOffset) % 2 == 0);

                        GameObject cell = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        cell.name = $"Turf_{half}_{r}_{c}";
                        cell.transform.SetParent(root.transform, false);
                        cell.transform.position = new Vector3(xCenter, -0.496f, zCenter);
                        cell.transform.localScale = new Vector3(cellW, 0.012f, cellH);
                        Destroy(cell.GetComponent<Collider>());
                        cell.GetComponent<Renderer>().sharedMaterial = isLight ? lightGrassMat : darkGrassMat;
                    }
                }
            }
        }

        private void CacheSceneAnimatedProps()
        {
            wavingFlags.Clear();
            Transform[] all = FindObjectsByType<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;
                string n = t.name;

                if (n.Contains("SM_Prop_WaterWheel"))
                {
                    waterWheelTransform = t;
                }
                else if (n.Contains("SM_Prop_Rowboat"))
                {
                    rowBoatTransform = t;
                    rowBoatBasePos = t.position;
                    rowBoatBaseRot = t.rotation;
                }
                else if (n == "TowerFlag")
                {
                    wavingFlags.Add(t);
                }
                else if (n == "River")
                {
                    Renderer r = t.GetComponent<Renderer>();
                    if (r != null) riverMatRuntime = r.material;
                }
                else if (n == "RiverWaterFoam_-1")
                {
                    Renderer r = t.GetComponent<Renderer>();
                    if (r != null) foamMatLeftRuntime = r.material;
                }
                else if (n == "RiverWaterFoam_1")
                {
                    Renderer r = t.GetComponent<Renderer>();
                    if (r != null) foamMatRightRuntime = r.material;
                }
            }
        }

        private void BuildArenaTorchesAndBridgeGlow()
        {
            if (litShader == null) return;
            torches.Clear();
            eveningGlowRenderers.Clear();

            GameObject root = new GameObject("ArenaTorchesAndLanterns");
            root.transform.SetParent(transform, false);

            Material ironMat = CreateMat(new Color(0.16f, 0.18f, 0.22f), Color.black, 0.45f);
            Material goldMat = CreateMat(new Color(0.96f, 0.78f, 0.24f), new Color(0.96f, 0.72f, 0.18f) * 0.4f, 0.65f);
            Material flameOuterMat = CreateMat(new Color(1.0f, 0.50f, 0.10f), new Color(1.0f, 0.42f, 0.06f) * 3.8f, 0.2f);
            Material flameCoreMat = CreateMat(new Color(1.0f, 0.92f, 0.48f), new Color(1.0f, 0.85f, 0.32f) * 5.2f, 0.2f);
            Material bridgeRuneMat = CreateMat(new Color(1.0f, 0.76f, 0.28f), new Color(1.0f, 0.64f, 0.16f) * 2.8f, 0.6f);
            Material gateGlowMat = CreateMat(new Color(1.0f, 0.68f, 0.22f), new Color(1.0f, 0.52f, 0.12f) * 3.2f, 0.4f);

            // Кутові вогняні чаші арени
            Vector3[] cornerBraziers = {
                new Vector3(-8.5f, 1.08f, -14.6f),
                new Vector3( 8.5f, 1.08f, -14.6f),
                new Vector3(-8.5f, 1.08f,  14.6f),
                new Vector3( 8.5f, 1.08f,  14.6f)
            };
            for (int i = 0; i < cornerBraziers.Length; i++)
            {
                SpawnTorch(root.transform, $"CornerBrazierFire_{i}", cornerBraziers[i],
                    0.42f, 14.0f, brazierLightIntensity, flameOuterMat, flameCoreMat);
            }

            // Ліхтарі та світлові бортики на мостах
            float[] bridgeXs = { -4.8f, 4.8f };
            float[] sideOffsets = { -1.16f, 1.16f };
            float[] endZs = { -1.68f, 1.68f };

            int lanternIdx = 0;
            foreach (float bx in bridgeXs)
            {
                GameObject bridgeLightObj = new GameObject($"BridgeWarmLight_{bx}");
                bridgeLightObj.transform.SetParent(root.transform, false);
                bridgeLightObj.transform.position = new Vector3(bx, 1.65f, 0f);
                Light bLight = bridgeLightObj.AddComponent<Light>();
                bLight.type = LightType.Point;
                bLight.color = new Color(1.0f, 0.70f, 0.28f);
                bLight.range = 10.5f;
                bLight.intensity = bridgeLanternIntensity;
                bLight.shadows = LightShadows.None;

                torches.Add(new TorchEntry
                {
                    pointLight = bLight,
                    baseIntensity = bridgeLanternIntensity,
                    phase = Mathf.Abs(bx)
                });

                foreach (float sx in sideOffsets)
                {
                    GameObject railGlow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    railGlow.name = $"BridgeRailGlow_{bx}_{sx}";
                    railGlow.transform.SetParent(root.transform, false);
                    railGlow.transform.position = new Vector3(bx + sx * 0.96f, -0.26f, 0f);
                    railGlow.transform.localScale = new Vector3(0.08f, 0.10f, 3.35f);
                    Destroy(railGlow.GetComponent<Collider>());
                    Renderer rr = railGlow.GetComponent<Renderer>();
                    rr.sharedMaterial = bridgeRuneMat;
                    eveningGlowRenderers.Add(rr);
                }

                foreach (float sx in sideOffsets)
                {
                    foreach (float ez in endZs)
                    {
                        Vector3 postBase = new Vector3(bx + sx, -0.38f, ez);

                        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        post.name = $"BridgeLanternPost_{lanternIdx}";
                        post.transform.SetParent(root.transform, false);
                        post.transform.position = postBase + new Vector3(0f, 0.54f, 0f);
                        post.transform.localScale = new Vector3(0.11f, 0.54f, 0.11f);
                        Destroy(post.GetComponent<Collider>());
                        post.GetComponent<Renderer>().sharedMaterial = ironMat;

                        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        cap.name = "LanternGoldCap";
                        cap.transform.SetParent(root.transform, false);
                        cap.transform.position = postBase + new Vector3(0f, 1.10f, 0f);
                        cap.transform.localScale = new Vector3(0.24f, 0.06f, 0.24f);
                        Destroy(cap.GetComponent<Collider>());
                        cap.GetComponent<Renderer>().sharedMaterial = goldMat;

                        SpawnTorch(root.transform, $"BridgeLanternFlame_{lanternIdx}",
                            postBase + new Vector3(0f, 1.24f, 0f),
                            0.22f, 0f, 0f, flameOuterMat, flameCoreMat);

                        lanternIdx++;
                    }
                }
            }

            // Смолоскипи та підсвічування замкових воріт
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject archGlow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                archGlow.name = $"CitadelGateArchGlow_{side}";
                archGlow.transform.SetParent(root.transform, false);
                archGlow.transform.position = new Vector3(0f, 0.75f, side * 17.65f);
                archGlow.transform.localScale = new Vector3(1.55f, 2.15f, 0.14f);
                Destroy(archGlow.GetComponent<Collider>());
                Renderer gr = archGlow.GetComponent<Renderer>();
                gr.sharedMaterial = gateGlowMat;
                eveningGlowRenderers.Add(gr);

                SpawnTorch(root.transform, $"CitadelGateTorchL_{side}", new Vector3(-1.85f, 1.45f, side * 16.85f),
                    0.34f, 12.5f, brazierLightIntensity * 0.85f, flameOuterMat, flameCoreMat);
                SpawnTorch(root.transform, $"CitadelGateTorchR_{side}", new Vector3( 1.85f, 1.45f, side * 16.85f),
                    0.34f, 12.5f, brazierLightIntensity * 0.85f, flameOuterMat, flameCoreMat);
            }
        }

        private void SpawnTorch(
            Transform parent, string name, Vector3 pos,
            float flameScale, float lightRange, float lightIntensity,
            Material outerMat, Material coreMat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            GameObject outer = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            outer.name = "FlameOuter";
            outer.transform.SetParent(root.transform, false);
            Vector3 oScale = new Vector3(flameScale, flameScale * 1.65f, flameScale);
            outer.transform.localScale = oScale;
            Destroy(outer.GetComponent<Collider>());
            outer.GetComponent<Renderer>().sharedMaterial = outerMat;

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "FlameCore";
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, -flameScale * 0.12f, 0f);
            Vector3 cScale = new Vector3(flameScale * 0.56f, flameScale * 1.05f, flameScale * 0.56f);
            core.transform.localScale = cScale;
            Destroy(core.GetComponent<Collider>());
            core.GetComponent<Renderer>().sharedMaterial = coreMat;

            Light pt = null;
            if (lightRange > 0.1f && lightIntensity > 0.1f)
            {
                GameObject lObj = new GameObject("WarmTorchLight");
                lObj.transform.SetParent(root.transform, false);
                lObj.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                pt = lObj.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.68f, 0.26f);
                pt.range = lightRange;
                pt.intensity = lightIntensity;
                pt.shadows = LightShadows.None;
            }

            torches.Add(new TorchEntry
            {
                pointLight = pt,
                flameOuter = outer.transform,
                flameCore = core.transform,
                baseIntensity = lightIntensity,
                phase = Random.Range(0f, 20f),
                outerScale = oScale,
                coreScale = cScale
            });
        }

        private void BuildAnimatedRiverStreaks()
        {
            if (litShader == null) return;
            waterStreaks.Clear();

            GameObject riverRoot = new GameObject("AnimatedRiverCurrents");
            riverRoot.transform.SetParent(transform, false);

            Material streakMat = CreateMat(
                new Color(0.58f, 0.94f, 1.0f),
                new Color(0.28f, 0.85f, 1.0f) * 2.2f,
                0.85f);

            int count = 16;
            for (int i = 0; i < count; i++)
            {
                GameObject streak = GameObject.CreatePrimitive(PrimitiveType.Cube);
                streak.name = $"WaterStreak_{i}";
                streak.transform.SetParent(riverRoot.transform, false);

                float x = Mathf.Lerp(-22f, 22f, i / (float)count) + Random.Range(-0.7f, 0.7f);
                float z = Random.Range(-1.15f, 1.15f);
                float len = Random.Range(1.2f, 2.5f);

                streak.transform.position = new Vector3(x, -0.404f, z);
                streak.transform.localScale = new Vector3(len, 0.010f, 0.045f);
                Destroy(streak.GetComponent<Collider>());
                streak.GetComponent<Renderer>().sharedMaterial = streakMat;

                waterStreaks.Add(new WaterStreakEntry
                {
                    tr = streak.transform,
                    speed = Random.Range(1.5f, 2.4f),
                    baseZ = z,
                    phase = Random.Range(0f, 10f)
                });
            }
        }

        public void ApplyLightingMode(bool evening)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

            if (evening)
            {
                RenderSettings.ambientSkyColor = new Color(0.26f, 0.36f, 0.64f);
                RenderSettings.ambientEquatorColor = new Color(0.22f, 0.26f, 0.44f);
                RenderSettings.ambientGroundColor = new Color(0.12f, 0.16f, 0.24f);

                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = new Color(0.06f, 0.10f, 0.20f);
                RenderSettings.fogStartDistance = 48f;
                RenderSettings.fogEndDistance = 105f;
            }
            else
            {
                RenderSettings.ambientSkyColor = new Color(0.68f, 0.78f, 0.95f);
                RenderSettings.ambientEquatorColor = new Color(0.58f, 0.62f, 0.70f);
                RenderSettings.ambientGroundColor = new Color(0.28f, 0.35f, 0.28f);
                RenderSettings.fog = false;
            }

            Light[] allLights = FindObjectsByType<Light>();
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l != null && l.type == LightType.Directional)
                {
                    if (evening)
                    {
                        l.color = new Color(0.66f, 0.80f, 1.0f);
                        l.intensity = eveningMoonIntensity;
                        l.shadows = LightShadows.Soft;
                        l.shadowStrength = 0.65f;
                        l.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
                    }
                    else
                    {
                        l.color = new Color(1.0f, 0.96f, 0.86f);
                        l.intensity = 1.34f;
                        l.shadows = LightShadows.Soft;
                        l.shadowStrength = 0.72f;
                        l.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
                    }
                    break;
                }
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = evening
                    ? new Color(0.05f, 0.09f, 0.18f)
                    : new Color(0.14f, 0.23f, 0.36f);
            }

            if (riverMatRuntime != null)
            {
                Color waterBase = evening ? new Color(0.08f, 0.56f, 0.96f) : new Color(0.11f, 0.58f, 0.92f);
                Color waterEmis = evening
                    ? new Color(0.08f, 0.62f, 1.0f) * riverGlowIntensity
                    : new Color(0.05f, 0.28f, 0.48f) * 0.35f;
                riverMatRuntime.SetColor("_BaseColor", waterBase);
                if (riverMatRuntime.HasProperty("_EmissionColor"))
                {
                    riverMatRuntime.SetColor("_EmissionColor", waterEmis);
                    riverMatRuntime.EnableKeyword("_EMISSION");
                }
            }

            Color foamEmis = evening ? new Color(0.38f, 0.88f, 1.0f) * 2.1f : new Color(0.65f, 0.90f, 1.0f) * 0.45f;
            ApplyFoamEmission(foamMatLeftRuntime, foamEmis);
            ApplyFoamEmission(foamMatRightRuntime, foamEmis);

            for (int i = 0; i < eveningGlowRenderers.Count; i++)
            {
                if (eveningGlowRenderers[i] != null) eveningGlowRenderers[i].enabled = evening;
            }

            for (int i = 0; i < torches.Count; i++)
            {
                if (torches[i].pointLight != null) torches[i].pointLight.enabled = evening;
            }

            Tower[] allTowers = FindObjectsByType<Tower>();
            for (int i = 0; i < allTowers.Length; i++)
            {
                if (allTowers[i] != null) allTowers[i].ApplyTowerLightingMode(evening);
            }
        }

        private static void ApplyFoamEmission(Material m, Color emis)
        {
            if (m != null && m.HasProperty("_EmissionColor"))
            {
                m.SetColor("_EmissionColor", emis);
                m.EnableKeyword("_EMISSION");
            }
        }

        private void Update()
        {
            float t = Time.unscaledTime;

            for (int i = 0; i < torches.Count; i++)
            {
                var e = torches[i];
                float wave = Mathf.Sin(t * 8.5f + e.phase) * 0.5f + Mathf.Sin(t * 15.2f + e.phase * 1.6f) * 0.5f;

                if (e.pointLight != null && e.pointLight.enabled)
                {
                    e.pointLight.intensity = e.baseIntensity * (1f + wave * 0.14f);
                }

                if (e.flameOuter != null)
                {
                    float sy = 1f + wave * 0.16f;
                    float sxz = 1f - wave * 0.06f;
                    e.flameOuter.localScale = new Vector3(e.outerScale.x * sxz, e.outerScale.y * sy, e.outerScale.z * sxz);
                }

                if (e.flameCore != null)
                {
                    float sy = 1f - wave * 0.12f;
                    e.flameCore.localScale = new Vector3(e.coreScale.x, e.coreScale.y * sy, e.coreScale.z);
                }
            }

            if (waterWheelTransform != null)
            {
                waterWheelTransform.Rotate(38f * Time.unscaledDeltaTime, 0f, 0f, Space.Self);
            }

            if (rowBoatTransform != null)
            {
                float bobY = Mathf.Sin(t * 2.1f) * 0.04f;
                float roll = Mathf.Sin(t * 1.7f) * 3.0f;
                float pitch = Mathf.Cos(t * 2.3f) * 1.8f;
                rowBoatTransform.position = rowBoatBasePos + new Vector3(0f, bobY, 0f);
                rowBoatTransform.rotation = rowBoatBaseRot * Quaternion.Euler(pitch, 0f, roll);
            }

            for (int i = 0; i < waterStreaks.Count; i++)
            {
                var r = waterStreaks[i];
                if (r.tr == null) continue;
                Vector3 pos = r.tr.position;
                pos.x += r.speed * Time.unscaledDeltaTime;
                if (pos.x > 23f) pos.x = -23f;
                pos.z = r.baseZ + Mathf.Sin(t * 2.2f + r.phase) * 0.06f;
                r.tr.position = pos;
            }

            for (int i = 0; i < wavingFlags.Count; i++)
            {
                Transform fl = wavingFlags[i];
                if (fl == null) continue;
                float sway = Mathf.Sin(t * 5.0f + i * 1.3f) * 9f;
                fl.localRotation = Quaternion.Euler(0f, sway, 0f);
            }
        }

        private Material CreateMat(Color baseCol, Color emissionCol, float smoothness)
        {
            Material m = new Material(litShader);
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
