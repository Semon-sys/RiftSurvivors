using System.IO;
using RiftSurvivors.Fx;
using UnityEditor;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Renders the restyled models through ModelLibrary (shared painted atlas + ink materials)
    /// so the in-engine look can be checked without play mode. One PNG per model.
    /// Output: Screenshots/riftart/&lt;index&gt;_&lt;name&gt;.png
    /// </summary>
    public static class RiftArtPreview
    {
        static readonly string[] Lineup =
        {
            "char_fox", "enemy_goblin", "enemy_slime", "prop_chest",
            "prop_pine_tree", "wpn_sword", "pickup_coin", "prop_shrine_greed",
        };

        [MenuItem("Rift Survivors/Setup Restyled Models")]
        public static void SetupImporters()
        {
            string dir = Path.Combine("Assets", "Rift", "Resources", "Art", "ModelsRestyled");
            int changed = 0;
            foreach (string file in Directory.GetFiles(dir, "*.fbx", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer == null) continue;
                importer.useFileScale = false;   // geometry is authored in metres - no unit conversion
                importer.globalScale = 1f;
                
                importer.importCameras = false;
                importer.importLights = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.SaveAndReimport();
                changed++;
            }
            Debug.Log("RIFTART SETUP: " + changed + " importers configured");
        }

        [MenuItem("Rift Survivors/Preview Restyled Models")]
        public static void Capture()
        {
            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots", "riftart");
            Directory.CreateDirectory(outDir);

            var root = new GameObject("RiftArtLineup");
            var lightGo = new GameObject("RA_Sun");
            var sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.4f;
            sun.color = new Color(1f, 0.94f, 0.85f);
            lightGo.transform.rotation = Quaternion.Euler(42f, -130f, 0f);
            var fillGo = new GameObject("RA_Fill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.8f;
            fill.color = new Color(0.5f, 0.7f, 1f);
            fillGo.transform.rotation = Quaternion.Euler(25f, 55f, 0f);

            var camGo = new GameObject("RA_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.13f, 0.19f);
            cam.orthographic = true;

            int shot = 0;
            foreach (string name in Lineup)
            {
                GameObject go = ModelLibrary.Spawn(name, root.transform, Vector3.zero, 1f, null);
                if (go == null)
                {
                    Debug.LogWarning("RIFTART PREVIEW: missing " + name);
                    continue;
                }
                Bounds b = default;
                bool has = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
                }
                Debug.Log($"RIFTART PREVIEW: {name} center={b.center} size={b.size}");
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf = r.GetComponent<MeshFilter>();
                    Debug.Log($"RIFTART PREVIEW: {name} goScale={go.transform.localScale} renderer={r.name} lossyScale={r.transform.lossyScale} localPos={r.transform.localPosition} meshBounds={(mf != null ? mf.sharedMesh.bounds.size.ToString() : "-")} worldBounds={r.bounds.size}");
                }
                float size = Mathf.Max(b.size.x, b.size.y, b.size.z) * 1.35f;
                cam.orthographicSize = Mathf.Max(0.25f, size * 0.5f);
                Vector3 dir = new Vector3(-0.62f, 0.35f, 1f).normalized;
                cam.transform.position = b.center + dir * 8f;
                cam.transform.LookAt(b.center);
                var rt = new RenderTexture(512, 512, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(512, 512, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(outDir, $"{shot++:00}_{name}.png"), tex.EncodeToPNG());
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(go);
            }

            Object.DestroyImmediate(root);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(lightGo);
            Object.DestroyImmediate(fillGo);
            Debug.Log("RIFTART PREVIEW DONE: " + outDir);
        }
    }
}
