using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Imports the animated warrior FBX (generic rig, 10 baked skeletal takes), renames the clips to
    /// their plain names, loops the locomotion cycles, makes the palette textures pixel-crisp and
    /// builds Resources/WarriorAnimator with the parameters PlayerController drives
    /// (Speed / Attack / AttackIndex / Hit / Dead / Airborne).
    /// </summary>
    public static class WarriorSetup
    {
        public const string FbxPath = "Assets/Rift/Resources/Art/Models/SM_WarriorKnight.fbx";
        public const string ControllerPath = "Assets/Rift/Resources/WarriorAnimator.controller";
        const string TextureFolder = "Assets/Rift/Resources/Art/Models";
        // the original warrior FBX still provides the Walk clip for the locomotion blend
        const string LegacyFbxPath = "Assets/Rift/Resources/Art/Models/char_warrior_custom.fbx";

        static readonly string[] TakePrefixes = { "RIG_WarriorKnight|RIG_WarriorKnight|", "RIG_WarriorKnight|" };
        static readonly string[] Looping = { "Idle", "Run", "Air_Fall", "Crouch_Slide" };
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
            // Strip the constant scale channels the FBX bake writes on every node.
            // An m_LocalScale curve on the armature node would override the rig's
            // 100x import scale at runtime and collapse the character.
            importer.removeConstantScaleCurves = true;
            // The runtime warrior rig (char_warrior_custom.fbx) imports at fileScale 0.01
            // with a 100x armature scale, so its bone local positions are in a
            // centimeter-ish space. Our FBX is meter-based; 0.01 puts the baked
            // animation translations in the same space as the rig they drive.
            importer.globalScale = 0.01f;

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

        static AnimationClip Clip(string name, string path = FbxPath)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") &&
                                     string.Equals(c.name, name, System.StringComparison.OrdinalIgnoreCase));
            if (clip == null) Debug.LogWarning("WARRIOR: missing clip " + name + " in " + path);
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
            controller.AddParameter("Sliding", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idle = AddState(sm, "Idle", Clip("Idle"));
            AnimatorState locomotion = AddState(sm, "Locomotion", null);
            locomotion.motion = BuildLocomotionTree(controller, Clip("Walk", LegacyFbxPath), Clip("Run"));
            AnimatorState jump = AddState(sm, "Jump", Clip("Jump_Start"));
            AnimatorState airfall = AddState(sm, "Air_Fall", Clip("Air_Fall"));
            AnimatorState land = AddState(sm, "Land", Clip("Land"));
            AnimatorState slideEnter = AddState(sm, "Slide_Enter", Clip("Slide_Enter"));
            AnimatorState slideLoop = AddState(sm, "Slide_Loop", Clip("Slide_Loop"));
            AnimatorState slideHop = AddState(sm, "Slide_Hop_Launch", Clip("Slide_Hop_Launch"));
            AnimatorState attack1 = AddState(sm, "Attack1", Clip("Attack_Bonk"));
            AnimatorState attack2 = AddState(sm, "Attack2", Clip("Attack_Bonk"));
            AnimatorState hit = AddState(sm, "Hit", Clip("Hit_React"));
            AnimatorState death = AddState(sm, "Death", Clip("Death"));
            sm.defaultState = idle;

            Transition(idle, locomotion, 0.12f).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            Transition(locomotion, idle, 0.15f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            // jump: ground states -> Jump_Start -> Air_Fall (loop) -> Land -> back to locomotion
            Transition(idle, jump, 0.05f).AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
            Transition(locomotion, jump, 0.05f).AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
            Transition(land, jump, 0.05f).AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
            AnimatorStateTransition t = Transition(jump, airfall, 0.08f);
            t.hasExitTime = true;
            t.exitTime = 0.85f;
            t = Transition(airfall, land, 0.05f);
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Airborne");
            t = Transition(land, idle, 0.1f);
            t.hasExitTime = true;
            t.exitTime = 0.8f;
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            t = Transition(land, locomotion, 0.1f);
            t.hasExitTime = true;
            t.exitTime = 0.8f;
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            // slide chain: Enter -> Loop -> (jump) Hop -> Air_Fall, or back to locomotion
            Transition(idle, slideEnter, 0.06f).AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
            Transition(locomotion, slideEnter, 0.06f).AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
            Transition(land, slideEnter, 0.06f).AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
            t = Transition(slideEnter, slideLoop, 0.05f);
            t.hasExitTime = true;
            t.exitTime = 0.9f;
            t = Transition(slideLoop, slideHop, 0.05f);
            t.AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
            t = Transition(slideHop, airfall, 0.08f);
            t.hasExitTime = true;
            t.exitTime = 0.85f;
            t = Transition(slideLoop, idle, 0.1f);
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            t = Transition(slideLoop, locomotion, 0.1f);
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            t = AnyState(sm, attack1, 0.05f);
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
            if (walk != null) tree.AddChild(walk, 0.12f);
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
