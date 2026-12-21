using System.IO;
using UnityEditor;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Installs the restyled monster FBXs (MonstersRestyled, painted palette + ink outline from
    /// Tools/AssetGen in the LowPolyWarrior pipeline) over the originals, renames their imported
    /// clips back to the plain KayKit take names and regenerates the AnimatorControllers.
    /// Menu: Rift Survivors/Setup Restyled Monsters
    /// </summary>
    public static class RiftMonsterSetup
    {
        const string SrcDir = "Assets/Rift/Resources/MonstersRestyled";
        const string DstDir = "Assets/Rift/Resources/Monsters";

        static readonly string[] Models =
        {
            "Skeleton_Warrior", "Skeleton_Minion", "Skeleton_Rogue", "Skeleton_Mage"
        };

        [MenuItem("Rift Survivors/Setup Restyled Monsters")]
        public static void Setup()
        {
            int swapped = 0;
            foreach (string name in Models)
            {
                string src = SrcDir + "/" + name + ".fbx";
                string dst = DstDir + "/" + name + ".fbx";
                if (!File.Exists(src))
                {
                    Debug.LogWarning("RESTYLED MONSTER: missing " + src);
                    continue;
                }
                File.Copy(Path.GetFullPath(src), Path.GetFullPath(dst), true);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
                var importer = (ModelImporter)AssetImporter.GetAtPath(dst);
                if (importer == null) continue;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
                foreach (ModelImporterClipAnimation clip in clips)
                {
                    string take = string.IsNullOrEmpty(clip.takeName) ? clip.name : clip.takeName;
                    int bar = take.LastIndexOf('|');
                    clip.name = bar >= 0 ? take.Substring(bar + 1) : take;
                }
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                swapped++;
            }
            MonsterSetup.SetupMonsters();   // rebuilds the controllers from the plain clip names
            AssetDatabase.SaveAssets();
            Debug.Log("RESTYLED MONSTERS DONE: " + swapped + " swapped");
        }
    }
}
