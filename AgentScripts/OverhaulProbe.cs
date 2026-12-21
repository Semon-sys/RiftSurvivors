using System.Reflection;
using System.Text;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Visuals;
using UnityEngine;

if (!Application.isPlaying) return "not playing";
GameDirector director = GameDirector.I;
if (director == null || director.Player == null) return "no player";

var sb = new StringBuilder();

int renderers = 0;
int vertices = 0;
foreach (MeshFilter f in director.Player.GetComponentsInChildren<MeshFilter>())
{
    renderers++;
    if (f.sharedMesh != null) vertices += f.sharedMesh.vertexCount;
}
foreach (SkinnedMeshRenderer r in director.Player.GetComponentsInChildren<SkinnedMeshRenderer>())
{
    renderers++;
    if (r.sharedMesh != null) vertices += r.sharedMesh.vertexCount;
}
sb.AppendLine("warrior renderers=" + renderers + " vertices=" + vertices);

int seed1 = TerrainField.CurrentSeed;
Vector2 portal1 = Vector2.zero;
Vector2 drake1 = Vector2.zero;
foreach (GenerativeMapBuilder.PoiPlacement poi in TerrainField.Current.Pois)
{
    if (poi.Name == "BossPortal") portal1 = poi.Position;
    if (poi.Name == "DrakePit") drake1 = poi.Position;
}
float h1 = TerrainField.SampleHeight(20f, 20f);

MethodInfo startRun = typeof(GameDirector).GetMethod("StartRun", BindingFlags.NonPublic | BindingFlags.Instance);
startRun.Invoke(director, null);

int seed2 = TerrainField.CurrentSeed;
Vector2 portal2 = Vector2.zero;
Vector2 drake2 = Vector2.zero;
foreach (GenerativeMapBuilder.PoiPlacement poi in TerrainField.Current.Pois)
{
    if (poi.Name == "BossPortal") portal2 = poi.Position;
    if (poi.Name == "DrakePit") drake2 = poi.Position;
}
float h2 = TerrainField.SampleHeight(20f, 20f);

sb.AppendLine("run1 seed=" + seed1 + " BossPortal=" + portal1.ToString("F1") + " DrakePit=" + drake1.ToString("F1") + " h(20,20)=" + h1.ToString("F2"));
sb.AppendLine("run2 seed=" + seed2 + " BossPortal=" + portal2.ToString("F1") + " DrakePit=" + drake2.ToString("F1") + " h(20,20)=" + h2.ToString("F2"));
sb.AppendLine("mapsDiffer=" + (seed1 != seed2 && (portal1 != portal2 || Mathf.Abs(h1 - h2) > 0.01f)));
return sb.ToString();
