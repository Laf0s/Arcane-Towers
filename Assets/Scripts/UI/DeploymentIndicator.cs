using UnityEngine;

namespace ArcaneTowers
{
    public class DeploymentIndicator : MonoBehaviour
    {
        public static DeploymentIndicator Instance { get; private set; }

        [SerializeField] private LineRenderer circleLine;
        [SerializeField] private MeshRenderer areaMesh;

        private GameObject territoryRoot;
        private GameObject enemyLeftLockedOverlay;
        private GameObject enemyRightLockedOverlay;
        private GameObject enemyBackLockedOverlay;
        private GameObject enemyLeftUnlockedOverlay;
        private GameObject enemyRightUnlockedOverlay;

        private const int SEGMENTS = 40;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildVisualsIfNeeded();
            BuildTerritoryOverlaysIfNeeded();
            Hide();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildVisualsIfNeeded()
        {
            if (circleLine == null)
            {
                circleLine = GetComponent<LineRenderer>();
                if (circleLine == null) circleLine = gameObject.AddComponent<LineRenderer>();

                circleLine.useWorldSpace = false;
                circleLine.loop = true;
                circleLine.positionCount = SEGMENTS;
                circleLine.startWidth = 0.12f;
                circleLine.endWidth = 0.12f;

                Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                var mat = new Material(s);
                mat.SetColor("_BaseColor", new Color(0.2f, 0.9f, 0.3f, 0.85f));
                circleLine.material = mat;
            }

            if (areaMesh == null)
            {
                var discObj = transform.Find("Disc");
                if (discObj == null)
                {
                    discObj = new GameObject("Disc").transform;
                    discObj.SetParent(transform);
                    discObj.localPosition = new Vector3(0, 0.02f, 0);
                    discObj.localRotation = Quaternion.identity;

                    var filter = discObj.gameObject.AddComponent<MeshFilter>();
                    areaMesh = discObj.gameObject.AddComponent<MeshRenderer>();
                    filter.mesh = CreateDiscMesh(1.0f, SEGMENTS);
                    areaMesh.material = CreateTransparentOverlayMat(new Color(0.2f, 0.9f, 0.3f, 0.25f));
                }
                else
                {
                    areaMesh = discObj.GetComponent<MeshRenderer>();
                }
            }
        }

        private void BuildTerritoryOverlaysIfNeeded()
        {
            if (territoryRoot != null) return;

            territoryRoot = new GameObject("TerritoryZonesOverlay");
            territoryRoot.transform.SetParent(transform.parent);
            territoryRoot.transform.position = Vector3.zero;

            Material redRestrictedMat = CreateTransparentOverlayMat(new Color(0.95f, 0.18f, 0.18f, 0.20f));
            Material greenUnlockedMat = CreateTransparentOverlayMat(new Color(0.18f, 0.95f, 0.42f, 0.22f));

            enemyBackLockedOverlay = CreateZoneQuad(
                territoryRoot.transform, "EnemyBackLockedZone",
                new Vector3(0f, -0.44f, 9.9f), new Vector3(16.2f, 8.8f, 1f), redRestrictedMat);

            enemyLeftLockedOverlay = CreateZoneQuad(
                territoryRoot.transform, "EnemyLeftLockedZone",
                new Vector3(-4.05f, -0.44f, 3.68f), new Vector3(8.1f, 3.65f, 1f), redRestrictedMat);

            enemyLeftUnlockedOverlay = CreateZoneQuad(
                territoryRoot.transform, "EnemyLeftUnlockedZone",
                new Vector3(-4.05f, -0.435f, 3.68f), new Vector3(8.1f, 3.65f, 1f), greenUnlockedMat);

            enemyRightLockedOverlay = CreateZoneQuad(
                territoryRoot.transform, "EnemyRightLockedZone",
                new Vector3(4.05f, -0.44f, 3.68f), new Vector3(8.1f, 3.65f, 1f), redRestrictedMat);

            enemyRightUnlockedOverlay = CreateZoneQuad(
                territoryRoot.transform, "EnemyRightUnlockedZone",
                new Vector3(4.05f, -0.435f, 3.68f), new Vector3(8.1f, 3.65f, 1f), greenUnlockedMat);

            territoryRoot.SetActive(false);
        }

