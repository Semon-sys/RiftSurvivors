using UnityEditor;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>Makes character textures pixel-crisp and tiny for the retro look.</summary>
    public static class RetroImport
    {
        [MenuItem("Rift Survivors/Apply Retro Textures")]
        public static void Apply()
        {
            string[] folders = { "Assets/Rift/Resources/Knight", "Assets/Rift/Resources/Monsters" };
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", folders);
            int changed = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".fbx")) continue;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null) continue;
                importer.filterMode = FilterMode.Point;
                importer.maxTextureSize = 128;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                changed++;
            }
            Debug.Log("RETRO TEXTURES DONE: " + changed);
        }
    }
}
