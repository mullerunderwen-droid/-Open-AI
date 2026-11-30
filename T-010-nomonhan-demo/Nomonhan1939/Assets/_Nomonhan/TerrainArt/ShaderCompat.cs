using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nomonhan.TerrainArt
{
    /// <summary>
    /// Cross-pipeline shader and material compatibility utility for Unity 6.
    /// Supports Built-in Render Pipeline (Standard / Nature/Terrain/Standard) first,
    /// automatically adapts when URP (Scriptable Render Pipeline) is active,
    /// and guarantees valid non-pink fallback shaders in headless/batch or stripped environments.
    /// </summary>
    public static class ShaderCompat
    {
        // Standard UnityEngine.Rendering.BlendMode & RenderQueue integer constants
        private const int BlendZero = 0;
        private const int BlendOne = 1;
        private const int BlendSrcAlpha = 5;
        private const int BlendOneMinusSrcAlpha = 10;
        private const int RenderQueueTransparent = 3000;

        public static bool IsSrpActive
        {
            get
            {
                // Safe reflection check on QualitySettings.renderPipeline & GraphicsSettings.currentRenderPipeline
                Type qsType = Type.GetType("UnityEngine.QualitySettings, UnityEngine.CoreModule")
                           ?? Type.GetType("UnityEngine.QualitySettings");
                if (qsType != null)
                {
                    PropertyInfo qProp = qsType.GetProperty("renderPipeline", BindingFlags.Public | BindingFlags.Static);
                    if (qProp != null && qProp.GetValue(null, null) != null)
                    {
                        return true;
                    }
                }

                Type gsType = Type.GetType("UnityEngine.Rendering.GraphicsSettings, UnityEngine.CoreModule")
                           ?? Type.GetType("UnityEngine.Rendering.GraphicsSettings");
                if (gsType != null)
                {
                    PropertyInfo prop = gsType.GetProperty("currentRenderPipeline", BindingFlags.Public | BindingFlags.Static);
                    if (prop != null && prop.GetValue(null, null) != null)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        private static Shader TryLoadPreloadedShader(string materialResourceName)
        {
            Material mat = Resources.Load<Material>("NomonhanMaterials/" + materialResourceName);
            return mat != null ? mat.shader : null;
        }

        public static Shader FindLitShader()
        {
            Shader s = TryLoadPreloadedShader("LitTemplate");
            if (s != null) return s;

            if (IsSrpActive)
            {
                s = TryFind("Universal Render Pipeline/Lit")
                    ?? TryFind("Universal Render Pipeline/Simple Lit");
            }

            if (s == null)
            {
                s = TryFind("Standard")
                    ?? TryFind("Legacy Shaders/Specular")
                    ?? TryFind("Legacy Shaders/Diffuse")
                    ?? TryFind("Universal Render Pipeline/Lit")
                    ?? TryFind("Unlit/Color")
                    ?? TryFind("Sprites/Default");
            }

            return s;
        }

        public static Shader FindTerrainShader()
        {
            Shader s = TryLoadPreloadedShader("TerrainTemplate");
            if (s != null) return s;

            if (IsSrpActive)
            {
                s = TryFind("Universal Render Pipeline/Terrain/Lit");
            }

            if (s == null)
            {
                s = TryFind("Nature/Terrain/Standard")
                    ?? TryFind("Nature/Terrain/Diffuse")
                    ?? TryFind("Universal Render Pipeline/Terrain/Lit")
                    ?? FindLitShader();
            }

            return s;
        }

        public static Shader FindWaterShader()
        {
            return FindLitShader();
        }

        public static Shader FindParticleShader(bool additive = false)
        {
            Shader s = TryLoadPreloadedShader(additive ? "ParticleAddTemplate" : "ParticleAlphaTemplate")
                    ?? TryLoadPreloadedShader("SpritesTemplate");
            if (s != null) return s;

            s = TryFind(additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended")
                ?? TryFind("Sprites/Default")
                ?? TryFind("Particles/Standard Unlit");

            return s ?? FindLitShader();
        }

        public static Material CreateLitMaterial(
            string name,
            Color albedo,
            float smoothness = 0.15f,
            float metallic = 0.0f,
            Texture2D mainTex = null,
            Vector2 tiling = default(Vector2))
        {
            Shader shader = FindLitShader();
            Material mat = new Material(shader);
            mat.name = name;

            SetColor(mat, albedo);
            SetSurfaceParams(mat, smoothness, metallic);

            if (mainTex != null)
            {
                Vector2 actualTiling = (tiling.sqrMagnitude > 0.0001f) ? tiling : Vector2.one;
                SetMainTexture(mat, mainTex, actualTiling);
            }

            return mat;
        }

        public static Material CreateWaterMaterial(string name, Color shallowWaterColor, float smoothness = 0.86f)
        {
            Material mat = CreateLitMaterial(name, shallowWaterColor, smoothness, 0.08f);
            ConfigureTransparent(mat, shallowWaterColor.a);
            return mat;
        }

        public static Material CreateParticleMaterial(string name, Color tint, bool additive = false)
        {
            Shader shader = FindParticleShader(additive);
            Material mat = new Material(shader);
            mat.name = name;
            SetColor(mat, tint);

            Texture2D softDot = GetOrCreateSoftParticleTexture();
            SetMainTexture(mat, softDot, Vector2.one);

            if (mat.HasProperty("_Mode"))
            {
                mat.SetFloat("_Mode", additive ? 1f : 2f);
            }

            if (additive)
            {
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", BlendSrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", BlendOne);
            }
            else
            {
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", BlendSrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", BlendOneMinusSrcAlpha);
            }

            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", BlendZero);
            mat.renderQueue = RenderQueueTransparent;
            return mat;
        }

        public static void SetColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", color);
        }

        public static void SetMainTexture(Material mat, Texture2D tex, Vector2 tiling)
        {
            if (mat == null || tex == null) return;
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", tex);
                mat.SetTextureScale("_MainTex", tiling);
            }
        }

        public static void SetSurfaceParams(Material mat, float smoothness, float metallic)
        {
            if (mat == null) return;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        }

        public static void SetEmission(Material mat, Color emissionColor)
        {
            if (mat == null) return;
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emissionColor);
            }
        }

        public static void ConfigureTransparent(Material mat, float alpha)
        {
            if (mat == null) return;

            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            }

            if (mat.HasProperty("_Mode"))
            {
                mat.SetFloat("_Mode", 3f);
            }

            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", BlendSrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", BlendOneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", BlendZero);

            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = RenderQueueTransparent;

            if (mat.HasProperty("_BaseColor"))
            {
                Color c = mat.GetColor("_BaseColor");
                c.a = alpha;
                mat.SetColor("_BaseColor", c);
            }
            if (mat.HasProperty("_Color"))
            {
                Color c = mat.GetColor("_Color");
                c.a = alpha;
                mat.SetColor("_Color", c);
            }
        }

        private static Texture2D _cachedSoftParticleTex;

        private static Texture2D GetOrCreateSoftParticleTexture()
        {
            if (_cachedSoftParticleTex != null) return _cachedSoftParticleTex;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "Nomonhan_SoftParticle";
            tex.wrapMode = TextureWrapMode.Clamp;

            float center = (size - 1) * 0.5f;
            float invRadius = 1f / center;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) * invRadius;
                    float dy = (y - center) * invRadius;
                    float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float alpha = Mathf.Pow(1f - r, 2.2f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            _cachedSoftParticleTex = tex;
            return tex;
        }

        private static Shader TryFind(string shaderName)
        {
            Shader s = Shader.Find(shaderName);
            if (s != null && s.name != "Hidden/InternalErrorShader")
            {
                return s;
            }
            return null;
        }
    }
}
