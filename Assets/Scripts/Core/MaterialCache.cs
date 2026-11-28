using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Централізований кеш шейдерів та runtime-матеріалів (запобігає витокам пам'яті та викликам Shader.Find у бою)
    public static class MaterialCache
    {
        private struct LitMatKey : System.IEquatable<LitMatKey>
        {
            public Color32 baseCol;
            public Color32 emisCol;
            public byte emisScale;
            public byte smoothnessByte;

            public bool Equals(LitMatKey other)
            {
                return baseCol.r == other.baseCol.r && baseCol.g == other.baseCol.g &&
                       baseCol.b == other.baseCol.b && baseCol.a == other.baseCol.a &&
                       emisCol.r == other.emisCol.r && emisCol.g == other.emisCol.g &&
                       emisCol.b == other.emisCol.b && emisScale == other.emisScale &&
                       smoothnessByte == other.smoothnessByte;
            }

            public override bool Equals(object obj) => obj is LitMatKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = (baseCol.r << 24) | (baseCol.g << 16) | (baseCol.b << 8) | baseCol.a;
                    int e = (emisCol.r << 24) | (emisCol.g << 16) | (emisCol.b << 8) | emisScale;
                    return (h * 397) ^ e ^ smoothnessByte;
                }
            }
        }

        private static Shader cachedLitShader;
        private static Shader cachedUnlitShader;
        private static readonly Dictionary<LitMatKey, Material> litMaterials = new Dictionary<LitMatKey, Material>();
        private static readonly Dictionary<Color32, Material> transparentMaterials = new Dictionary<Color32, Material>();

        public static Shader GetLitShader()
        {
            if (cachedLitShader == null)
            {
                cachedLitShader = Shader.Find("Universal Render Pipeline/Lit")
                               ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                               ?? Shader.Find("Standard")
                               ?? Shader.Find("Sprites/Default");
            }
            return cachedLitShader;
        }

        public static Shader GetUnlitShader()
        {
            if (cachedUnlitShader == null)
            {
                cachedUnlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                                 ?? Shader.Find("Unlit/Color")
                                 ?? GetLitShader();
            }
            return cachedUnlitShader;
        }

        public static Material GetLit(Color baseColor, Color emissionHdrColor, float smoothness = 0.25f)
        {
            Shader sh = GetLitShader();
            if (sh == null) return null;

            float maxEmis = emissionHdrColor.maxColorComponent;
            Color normEmis = (maxEmis > 0.01f) ? (emissionHdrColor / maxEmis) : Color.black;
            byte scaleByte = (byte)Mathf.Clamp(Mathf.RoundToInt(maxEmis * 25f), 0, 255);

            var key = new LitMatKey
            {
                baseCol = baseColor,
                emisCol = normEmis,
                emisScale = scaleByte,
                smoothnessByte = (byte)Mathf.Clamp(Mathf.RoundToInt(smoothness * 255f), 0, 255)
            };

            if (litMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material mat = new Material(sh);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.color = baseColor;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (maxEmis > 0.01f && mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emissionHdrColor);
                mat.EnableKeyword("_EMISSION");
            }

            litMaterials[key] = mat;
            return mat;
        }

        public static Material GetTransparent(Color color)
        {
            Shader sh = GetUnlitShader();
            if (sh == null) return null;

            Color32 key = color;
            if (transparentMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material mat = new Material(sh);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.color = color;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            transparentMaterials[key] = mat;
            return mat;
        }
    }
}
