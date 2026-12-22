var sb = new System.Text.StringBuilder();
var anim = UnityEngine.Object.FindObjectsByType<UnityEngine.Animator>().FirstOrDefault(a => a.gameObject.name == "char_warrior_custom");
if (anim == null) sb.AppendLine("menu warrior not found");
else
{
    for (var t = anim.transform; t != null; t = t.parent)
        sb.AppendLine(t.name + " localScale=" + t.localScale.ToString("F4") + " lossy=" + t.lossyScale.ToString("F4"));
    var r = anim.GetComponentInChildren<UnityEngine.SkinnedMeshRenderer>();
    if (r != null) sb.AppendLine("renderer bounds=" + r.bounds.size.ToString("F4") + " localBounds=" + r.localBounds.size.ToString("F4"));
}
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
