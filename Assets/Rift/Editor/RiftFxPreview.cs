using System.Collections.Generic;
using System.IO;
using RiftSurvivors.Fx;
using UnityEditor;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Headless verification for the FX layer: a numeric audit (parts, shaders, textures, pool reuse,
    /// every effect evaluated over its whole timeline) and 5-frame filmstrip renders per effect.
    /// Menu: Rift Survivors/Audit FX, Rift Survivors/Render FX Preview
    /// </summary>
    public static class RiftFxPreview
    {
        const string OutDir = "Screenshots/riftfx";
        const int Width = 960;
        const int Height = 540;
        static readonly float[] SampleFractions = { 0.08f, 0.25f, 0.45f, 0.70f, 0.95f };

        // ---------------------------------------------------------------- audit

        [MenuItem("Rift Survivors/Audit FX")]
        public static void Audit()
        {
            int problems = 0;
            var lines = new List<string>();

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Rift/Resources/Fx/Textures" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                if (importer.filterMode != FilterMode.Point || importer.mipmapEnabled)
                {
                    problems++;
                    lines.Add("PROBLEM texture " + path + " filter=" + importer.filterMode + " mips=" + importer.mipmapEnabled);
                }
            }

            problems += CheckEffect("arc", () => CombatFx.SpawnArc(Vector3.up * 0.9f, Vector3.forward, 2.5f, Color.cyan), 0.40f, 4, lines);
            problems += CheckEffect("impact", () => CombatFx.SpawnImpact(Vector3.up, Color.white, 1f), 0.34f, 12, lines);
            problems += CheckEffect("nova", () => CombatFx.SpawnNova(Vector3.zero, 2.2f, Color.cyan), 0.62f, 12, lines);
            problems += CheckEffect("shield", () => CombatFx.SpawnShield(Vector3.up * 0.9f, 1.05f, Color.cyan), 0.46f, 10, lines);
            problems += CheckEffect("heal", () => CombatFx.SpawnHeal(Vector3.zero, true), 1.7f, 16, lines);

            // charge aura: progress-driven, not pooled
            ChargeFx aura = ChargeFx.Create(Vector3.zero, Color.cyan);
            for (int i = 0; i <= 10; i++) aura.PreviewAt(i / 10f, i * 0.15f);
            lines.Add("AUDIT charge: parts=" + aura.transform.childCount);
            Object.DestroyImmediate(aura.gameObject);

            // pool reuse: 300 spawn/return cycles must not create more than the initial object
            RiftFxPool.ClearImmediate();
            for (int i = 0; i < 300; i++)
            {
                GameObject go = RiftFxPool.Rent("impact");
                RiftFxPool.Return("impact", go);
            }
            int created = RiftFxPool.CreatedCount("impact");
            int active = RiftFxPool.ActiveCount("impact");
            if (created > 1 || active != 0)
            {
                problems++;
                lines.Add("PROBLEM pool impact: created=" + created + " active=" + active + " (expected 1/0)");
            }
            else
            {
                lines.Add("AUDIT pool impact: created=" + created + " active=" + active + " pooled=" + RiftFxPool.PooledCount("impact"));
            }
            RiftFxPool.ClearImmediate();

            foreach (string line in lines) Debug.Log(line);
            Debug.Log("FXAUDIT DONE problems=" + problems);
        }

        static int CheckEffect(string name, System.Action spawn, float duration, int minParts, List<string> lines)
        {
            RiftFxPool.ClearImmediate();
            spawn();
            RiftFxPlayer player = ActivePlayer();
            if (player == null)
            {
                lines.Add("PROBLEM " + name + ": no RiftFxPlayer spawned");
                return 1;
            }
            int problems = 0;
            var shaders = new HashSet<string>();
            int renderers = 0;
            foreach (FxPart part in player.Parts)
            {
                if (part.R == null) continue;
                renderers++;
                Material mat = part.R.sharedMaterial;
                if (mat == null)
                {
                    problems++;
                    lines.Add("PROBLEM " + name + ": null material on a part");
                    continue;
                }
                shaders.Add(mat.shader.name);
                if (mat.shader.name != RiftFxMaterials.PaintedShader
                    && mat.shader.name != RiftFxMaterials.ShellShader
                    && mat.shader.name != RiftFxMaterials.FallbackShader)
                {
                    problems++;
                    lines.Add("PROBLEM " + name + ": unexpected shader " + mat.shader.name);
                }
            }
            if (player.Parts.Count < minParts)
            {
                problems++;
                lines.Add("PROBLEM " + name + ": parts=" + player.Parts.Count + " < " + minParts);
            }
            for (int i = 0; i <= 10; i++) player.Evaluate(duration * i / 10f);
            lines.Add("AUDIT " + name + ": parts=" + player.Parts.Count + " renderers=" + renderers
                      + " duration=" + duration.ToString("0.00") + " shaders=[" + string.Join(",", shaders) + "] problems=" + problems);
            RiftFxPool.ClearImmediate();
            return problems;
        }

        // ---------------------------------------------------------------- renders

        [MenuItem("Rift Survivors/Render FX Preview")]
        public static void RenderAll()
        {
            Directory.CreateDirectory(OutDir);
            Camera cam = CreateCamera();
            try
            {
                RenderEffect(cam, "arc", () => CombatFx.SpawnArc(Vector3.up * 0.9f, Vector3.forward, 2.5f, Color.cyan), 0.40f);
                RenderEffect(cam, "impact", () => CombatFx.SpawnImpact(Vector3.up, Color.white, 1f), 0.34f);
                RenderEffect(cam, "nova", () => CombatFx.SpawnNova(Vector3.zero, 2.2f, Color.cyan), 0.62f);
                RenderEffect(cam, "shield", () => CombatFx.SpawnShield(Vector3.up * 0.9f, 1.05f, Color.cyan), 0.46f);
                RenderEffect(cam, "heal", () => CombatFx.SpawnHeal(Vector3.zero, true), 1.7f);
                RenderCharge(cam);
                RenderWarriorSlash(cam);
            }
            finally
            {
                Object.DestroyImmediate(cam.gameObject);
                RiftFxPool.ClearImmediate();
            }
            Debug.Log("FX PREVIEW DONE -> " + OutDir);
        }

        static void RenderEffect(Camera cam, string name, System.Action spawn, float duration)
        {
            RiftFxPool.ClearImmediate();
            spawn();
            RiftFxPlayer player = ActivePlayer();
            if (player == null)
            {
                Debug.Log("FX PREVIEW: nothing spawned for " + name);
                return;
            }
            for (int i = 0; i < SampleFractions.Length; i++)
            {
                player.Evaluate(duration * SampleFractions[i]);
                Render(cam, Path.Combine(OutDir, name + "_" + i + ".png"));
            }
            RiftFxPool.ClearImmediate();
        }

        static void RenderCharge(Camera cam)
        {
            ChargeFx aura = ChargeFx.Create(Vector3.zero, Color.cyan);
            float[] progress = { 0.15f, 0.4f, 0.65f, 0.85f, 1f };
            for (int i = 0; i < progress.Length; i++)
            {
                aura.PreviewAt(progress[i], i * 0.35f);
                Render(cam, Path.Combine(OutDir, "charge_" + i + ".png"));
            }
            Object.DestroyImmediate(aura.gameObject);
        }

        static void RenderWarriorSlash(Camera cam)
        {
            RiftFxPool.ClearImmediate();
            var warriorPrefab = Resources.Load<GameObject>("Art/Models/char_warrior_custom");
            GameObject warrior = warriorPrefab != null ? Object.Instantiate(warriorPrefab) : null;
            if (warrior != null)
            {
                warrior.transform.position = Vector3.zero;
                warrior.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            }
            CombatFx.SpawnArc(Vector3.up * 0.95f, Vector3.forward, 2.2f, new Color(1f, 0.75f, 0.25f));
            RiftFxPlayer player = ActivePlayer();
            if (player != null) player.Evaluate(0.40f * 0.25f);
            Render(cam, Path.Combine(OutDir, "slash_warrior.png"));
            if (warrior != null) Object.DestroyImmediate(warrior);
            RiftFxPool.ClearImmediate();
        }

        static RiftFxPlayer ActivePlayer()
        {
            Transform root = RiftFxPool.Root;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject child = root.GetChild(i).gameObject;
                if (!child.activeSelf) continue;
                var player = child.GetComponent<RiftFxPlayer>();
                if (player != null) return player;
            }
            return null;
        }

        static Camera CreateCamera()
        {
            var go = new GameObject("FxPreviewCamera");
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.045f, 0.07f);
            cam.transform.position = new Vector3(0f, 3.4f, -4.8f);
            cam.transform.LookAt(new Vector3(0f, 0.9f, 0f));
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;

            var lightGo = new GameObject("FxPreviewLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.95f, 0.88f);
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            return cam;
        }

        static void Render(Camera cam, string path)
        {
            var rt = new RenderTexture(Width, Height, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
        }
    }
}
