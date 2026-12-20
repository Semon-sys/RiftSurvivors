using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Imports the KayKit knight FBX: generic rig, animations on, textured material,
    /// then generates an AnimatorController from the clips it finds.
    /// </summary>
    public static class KnightSetup
    {
        const string FbxPath = "Assets/Rift/Resources/Knight/Knight.fbx";
        const string TexturePath = "Assets/Rift/Resources/Knight/knight_texture.png";
        const string ControllerPath = "Assets/Rift/Resources/KnightAnimator.controller";

        [MenuItem("Rift Survivors/Setup Knight")]
        public static void SetupKnight()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (importer != null)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.SaveAndReimport();
            }

            AssignTexture();

            var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToList();
            foreach (var c in clips) Debug.Log("KNIGHT CLIP: " + c.name);

            AnimationClip idle = FindExact(clips, "Idle");
            AnimationClip run = FindExact(clips, "Running_A");
            AnimationClip attack = FindExact(clips, "1H_Melee_Attack_Chop");
            AnimationClip hit = FindExact(clips, "Hit_A");
            AnimationClip death = FindExact(clips, "Death_A");

            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Airborne", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idleState = AddState(sm, "Idle", idle);
            AnimatorState runState = AddState(sm, "Run", run);
            AnimatorState attackState = AddState(sm, "Attack", attack);
            AnimatorState hitState = AddState(sm, "Hit", hit);
            AnimatorState deathState = AddState(sm, "Death", death);
            sm.defaultState = idleState;

            AnimatorStateTransition t = idleState.AddTransition(runState);
            t.hasExitTime = false;
            t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            t = runState.AddTransition(idleState);
            t.hasExitTime = false;
            t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            t = sm.AddAnyStateTransition(attackState);
            t.hasExitTime = false;
            t.duration = 0.05f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            t = attackState.AddTransition(idleState);
            t.hasExitTime = true;
            t.exitTime = 0.85f;
            t.duration = 0.1f;

            t = sm.AddAnyStateTransition(hitState);
            t.hasExitTime = false;
            t.duration = 0.05f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Hit");

            t = hitState.AddTransition(idleState);
            t.hasExitTime = true;
            t.exitTime = 0.8f;
            t.duration = 0.1f;

            t = sm.AddAnyStateTransition(deathState);
            t.hasExitTime = false;
            t.duration = 0.1f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Dead");

            AnimatorState jumpState = AddState(sm, "Jump", FindExact(clips, "Jump_Idle") ?? FindExact(clips, "Jump_Full_Short"));
            t = sm.AddAnyStateTransition(jumpState);
            t.hasExitTime = false;
            t.duration = 0.08f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Airborne");

            t = jumpState.AddTransition(idleState);
            t.hasExitTime = false;
            t.duration = 0.1f;
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Airborne");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("KNIGHT SETUP DONE. clips=" + clips.Count + " idle=" + (idle != null) + " run=" + (run != null) + " attack=" + (attack != null) + " hit=" + (hit != null) + " death=" + (death != null));
        }

        static void AssignTexture()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (texture == null)
            {
                Debug.LogWarning("KNIGHT: texture not found at " + TexturePath);
                return;
            }
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
            {
                if (asset is not Material material) continue;
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", Color.white);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(0.15f, 0.2f, 0.25f));
                EditorUtility.SetDirty(material);
            }
        }

        static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip)
        {
            AnimatorState state = sm.AddState(name);
            if (clip != null) state.motion = clip;
            return state;
        }

        static AnimationClip Find(System.Collections.Generic.List<AnimationClip> clips, string keyword)
        {
            return clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains(keyword));
        }

        static AnimationClip FindExact(System.Collections.Generic.List<AnimationClip> clips, string name)
        {
            return clips.FirstOrDefault(c => string.Equals(c.name, name, System.StringComparison.OrdinalIgnoreCase));
        }
    }
}
