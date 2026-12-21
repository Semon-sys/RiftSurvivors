using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.UI;
using RiftSurvivors.Visuals;
using RiftSurvivors.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Reusable live Play-Mode audit probe. Every check measures the running game and logs
    /// exact numbers with a [LIVE-AUDIT] prefix; nothing here guesses. Mesh geometry always
    /// comes from <see cref="SkinnedMeshRenderer.sharedMesh"/> or <see cref="MeshFilter.sharedMesh"/>
    /// (a MeshRenderer has no sharedMesh). Screenshots are rendered into a 1920x1080
    /// RenderTexture, so they are full-resolution even when the batch-mode Game view is small.
    /// </summary>
    public static class LiveAuditProbe
    {
        public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        public static string ScreenDirectory => Path.Combine(ProjectRoot, "Logs", "qa_screens");
        public static string ReportPath => Path.Combine(ProjectRoot, "Logs", "qa_live_audit.txt");

        static readonly List<string> ReportLines = new List<string>();

        public static IReadOnlyList<string> Lines => ReportLines;

        public static void Reset()
        {
            ReportLines.Clear();
            Directory.CreateDirectory(ScreenDirectory);
        }

        public static void Log(string message)
        {
            ReportLines.Add(message);
            Debug.Log("[LIVE-AUDIT] " + message);
        }

        public static string Flush(string testName)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            var builder = new StringBuilder();
            builder.AppendLine("=== " + testName + " @ " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===");
            foreach (string line in ReportLines) builder.AppendLine(line);
            File.AppendAllText(ReportPath, builder.ToString());
            return ReportPath;
        }

        // ------------------------------------------------------------------ scene

        public static IEnumerator LoadGameScene()
        {
            SceneManager.LoadScene("RiftSurvivors", LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return null;
        }

        public static GameDirector Director => GameDirector.I;
        public static Hud Hud => Object.FindFirstObjectByType<Hud>();

        public static void InvokePrivate(object target, string method, params object[] args)
        {
            MethodInfo info = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new MissingMethodException(target.GetType().Name, method);
            info.Invoke(target, args);
        }

        public static object InvokePrivateResult(object target, string method, params object[] args)
        {
            MethodInfo info = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new MissingMethodException(target.GetType().Name, method);
            return info.Invoke(target, args);
        }

        public static T Field<T>(object target, string field)
        {
            FieldInfo info = target.GetType().GetField(field,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new MissingFieldException(target.GetType().Name, field);
            return (T)info.GetValue(target);
        }

        public static void SetField(object target, string field, object value)
        {
            FieldInfo info = target.GetType().GetField(field,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new MissingFieldException(target.GetType().Name, field);
            info.SetValue(target, value);
        }

        public static Type FindType(string simpleName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException) { continue; }
                foreach (Type type in types)
                    if (type.Name == simpleName) return type;
            }
            return null;
        }

        public static int CountType<T>() where T : Object =>
            Object.FindObjectsByType<T>(FindObjectsSortMode.None).Length;

        public static int CountType(Type type)
        {
            if (type == null || !typeof(Object).IsAssignableFrom(type)) return 0;
            return Object.FindObjectsByType(type, FindObjectsSortMode.None).Length;
        }

        // ------------------------------------------------------------- resolution

        public static void AuditNativeResolution()
        {
            Camera camera = Camera.main;
            Log("RESOLUTION screen=" + Screen.width + "x" + Screen.height +
                " camera=" + (camera != null ? camera.name : "NULL") +
                " targetTexture=" + (camera != null && camera.targetTexture != null ? camera.targetTexture.name : "null") +
                " => " + (camera != null && camera.targetTexture == null ? "NATIVE" : "DOWNSCALED"));
        }

        public static void AuditMouseInput()
        {
            EventSystem events = EventSystem.current;
            var module = events != null ? events.GetComponent<InputSystemUIInputModule>() : null;
            GraphicRaycaster raycaster = Object.FindFirstObjectByType<GraphicRaycaster>();
            Log("MOUSE eventSystem=" + (events != null) +
                " module=" + (module != null ? module.GetType().Name : "NULL") +
                " actionsAssigned=" + (module != null && module.actionsAsset != null) +
                " graphicRaycaster=" + (raycaster != null) +
                " => " + (events != null && module != null && raycaster != null ? "READY" : "BROKEN"));
        }

        // ---------------------------------------------------------------- models

        /// <summary>Measures one Resources model: path, meshes, verts, tris, world height, shaders and pink shaders. Returns the pink-shader count.</summary>
        public static int AuditModel(string name)
        {
            string path = ModelLibrary.ModelPath(name);
            GameObject model = ModelLibrary.LoadModel(name);
            if (model == null)
            {
                Log("MODEL " + name + " MISSING (path=null)");
                return 0;
            }

            int meshes = 0, vertices = 0, triangles = 0, bones = 0, unreadable = 0;
            float tallest = 0f;
            var shaders = new SortedSet<string>();
            int pink = 0;

            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = renderer.sharedMesh;
                bones += renderer.bones != null ? renderer.bones.Length : 0;
                if (mesh == null) continue;
                meshes++;
                vertices += mesh.vertexCount;
                if (mesh.isReadable) triangles += mesh.triangles.Length / 3; else unreadable++;
                tallest = Mathf.Max(tallest, mesh.bounds.size.y * Mathf.Abs(renderer.transform.lossyScale.y));
            }
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null) continue;
                meshes++;
                vertices += mesh.vertexCount;
                if (mesh.isReadable) triangles += mesh.triangles.Length / 3; else unreadable++;
                tallest = Mathf.Max(tallest, mesh.bounds.size.y * Mathf.Abs(filter.transform.lossyScale.y));
            }
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || material.shader == null) continue;
                    shaders.Add(material.shader.name);
                    if (material.shader.name == "Hidden/InternalErrorShader") pink++;
                }
            }

            Log("MODEL " + name + " path=" + path + " meshes=" + meshes + " verts=" + vertices +
                " tris=" + triangles + " unreadableMeshes=" + unreadable + " height=" + tallest.ToString("F3") + "u" +
                " bones=" + bones + " pink=" + pink + " shaders=[" + string.Join(", ", shaders) + "]");
            return pink;
        }

        /// <summary>Samples a real bone over time to prove the rig actually animates.</summary>
        public static IEnumerator MeasureBoneDelta(GameObject root, string label, float seconds)
        {
            SkinnedMeshRenderer skinned = null;
            foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.bones != null && renderer.bones.Length > 0) { skinned = renderer; break; }
            }
            if (skinned == null)
            {
                Log("BONES " + label + " none (static mesh, delta 0 by definition)");
                yield break;
            }

            Transform[] bones = skinned.bones;
            Transform[] sample = new Transform[Mathf.Min(bones.Length, 64)];
            for (int i = 0; i < sample.Length; i++) sample[i] = bones[i * bones.Length / sample.Length];
            Animator animator = skinned.GetComponentInParent<Animator>();
            string controller = animator != null && animator.runtimeAnimatorController != null
                ? animator.runtimeAnimatorController.name
                : "none";
            var startPositions = new Vector3[sample.Length];
            var startRotations = new Quaternion[sample.Length];
            for (int i = 0; i < sample.Length; i++)
            {
                startPositions[i] = sample[i].localPosition;
                startRotations[i] = sample[i].localRotation;
            }

            yield return new WaitForSeconds(seconds);

            float positionDelta = 0f;
            float angleDelta = 0f;
            for (int i = 0; i < sample.Length; i++)
            {
                if (sample[i] == null) continue;
                positionDelta = Mathf.Max(positionDelta, Vector3.Distance(startPositions[i], sample[i].localPosition));
                angleDelta = Mathf.Max(angleDelta, Quaternion.Angle(startRotations[i], sample[i].localRotation));
            }
            Log("BONES " + label + " animator=" + controller + " sampled=" + sample.Length + "/" + bones.Length +
                " maxDeltaPos=" + positionDelta.ToString("F4") +
                " maxDeltaAngle=" + angleDelta.ToString("F2") + "deg over " + seconds + "s");
        }

        // ------------------------------------------------------------ world/LoL

        public static void AuditLolAndShopCounts()
        {
            // Resolved by name so the probe survives the owning chat deleting a class.
            string[] retired =
            {
                "AbilityBar", "ChampionKit", "SummonerSpell", "Keystone",
                "ElementalDrake", "JungleCamp", "StealthBrush", "RiftPit"
            };
            var parts = new List<string>();
            foreach (string name in retired) parts.Add(name + "=" + CountTypeByName(name));
            parts.Add("shopNpcs=" + CountType<ShopNpc>());
            Log("WORLD " + string.Join(" ", parts));
        }

        /// <summary>Counts live instances of a type by simple name; 0 when the type no longer exists.</summary>
        public static int CountTypeByName(string simpleName)
        {
            return CountType(FindType(simpleName));
        }

        // ----------------------------------------------------------------- seeds

        public sealed class RunFingerprint
        {
            public int Seed;
            public string Pois;
            public float HeightAtOrigin;
            public ulong HeightHash;

            public override string ToString() =>
                "seed=" + Seed + " h(0,0)=" + HeightAtOrigin.ToString("F2") + " hash=" + HeightHash.ToString("X16") + " pois=" + Pois;
        }

        public static RunFingerprint FingerprintCurrentRun()
        {
            var builder = TerrainField.Current;
            var pois = new StringBuilder();
            for (int i = 0; i < builder.Pois.Count; i++)
            {
                if (i > 0) pois.Append(';');
                pois.Append(builder.Pois[i].Name).Append('@')
                    .Append(builder.Pois[i].Position.x.ToString("F1")).Append(',')
                    .Append(builder.Pois[i].Position.y.ToString("F1"));
            }

            const ulong offset = 1469598103934665603UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offset;
            float half = builder.WorldSize * 0.5f;
            for (int i = 0; i < 32; i++)
            {
                for (int j = 0; j < 32; j++)
                {
                    float x = -half + 2f * half * i / 31f;
                    float z = -half + 2f * half * j / 31f;
                    hash ^= (ulong)(long)Math.Round(builder.SampleHeight(x, z) * 1000.0);
                    hash *= prime;
                }
            }

            return new RunFingerprint
            {
                Seed = TerrainField.CurrentSeed,
                Pois = pois.ToString(),
                HeightAtOrigin = TerrainField.SampleHeight(0f, 0f),
                HeightHash = hash
            };
        }

        // ---------------------------------------------------------------- bhop

        public static void AuditBhopChain(PlayerController player)
        {
            MethodInfo chainHop = typeof(PlayerController).GetMethod("ChainHop",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (chainHop == null || player == null || player.Stats == null)
            {
                Log("BHOP unavailable (no ChainHop or player)");
                return;
            }

            float baseSpeed = player.Stats.MoveSpeed;
            Vector3 horizontal = new Vector3(baseSpeed, 0f, 0f);
            var speeds = new List<float>();
            for (int hop = 0; hop < 14; hop++)
            {
                horizontal = (Vector3)chainHop.Invoke(player, new object[] { horizontal });
                speeds.Add(horizontal.magnitude);
            }

            Log("BHOP base=" + baseSpeed.ToString("F2") +
                " multipliers=[" + string.Join(", ", speeds.Select(s => (s / baseSpeed).ToString("F2"))) + "]" +
                " peak=" + (speeds.Max() / baseSpeed).ToString("F2") + "x" +
                " cap=" + PlayerController.MaxHopSpeedMultiplier.ToString("F2") + "x");
        }

        /// <summary>Jumps once on the flat spawn pad and measures the real horizontal distance.</summary>
        public static IEnumerator MeasureSingleJump(PlayerController player)
        {
            Vector3 spawn = TerrainField.Snap(new Vector3(0f, 0f, 0f)) + Vector3.up * 1.2f;
            player.transform.position = spawn;
            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body != null) body.linearVelocity = Vector3.zero;
            for (int i = 0; i < 12; i++) yield return new WaitForFixedUpdate();

            if (body != null) body.linearVelocity = new Vector3(player.Stats.MoveSpeed, 0f, 0f);
            InvokePrivate(player, "Jump");
            Vector3 start = player.transform.position;
            float airTime = 0f;
            while (airTime < 4f && (airTime < 0.15f || !player.IsGrounded))
            {
                airTime += Time.deltaTime;
                yield return null;
            }
            float distance = Vector3.ProjectOnPlane(player.transform.position - start, Vector3.up).magnitude;
            Log("JUMP singleHop distance=" + distance.ToString("F2") + "u airTime=" + airTime.ToString("F2") +
                "s at moveSpeed=" + player.Stats.MoveSpeed.ToString("F2") +
                " => missionCheck(<9u)=" + (distance < 9f ? "PASS" : "FAIL"));
        }

        // -------------------------------------------------------------- pacing

        /// <summary>Waits until the wave director reaches t=10s and reports the spawn cadence.</summary>
        public static IEnumerator MeasureTenSecondPacing(GameDirector director)
        {
            object wave = Field<object>(director, "_wave");
            PropertyInfo elapsed = wave.GetType().GetProperty("Elapsed");
            PropertyInfo interval = wave.GetType().GetProperty("SpawnInterval");
            PropertyInfo speedScale = wave.GetType().GetProperty("SpeedScale");

            float guard = 0f;
            while ((float)elapsed.GetValue(wave) < 10f && guard < 30f)
            {
                guard += Time.deltaTime;
                yield return null;
            }

            Log("PACING t=" + ((float)elapsed.GetValue(wave)).ToString("F2") + "s" +
                " spawnInterval=" + ((float)interval.GetValue(wave)).ToString("F3") + "s" +
                " speedScale=" + ((float)speedScale.GetValue(wave)).ToString("F3") +
                " enemies=" + CountType<Enemy>() +
                " timeScale=" + Time.timeScale);
        }

        // ---------------------------------------------------------- screenshots

        /// <summary>
        /// Renders one real frame into a 1920x1080 RenderTexture and writes a PNG. Overlay
        /// canvases are switched to screen-space-camera for the capture and restored after.
        /// </summary>
        public static IEnumerator Capture(string fileName, int width = 1920, int height = 1080)
        {
            Camera camera = Camera.main;
            if (camera == null) { Log("CAPTURE " + fileName + " FAILED: no main camera"); yield break; }

            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length];
            var cameras = new Camera[canvases.Length];
            var planes = new float[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode;
                cameras[i] = canvases[i].worldCamera;
                planes[i] = canvases[i].planeDistance;
                if (canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = camera;
                    canvases[i].planeDistance = 1f;
                }
            }
            Canvas.ForceUpdateCanvases();

            var target = new RenderTexture(width, height, 24);
            RenderTexture previous = camera.targetTexture;
            yield return null;
            camera.targetTexture = target;
            yield return null;
            yield return null;
            camera.targetTexture = previous;

            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null) continue;
                canvases[i].renderMode = modes[i];
                canvases[i].worldCamera = cameras[i];
                canvases[i].planeDistance = planes[i];
            }

            string path = Path.Combine(ScreenDirectory, fileName);
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            int nonBlack = 0;
            try
            {
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());

                Color32[] pixels = texture.GetPixels32();
                for (int i = 0; i < pixels.Length; i += 97)
                    if (pixels[i].r + pixels[i].g + pixels[i].b > 12) nonBlack++;
            }
            finally
            {
                RenderTexture.active = active;
                Object.Destroy(texture);
                Object.Destroy(target);
            }

            long bytes = File.Exists(path) ? new FileInfo(path).Length : 0;
            Log("CAPTURE " + fileName + " " + width + "x" + height + " bytes=" + bytes +
                " litSamples=" + nonBlack + " => " + (bytes > 1000 && nonBlack > 0 ? "OK" : "SUSPICIOUS"));
        }

        /// <summary>Aims the gameplay camera at a world point (used for staged audit shots).</summary>
        public static void FrameCamera(Vector3 target, Vector3 offset)
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            var thirdPerson = camera.GetComponent<ThirdPersonCamera>();
            if (thirdPerson != null) thirdPerson.enabled = false;
            camera.transform.position = target + offset;
            camera.transform.LookAt(target);
        }

        public static void ResetTimeScale()
        {
            Time.timeScale = 1f;
        }
    }
}
