using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Shared materials for the FX layer. One material per (shader, texture, blend) pair and per-instance
    /// colour, alpha and erosion go through MaterialPropertyBlock, so spawning an effect never allocates
    /// a material. Falls back to URP Unlit when the Rift shaders are missing.
    /// </summary>
    public static class RiftFxMaterials
    {
        public const string PaintedShader = "Rift/PaintedFX";
        public const string ShellShader = "Rift/FxShell";
        public const string FallbackShader = "Universal Render Pipeline/Unlit";

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();

        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int NoiseTexId = Shader.PropertyToID("_NoiseTex");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int ErosionId = Shader.PropertyToID("_Erosion");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        static readonly int RimId = Shader.PropertyToID("_Rim");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int ScanId = Shader.PropertyToID("_Scan");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static int TintProperty => TintId;
        public static int ErosionProperty => ErosionId;
        public static int OpacityProperty => OpacityId;
        public static int RimProperty => RimId;
        public static int ColorProperty => ColorId;
        public static int ScanProperty => ScanId;

        /// <summary>Point-filtered texture from Resources/Fx/Textures, or Unity's white texture.</summary>
        public static Texture2D Texture(string name)
        {
            if (string.IsNullOrEmpty(name)) return Texture2D.whiteTexture;
            if (Textures.TryGetValue(name, out Texture2D cached) && cached != null) return cached;
            var tex = Resources.Load<Texture2D>("Fx/Textures/" + name);
            if (tex == null) tex = Texture2D.whiteTexture;
            else tex.filterMode = FilterMode.Point;
            Textures[name] = tex;
            return tex;
        }

        /// <summary>PaintedFX (alpha or additive) sampling the given texture.</summary>
        public static Material Painted(string texture, bool additive = false)
        {
            string key = "paint:" + texture + (additive ? ":add" : ":alpha");
            if (Cache.TryGetValue(key, out Material cached) && cached != null) return cached;

            Shader shader = Shader.Find(PaintedShader);
            if (shader == null) shader = Shader.Find(FallbackShader);
            if (shader == null) return null;

            var mat = new Material(shader) { name = "RiftFx_" + key };
            Texture2D tex = Texture(texture);
            if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, tex);
            if (mat.HasProperty(NoiseTexId)) mat.SetTexture(NoiseTexId, Texture("fx_noise"));
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", Color.white);
            if (mat.HasProperty("_Erosion")) mat.SetFloat("_Erosion", 0f);
            if (mat.HasProperty("_AlphaBoost")) mat.SetFloat("_AlphaBoost", 1.15f);
            if (mat.HasProperty("_SoftOn")) mat.SetFloat("_SoftOn", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            if (mat.HasProperty("_Distort")) mat.SetFloat("_Distort", 0.004f);
            mat.mainTexture = tex;
            ConfigureBlend(mat, additive);
            Cache[key] = mat;
            return mat;
        }

        /// <summary>Fresnel shell for shields, hurt flashes and charge cores.</summary>
        public static Material Shell(bool additive = false)
        {
            string key = "shell" + (additive ? ":add" : ":alpha");
            if (Cache.TryGetValue(key, out Material cached) && cached != null) return cached;

            Shader shader = Shader.Find(ShellShader);
            if (shader == null) shader = Shader.Find(FallbackShader);
            if (shader == null) return null;

            var mat = new Material(shader) { name = "RiftFx_" + key };
            if (mat.HasProperty(NoiseTexId)) mat.SetTexture(NoiseTexId, Texture("fx_noise"));
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, new Color(0.2f, 0.8f, 1f, 0.25f));
            if (mat.HasProperty(RimId)) mat.SetColor(RimId, new Color(0.55f, 0.95f, 1f, 1f));
            if (mat.HasProperty(OpacityId)) mat.SetFloat(OpacityId, 0.85f);
            if (mat.HasProperty(ScanId)) mat.SetFloat(ScanId, 0f);
            if (mat.HasProperty("_ScanWidth")) mat.SetFloat("_ScanWidth", 0.035f);
            if (mat.HasProperty(ErosionId)) mat.SetFloat(ErosionId, 0f);
            if (mat.HasProperty("_RimPow")) mat.SetFloat("_RimPow", 2.2f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            ConfigureBlend(mat, additive);
            Cache[key] = mat;
            return mat;
        }

        /// <summary>Ink backing: PaintedFX with a soft mask tinted near-black by the caller.</summary>
        public static Material Ink()
        {
            const string key = "ink";
            if (Cache.TryGetValue(key, out Material cached) && cached != null) return cached;
            var mat = Painted("fx_soft");
            if (mat != null) Cache[key] = mat;
            return mat;
        }

        static void ConfigureBlend(Material mat, bool additive)
        {
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);   // URP Unlit fallback: transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, mat.mainTexture);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
