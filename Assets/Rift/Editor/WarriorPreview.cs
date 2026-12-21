using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiftSurvivors.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Checks the imported warrior inside Unity without entering play mode:
    ///  - stills of every clip through the real spawn path (materials, ink shell, scale, facing)
    ///  - numeric validation: samples each clip and measures bone motion and foot ground contact
    ///    (headless renderers may not update GPU skinning, so poses are verified on the skeleton)
    ///  - animator logic: drives WarriorAnimator through a PlayableGraph and asserts the states
    ///    reached by Speed / Attack+AttackIndex / Hit / Dead / Airborne
    /// Menu: Rift Survivors/Preview Warrior, Rift Survivors/Validate Warrior
    /// </summary>
    public static class WarriorPreview
    {
        const int Size = 512;
        const string FbxPath = WarriorSetup.FbxPath;
        const string Root = "RIG_WarriorKnight/root";
        static readonly string[] Clips = { "Idle", "Walk", "Run", "Attack1_Slash", "Attack2_Sweep", "Hit", "Death", "Victory", "Jump" };
        static readonly float[] Phases = { 0.2f, 0.45f, 0.7f };

        // ------------------------------------------------------------------ stills
        [MenuItem("Rift Survivors/Preview Warrior")]
        public static void Capture()
        {
            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots", "warrior");
            Directory.CreateDirectory(outDir);
            GameObject warrior = PlayerController.SpawnWarriorModel(null, Vector3.zero, 1.8f);
            if (warrior == null)
            {
                Debug.LogError("WARRIOR PREVIEW: spawn failed (is the FBX imported?)");
                return;
            }
            Bounds bounds = default;
            foreach (var r in warrior.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(r.bounds);
            Debug.Log($"WARRIOR PREVIEW: bounds center={bounds.center} size={bounds.size}");

            var lightGo = new GameObject("WP_Sun");
            var sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.4f;
            sun.color = new Color(1f, 0.94f, 0.85f);
            lightGo.transform.rotation = Quaternion.Euler(45f, -125f, 0f);
            var rimGo = new GameObject("WP_Rim");
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.9f;
            rim.color = new Color(0.5f, 0.7f, 1f);
            rimGo.transform.rotation = Quaternion.Euler(30f, 60f, 0f);

            var camGo = new GameObject("WP_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.13f, 0.19f);
            cam.fieldOfView = 28f;
            cam.transform.position = new Vector3(-2.7f, 1.75f, 3.05f);
            cam.transform.LookAt(new Vector3(0f, 0.92f, 0f));

            var rt = new RenderTexture(Size, Size, 24);
            cam.targetTexture = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            void Shoot(string file)
            {
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(file, tex.EncodeToPNG());
            }

            var clips = LoadClips();
            int shot = 0;
            foreach (string clipName in Clips)
            {
                if (!clips.TryGetValue(clipName, out AnimationClip clip)) continue;
                foreach (float phase in Phases)
                {
                    clip.SampleAnimation(warrior, clip.length * phase);
                    Shoot(Path.Combine(outDir, $"{shot++:00}_{clipName}_{phase:0.00}.png"));
                }
            }
            clips["Idle"].SampleAnimation(warrior, 0f);
            cam.transform.position = new Vector3(0f, 1.1f, 4.2f);
            cam.transform.LookAt(new Vector3(0f, 0.95f, 0f));
            Shoot(Path.Combine(outDir, $"{shot++:00}_facing_from_plusZ.png"));

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(warrior);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(lightGo);
            Object.DestroyImmediate(rimGo);
            Debug.Log("WARRIOR PREVIEW DONE: " + shot + " stills in " + outDir);
        }

        // ------------------------------------------------------------------ numeric validation
        [MenuItem("Rift Survivors/Validate Warrior")]
        public static void Validate()
        {
            int problems = 0;
            GameObject warrior = PlayerController.SpawnWarriorModel(null, Vector3.zero, 1.8f);
            if (warrior == null)
            {
                Debug.LogError("WARRIOR VALIDATE: spawn failed");
                return;
            }
            var animator = warrior.GetComponent<Animator>();
            Debug.Log($"WARRIOR VALIDATE: animator={(animator != null)} controller={(animator != null && animator.runtimeAnimatorController != null)} renderer={(warrior.GetComponentInChildren<SkinnedMeshRenderer>() != null)}");

            Transform Bone(string rel)
            {
                Transform t = warrior.transform.Find(Root + rel);
                if (t == null) Debug.LogError("WARRIOR VALIDATE: missing bone " + rel);
                return t;
            }
            Transform head = Bone("/pelvis/spine/chest/neck/head");
            Transform hand = Bone("/pelvis/spine/chest/clavicle.R/upper_arm.R/forearm.R/hand.R");
            Transform footL = Bone("/pelvis/thigh.L/shin.L/foot.L");
            Transform footR = Bone("/pelvis/thigh.R/shin.R/foot.R");
            Transform pelvis = Bone("/pelvis");

            var clips = LoadClips();
            var rows = new List<string>();
            foreach (string name in Clips)
            {
                if (!clips.TryGetValue(name, out AnimationClip clip))
                {
                    Debug.LogError("WARRIOR VALIDATE: missing clip " + name);
                    problems++;
                    continue;
                }
                Vector3 handMin = Vector3.one * float.MaxValue, handMax = Vector3.one * float.MinValue;
                float footMin = float.MaxValue, footMax = float.MinValue;
                float prevFootL = 0f, prevFootR = 0f, alt = 0f;
                const int n = 12;
                for (int i = 0; i <= n; i++)
                {
                    clip.SampleAnimation(warrior, clip.length * i / n);
                    Vector3 h = hand.position;
                    handMin = Vector3.Min(handMin, h);
                    handMax = Vector3.Max(handMax, h);
                    float yL = footL.position.y, yR = footR.position.y;
                    footMin = Mathf.Min(footMin, yL, yR);
                    footMax = Mathf.Max(footMax, yL, yR);
                    if (i > 0) alt = Mathf.Max(alt, Mathf.Abs((yL - yR) - (prevFootL - prevFootR)));
                    prevFootL = yL;
                    prevFootR = yR;
                }
                float spread = (handMax - handMin).magnitude;
                bool air = name == "Jump" || name == "Death";
                bool ok = spread > (name == "Idle" ? 0.01f : 0.05f) && (air || footMin > -0.12f);
                if (!ok) problems++;
                rows.Add($"{name,-14} handSpread={spread:0.000} footMinY={footMin:0.000} footMaxY={footMax:0.000} legAlternation={alt:0.000} {(ok ? "OK" : "FAIL")}");
            }
            foreach (string row in rows) Debug.Log("WARRIOR VALIDATE: " + row);
            Object.DestroyImmediate(warrior);

            problems += ValidateAnimatorLogic();
            Debug.Log("WARRIOR VALIDATE DONE: " + problems + " problem(s)");
            if (problems > 0) throw new System.Exception("WARRIOR VALIDATE: " + problems + " problem(s)");
        }

        static int ValidateAnimatorLogic()
        {
            int problems = 0;
            var warrior = new GameObject("AnimatorProbe");
            var animator = warrior.AddComponent<Animator>();
            animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("WarriorAnimator");
            if (animator.runtimeAnimatorController == null)
            {
                Debug.LogError("WARRIOR VALIDATE: WarriorAnimator missing");
                Object.DestroyImmediate(warrior);
                return 1;
            }
            PlayableGraph graph = PlayableGraph.Create("WarriorValidate");
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Animation", animator);
            AnimatorControllerPlayable ctrl = AnimatorControllerPlayable.Create(graph, (AnimatorController)animator.runtimeAnimatorController);
            output.SetSourcePlayable(ctrl);
            graph.Play();

            string Current()
            {
                AnimatorStateInfo st = ctrl.GetCurrentAnimatorStateInfo(0);
                foreach (string s in new[] { "Idle", "Locomotion", "Attack1", "Attack2", "Hit", "Death", "Jump" })
                    if (st.IsName(s)) return s;
                return "?";
            }
            void Expect(string label, string expected, float timeout = 1.4f)
            {
                // the graph applies parameter changes on the next update, and cross-fades take
                // their duration - poll in small steps until the animator settles on the state
                float t = 0f;
                string got = Current();
                while (got != expected && t < timeout)
                {
                    graph.Evaluate(0.05f);
                    t += 0.05f;
                    got = Current();
                }
                bool ok = got == expected;
                if (!ok) problems++;
                Debug.Log($"WARRIOR VALIDATE: animator {label,-18} expected={expected,-10} got={got,-10} after={t:0.00}s {(ok ? "OK" : "FAIL")}");
            }

            ctrl.SetFloat("Speed", 0f);
            graph.Evaluate(0.2f);
            Expect("default", "Idle");

            ctrl.SetFloat("Speed", 0.5f);
            Expect("speed 0.5", "Locomotion");

            ctrl.SetInteger("AttackIndex", 0);
            ctrl.SetTrigger("Attack");
            Expect("attack index 0", "Attack1");
            Expect("after attack1", "Locomotion", 2.0f);

            ctrl.SetInteger("AttackIndex", 1);
            ctrl.SetTrigger("Attack");
            Expect("attack index 1", "Attack2");
            Expect("after attack2", "Locomotion", 2.0f);

            ctrl.SetTrigger("Hit");
            Expect("hit", "Hit");
            Expect("after hit", "Locomotion", 1.5f);

            ctrl.SetBool("Airborne", true);
            Expect("airborne", "Jump");
            ctrl.SetBool("Airborne", false);
            ctrl.SetFloat("Speed", 0f);
            Expect("landed", "Idle");

            ctrl.SetBool("Dead", true);
            Expect("dead", "Death");
            graph.Evaluate(2.0f);
            Expect("dead holds", "Death");

            graph.Destroy();
            Object.DestroyImmediate(warrior);
            return problems;
        }

        static Dictionary<string, AnimationClip> LoadClips()
        {
            return AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .GroupBy(c => c.name)
                .ToDictionary(gr => gr.Key, gr => gr.First());
        }
    }
}
