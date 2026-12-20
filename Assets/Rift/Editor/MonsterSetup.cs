using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Imports the KayKit skeleton FBX files (generic rig, animated, textured) and
    /// generates one AnimatorController per monster with Idle / Run / Attack / Hit / Death.
    /// </summary>
    public static class MonsterSetup
    {
        const string Root = "Assets/Rift/Resources/Monsters";
        const string TexturePath = Root + "/skeleton_texture.png";

        static readonly string[] Models =
        {
            "Skeleton_Warrior", "Skeleton_Minion", "Skeleton_Rogue", "Skeleton_Mage"
        };

        [MenuItem("Rift Survivors/Setup Monsters")]
        public static void SetupMonsters()
        {
            Directory.CreateDirectory(Root + "/Controllers");
            foreach (string name in Models) SetupOne(name);
            AssetDatabase.SaveAssets();
            Debug.Log("MONSTER SETUP DONE");
        }

        static void SetupOne(string name)
        {
            string path = Root + "/" + name + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer != null)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.SaveAndReimport();
            }

            AssignTexture(path);

            var clips = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToList();

            string controllerPath = Root + "/Controllers/" + name + ".controller";
            AssetDatabase.DeleteAsset(controllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idle = AddState(sm, "Idle", FindExact(clips, "Idle"));
            AnimatorState run = AddState(sm, "Run", FindExact(clips, "Running_A"));
            AnimatorState attack = AddState(sm, "Attack",
                FindExact(clips, "1H_Melee_Attack_Chop") ?? FindExact(clips, "Spellcast_Shoot"));
            AnimatorState hit = AddState(sm, "Hit", FindExact(clips, "Hit_A"));
            AnimatorState death = AddState(sm, "Death", FindExact(clips, "Death_A"));
            sm.defaultState = idle;

            AnimatorStateTransition t = idle.AddTransition(run);
            t.hasExitTime = false;
            t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            t = run.AddTransition(idle);
            t.hasExitTime = false;
            t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            t = sm.AddAnyStateTransition(attack);
            t.hasExitTime = false;
            t.duration = 0.05f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            t = attack.AddTransition(idle);
            t.hasExitTime = true;
            t.exitTime = 0.85f;
            t.duration = 0.1f;

            t = sm.AddAnyStateTransition(hit);
            t.hasExitTime = false;
            t.duration = 0.05f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Hit");

            t = hit.AddTransition(idle);
            t.hasExitTime = true;
            t.exitTime = 0.8f;
            t.duration = 0.1f;

            t = sm.AddAnyStateTransition(death);
            t.hasExitTime = false;
            t.duration = 0.1f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Dead");

            EditorUtility.SetDirty(controller);
            Debug.Log("MONSTER " + name + ": clips=" + clips.Count
                      + " idle=" + (idle.motion != null) + " run=" + (run.motion != null)
                      + " attack=" + (attack.motion != null) + " hit=" + (hit.motion != null)
                      + " death=" + (death.motion != null));
        }

        static void AssignTexture(string fbxPath)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (texture == null)
            {
                Debug.LogWarning("MONSTER: texture not found at " + TexturePath);
                return;
            }
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (asset is not Material material) continue;
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(material);
            }
        }

        static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip)
        {
            AnimatorState state = sm.AddState(name);
            if (clip != null) state.motion = clip;
            return state;
        }

        static AnimationClip FindExact(List<AnimationClip> clips, string name)
        {
            return clips.FirstOrDefault(c => string.Equals(c.name, name, System.StringComparison.OrdinalIgnoreCase));
        }
    }
}
