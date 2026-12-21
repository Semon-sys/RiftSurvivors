using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Audits every model in Art/ModelsRestyled plus char_warrior_custom.fbx: mesh names, vertex and
    /// triangle counts, bounds height, pivot offset, embedded clip names, materials/shader names and
    /// texture filter modes. Writes a JSON report and a readable log line per model.
    /// Menu: Rift Survivors/Audit Models
    /// </summary>
    public static class RiftAssetAudit
    {
        const string RestyledDir = "Assets/Rift/Resources/Art/ModelsRestyled";
        const string WarriorPath = "Assets/Rift/Resources/Art/Models/char_warrior_custom.fbx";
        const string ReportPath = "Screenshots/audit_models.json";

        [MenuItem("Rift Survivors/Audit Models")]
        public static void Audit()
        {
            var report = new List<string>();
            var models = new List<string>();
            if (Directory.Exists(RestyledDir))
                models.AddRange(Directory.GetFiles(RestyledDir, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')));
            if (File.Exists(WarriorPath)) models.Add(WarriorPath);

            var textureInfo = new Dictionary<string, string>();
            var materialInfo = new Dictionary<string, string>();
            var json = new StringBuilder();
            json.Append("{\"models\":[");
            bool firstModel = true;
            foreach (string path in models)
            {
                var lines = new List<string>();
                int verts = 0, tris = 0;
                float minY = float.MaxValue, maxY = float.MinValue;
                var clips = new List<string>();
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is Mesh mesh)
                    {
                        verts += mesh.vertexCount;
                        tris += mesh.triangles.Length / 3;
                        minY = Mathf.Min(minY, mesh.bounds.min.y);
                        maxY = Mathf.Max(maxY, mesh.bounds.max.y);
                        lines.Add($"mesh {mesh.name} v={mesh.vertexCount} t={mesh.triangles.Length / 3}");
                    }
                    else if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    {
                        clips.Add(clip.name);
                    }
                    else if (asset is Material mat)
                    {
                        string shader = mat.shader != null ? mat.shader.name : "NULL";
                        lines.Add($"mat {mat.name} shader={shader}");
                        materialInfo[mat.name + "@" + path] = shader;
                        foreach (string prop in new[] { "_BaseMap", "_MainTex", "_EmissionMap" })
                        {
                            if (!mat.HasProperty(prop)) continue;
                            var tex = mat.GetTexture(prop) as Texture2D;
                            if (tex == null) continue;
                            string tp = AssetDatabase.GetAssetPath(tex);
                            var importer = AssetImporter.GetAtPath(tp) as TextureImporter;
                            textureInfo[tp] = importer != null ? $"filter={importer.filterMode} mips={importer.mipmapEnabled} max={importer.maxTextureSize}" : "?";
                        }
                    }
                }
                string name = Path.GetFileNameWithoutExtension(path);
                string summary = $"AUDIT {name}: v={verts} t={tris} height={(maxY - minY):0.000} pivotMinY={minY:0.000} clips={clips.Count} [{string.Join(",", clips.Take(12))}]";
                Debug.Log(summary);
                foreach (string l in lines.Where(l => l.StartsWith("mat "))) Debug.Log("  AUDIT " + name + " " + l);
                report.Add(summary);
                if (!firstModel) json.Append(',');
                firstModel = false;
                json.Append($"{{\"model\":\"{name}\",\"path\":\"{path}\",\"verts\":{verts},\"tris\":{tris},\"height\":{maxY - minY:0.000},\"pivotMinY\":{minY:0.000},\"clips\":[{string.Join(",", clips.Select(c => "\"" + c + "\""))}]}}");
            }
            json.Append("],\"materials\":{");
            json.Append(string.Join(",", materialInfo.Select(kv => $"\"{kv.Key.Replace('@', ' ')}\":\"{kv.Value}\"")));
            json.Append("},\"textures\":{");
            json.Append(string.Join(",", textureInfo.Select(kv => $"\"{kv.Key}\":\"{kv.Value}\"")));
            json.Append("}}");
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, json.ToString());
            Debug.Log("AUDIT DONE: " + models.Count + " models -> " + ReportPath);
        }
    }
}
