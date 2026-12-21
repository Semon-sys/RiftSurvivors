using System;
using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Swaps the authored M_RiftArt_Body / M_RiftArt_Ink material slots of a restyled model
    /// (see Tools/AssetGen rift_restyle.py) for the shared runtime URP materials that sample
    /// the painted palette atlas. Models that carry no RiftArt slots are left untouched.
    /// </summary>
    public static class RiftArtMaterials
    {
        static Material _body;
        static Material _ink;

        public static void Apply(GameObject root, Color? tint = null)
        {
            if (root == null) return;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material existing = materials[i];
                    if (existing == null || !existing.name.StartsWith("M_RiftArt", StringComparison.OrdinalIgnoreCase))
                        continue;
                    bool ink = existing.name.IndexOf("Ink", StringComparison.OrdinalIgnoreCase) >= 0;
                    Material styled = ink ? Ink() : Body(tint);
                    if (styled == null) continue;
                    materials[i] = styled;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        public static Material Body(Color? tint = null)
        {
            if (_body != null && tint == null) return _body;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return null;
            var material = new Material(shader) { name = "RiftArt_Body" };
            Texture2D atlas = Resources.Load<Texture2D>("Art/Textures/tex_riftart_atlas");
            Texture2D emission = Resources.Load<Texture2D>("Art/Textures/tex_riftart_emission");
            if (atlas != null)
            {
                atlas.filterMode = FilterMode.Point;
                material.mainTexture = atlas;
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", atlas);
            }
            Color color = tint ?? Color.white;
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.14f);
            if (emission != null)
            {
                material.EnableKeyword("_EMISSION");
                if (material.HasProperty("_EmissionMap")) material.SetTexture("_EmissionMap", emission);
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.white * 1.1f);
            }
            if (tint == null) _body = material;
            return material;
        }

        public static Material Ink()
        {
            if (_ink != null) return _ink;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            _ink = new Material(shader) { name = "RiftArt_Ink" };
            Color ink = new Color(0.012f, 0.014f, 0.024f);
            _ink.color = ink;
            if (_ink.HasProperty("_BaseColor")) _ink.SetColor("_BaseColor", ink);
            return _ink;
        }
    }
}
