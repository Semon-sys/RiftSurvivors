using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Imports the animated warrior FBX (generic rig, 9 baked skeletal takes), renames the clips to
    /// their plain names, loops the locomotion cycles, makes the palette textures pixel-crisp and
    /// builds Resources/WarriorAnimator with the parameters PlayerController drives
    /// (Speed / Attack / AttackIndex / Hit / Dead / Airborne).
    /// </summary>
    public static class WarriorSetup
    {
        public const string FbxPath = "Assets/Rift/Resources/Art/Models/char_warrior_custom.fbx";
        public const string ControllerPath = "Assets/Rift/Resources/WarriorAnimator.controller";
        const string TextureFolder = "Assets/Rift/Resources/Art/Models";

        static readonly string[] TakePrefixes = { "RIG_WarriorKnight|RIG_WarriorKnight|", "RIG_WarriorKnight|" };
        static readonly string[] Looping = { "Idle", "Walk", "Run" };
        static readonly string[] Textures =
        {
            "char_warrior_custom_basecolor.png",
            "char_warrior_custom_emission.png",
            "char_warrior_custom_maskmap.png",
        };

        [MenuItem("Rift Survivors/Setup Warrior")]
        public static void SetupWarrior()
        {
            ConfigureModel();
            ConfigureTextures();
            BuildController();
        }

        static void ConfigureModel()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (importer == null)
            {
                Debug.LogError("WARRIOR: no FBX at " + FbxPath);
                return;
            }
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                string name = clip.name;
                for (int i = 0; i < TakePrefixes.Length; i++)
                {
                    if (!name.StartsWith(TakePrefixes[i])) continue;
                    name = name.Substring(TakePrefixes[i].Length);
                    break;
                }
                clip.name = name;
                clip.loopTime = Looping.Contains(name);
                clip.lockRootRotation = true;
                clip.lockRootPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            foreach (ModelImporterClipAnimation c in clips)
                Debug.Log("WARRIOR CLIP: " + c.name + "  f" + c.firstFrame + ".." + c.lastFrame + " loop=" + c.loopTime);
        }

        static void ConfigureTextures()
        {
            int changed = 0;
            foreach (string file in Textures)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(TextureFolder + "/" + file);
                if (importer == null) continue;
                importer.filterMode = FilterMode.Point;
                importer.maxTextureSize = 256;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
                changed++;
            }
            Debug.Log("WARRIOR TEXTURES: " + changed);
        }

        static AnimationClip Clip(string name)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") &&
                                     string.Equals(c.name, name, System.StringComparison.OrdinalIgnoreCase));
            if (clip == null) Debug.LogWarning("WARRIOR: missing clip " + name);
            return clip;
        }

        static void BuildController()
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("AttackIndex", AnimatorControllerParameterType.Int);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Airborne", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idle = AddState(sm, "Idle", Clip("Idle"));
            AnimatorState locomotion = AddState(sm, "Locomotion", null);
            locomotion.motion = BuildLocomotionTree(controller, Clip("Walk"), Clip("Run"));
            AnimatorState attack1 = AddState(sm, "Attack1", Clip("Attack1_Slash"));
            AnimatorState attack2 = AddState(sm, "Attack2", Clip("Attack2_Sweep"));
            AnimatorState hit = AddState(sm, "Hit", Clip("Hit"));
            AnimatorState death = AddState(sm, "Death", Clip("Death"));
            AnimatorState jump = AddState(sm, "Jump", Clip("Jump"));
            sm.defaultState = idle;

            Transition(idle, locomotion, 0.12f).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            Transition(locomotion, idle, 0.15f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            AnimatorStateTransition t = AnyState(sm, attack1, 0.05f);
            t.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            t.AddCondition(AnimatorConditionMode.Equals, 0f, "AttackIndex");
            t = AnyState(sm, attack2, 0.05f);
            t.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            t.AddCondition(AnimatorConditionMode.Equals, 1f, "AttackIndex");
            ExitToLocomotion(attack1, idle, locomotion);
            ExitToLocomotion(attack2, idle, locomotion);

            t = AnyState(sm, hit, 0.05f);
            t.AddCondition(AnimatorConditionMode.If, 0f, "Hit");
            t = Transition(hit, idle, 0.1f);
            t.hasExitTime = true;
            t.exitTime = 0.8f;

            t = AnyState(sm, death, 0.1f);
            t.AddCondition(AnimatorConditionMode.If, 0f, "Dead");

            t = AnyState(sm, jump, 0.08f);
            t.AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
            t = Transition(jump, idle, 0.1f);
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Airborne");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("WARRIOR SETUP DONE. controller=" + ControllerPath);
        }

        static AnimatorStateTransition AnyState(AnimatorStateMachine sm, AnimatorState to, float duration)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            t.canTransitionToSelf = false;
            return t;
        }

        static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            return t;
        }

        static void ExitToLocomotion(AnimatorState from, AnimatorState idle, AnimatorState locomotion)
        {
            AnimatorStateTransition t = from.AddTransition(idle);
            t.hasExitTime = true;
            t.exitTime = 0.85f;
            t.duration = 0.1f;
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            t = from.AddTransition(locomotion);
            t.hasExitTime = true;
            t.exitTime = 0.85f;
            t.duration = 0.1f;
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        }

        static BlendTree BuildLocomotionTree(AnimatorController controller, AnimationClip walk, AnimationClip run)
        {
            var tree = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false,
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.AddChild(walk, 0.12f);
            tree.AddChild(run, 0.8f);
            return tree;
        }

        static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip)
        {
            AnimatorState state = sm.AddState(name);
            if (clip != null) state.motion = clip;
            return state;
        }
    }
}
