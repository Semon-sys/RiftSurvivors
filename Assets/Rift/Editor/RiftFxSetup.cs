using UnityEditor;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Import settings for the pixel FX textures (Point filter, no mips, uncompressed) and a shader
    /// resolution check. Menu: Rift Survivors/Setup FX Assets
    /// </summary>
    public static class RiftFxSetup
    {
        const string TextureDir = "Assets/Rift/Resources/Fx/Textures";

        [MenuItem("Rift Survivors/Setup FX Assets")]
        public static void Setup()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TextureDir });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                bool repeat = path.Contains("fx_noise");
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 128;
                importer.SaveAndReimport();
            }
            Debug.Log("FX SETUP: " + guids.Length + " textures configured; painted="
                      + (Shader.Find("Rift/PaintedFX") != null) + " shell=" + (Shader.Find("Rift/FxShell") != null));
        }
    }
}