        private static GameObject CreateZoneQuad(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = scale;
            Destroy(q.GetComponent<Collider>());
            q.GetComponent<Renderer>().sharedMaterial = mat;
            return q;
        }

        private static Material CreateTransparentOverlayMat(Color col)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(sh);
            mat.SetColor("_BaseColor", col);
            mat.color = col;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        private Mesh CreateDiscMesh(float radius, int segments)
        {
            Mesh mesh = new Mesh();
            Vector3[] vertices = new Vector3[segments + 1];
            int[] triangles = new int[segments * 3];

            vertices[0] = Vector3.zero;
            float angleStep = 360f / segments;

            for (int i = 0; i < segments; i++)
            {
                float rad = Mathf.Deg2Rad * (i * angleStep);
                vertices[i + 1] = new Vector3(Mathf.Cos(rad) * radius, 0, Mathf.Sin(rad) * radius);

                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 2 > segments) ? 1 : (i + 2);
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            return mesh;
        }

        public void ShowTerritoryOnly(bool showTerritoryZones, bool allowUnlockedPockets = true)
        {
            gameObject.SetActive(true);
            if (circleLine != null) circleLine.enabled = false;
            if (areaMesh != null) areaMesh.enabled = false;

            UpdateTerritoryOverlays(showTerritoryZones, allowUnlockedPockets);
        }

        public void Show(Vector3 worldPos, float radius, bool isValid, bool showTerritoryZones = false, bool allowUnlockedPockets = true)
        {
            gameObject.SetActive(true);
            transform.position = new Vector3(worldPos.x, 0.05f, worldPos.z);
            transform.localScale = Vector3.one * radius;

            Color targetColor = isValid
                ? new Color(0.15f, 0.95f, 0.35f, 0.9f)
                : new Color(0.95f, 0.2f, 0.2f, 0.9f);
            Color fillColor = isValid
                ? new Color(0.15f, 0.95f, 0.35f, 0.28f)
                : new Color(0.95f, 0.2f, 0.2f, 0.28f);

            if (circleLine != null)
            {
                circleLine.enabled = true;
                if (circleLine.material != null)
                {
                    circleLine.material.SetColor("_BaseColor", targetColor);
                    UpdateCirclePoints(1.0f);
                }
            }

            if (areaMesh != null)
            {
                areaMesh.enabled = true;
                if (areaMesh.material != null)
                {
                    areaMesh.material.SetColor("_BaseColor", fillColor);
                }
            }

            UpdateTerritoryOverlays(showTerritoryZones, allowUnlockedPockets);
        }

        private void UpdateTerritoryOverlays(bool showTerritoryZones, bool allowUnlockedPockets)
        {
            BuildTerritoryOverlaysIfNeeded();
            if (territoryRoot == null) return;

            if (showTerritoryZones)
            {
                territoryRoot.SetActive(true);
                bool leftUnlocked = allowUnlockedPockets && GameManager.Instance != null && GameManager.Instance.IsEnemyLeftTowerDestroyed;
                bool rightUnlocked = allowUnlockedPockets && GameManager.Instance != null && GameManager.Instance.IsEnemyRightTowerDestroyed;

                if (enemyLeftLockedOverlay != null) enemyLeftLockedOverlay.SetActive(!leftUnlocked);
                if (enemyLeftUnlockedOverlay != null) enemyLeftUnlockedOverlay.SetActive(leftUnlocked);

                if (enemyRightLockedOverlay != null) enemyRightLockedOverlay.SetActive(!rightUnlocked);
                if (enemyRightUnlockedOverlay != null) enemyRightUnlockedOverlay.SetActive(rightUnlocked);
            }
            else
            {
                territoryRoot.SetActive(false);
            }
        }

        private void UpdateCirclePoints(float radius)
        {
            float angleStep = 360f / SEGMENTS;
            for (int i = 0; i < SEGMENTS; i++)
            {
                float rad = Mathf.Deg2Rad * (i * angleStep);
                circleLine.SetPosition(i, new Vector3(Mathf.Cos(rad) * radius, 0, Mathf.Sin(rad) * radius));
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            if (territoryRoot != null) territoryRoot.SetActive(false);
        }
    }
}
