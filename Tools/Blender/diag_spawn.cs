var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

var go = RiftSurvivors.Gameplay.PlayerController.SpawnWarriorModel(null, UnityEngine.Vector3.zero, 1.8f);
W("SpawnWarriorModel -> " + (go == null ? "NULL" : go.name + "  localScale=" + go.transform.localScale.ToString("F4")));
if (go != null)
{
    foreach (var r in go.GetComponentsInChildren<UnityEngine.Renderer>(true))
        W("  " + r.gameObject.name + " enabled=" + r.enabled + " bounds=" + r.bounds.size.ToString("F4"));
}
UnityEngine.Object.DestroyImmediate(go);

// manual reproduction to find which step explodes
var prefab = UnityEngine.Resources.Load<UnityEngine.GameObject>("Art/Models/char_warrior_custom");
var inst = UnityEngine.Object.Instantiate(prefab);
inst.transform.position = new UnityEngine.Vector3(500, 0, 0);

UnityEngine.Bounds B()
{
    UnityEngine.Bounds b = default; bool has = false;
    foreach (var r in inst.GetComponentsInChildren<UnityEngine.Renderer>(true))
    {
        if (!r.enabled) continue;
        if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
    }
    return b;
}

W("instantiate bounds: " + B().size.ToString("F4"));
var anim = inst.GetComponentInChildren<UnityEngine.Animator>(true);
if (anim == null) anim = inst.AddComponent<UnityEngine.Animator>();
anim.runtimeAnimatorController = UnityEngine.Resources.Load<UnityEngine.RuntimeAnimatorController>("WarriorAnimator");
W("with controller bounds: " + B().size.ToString("F4"));
anim.Update(0f);
W("after Update(0) bounds: " + B().size.ToString("F4"));
UnityEngine.Object.DestroyImmediate(inst);

System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
