var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

var prefab = UnityEngine.Resources.Load<UnityEngine.GameObject>("Art/Models/char_warrior_custom");
var inst = UnityEngine.Object.Instantiate(prefab);
var anim = inst.GetComponentInChildren<UnityEngine.Animator>(true);
inst.transform.position = new UnityEngine.Vector3(1000, 0, 0); // keep it out of the way

UnityEngine.Bounds BoundsOf()
{
    UnityEngine.Bounds b = default; bool has = false;
    foreach (var r in inst.GetComponentsInChildren<UnityEngine.Renderer>(true))
    {
        if (!r.enabled) continue;
        if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
    }
    return b;
}

W("rest bounds: " + BoundsOf().size.ToString("F3"));
if (anim == null) anim = inst.AddComponent<UnityEngine.Animator>();
anim.runtimeAnimatorController = UnityEngine.Resources.Load<UnityEngine.RuntimeAnimatorController>("WarriorAnimator");
anim.Update(0f);
W("posed bounds (Idle t=0): " + BoundsOf().size.ToString("F3"));

UnityEngine.Object.DestroyImmediate(inst);

foreach (var path in new[] { "Assets/Rift/Resources/Art/Models/char_warrior_custom.fbx", "Assets/Rift/Resources/Art/Models/SM_WarriorKnight.fbx" })
{
    foreach (var clip in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path).OfType<UnityEngine.AnimationClip>().Where(c => c.name.EndsWith("Idle") && !c.name.StartsWith("__preview__")))
    {
        W("clip " + System.IO.Path.GetFileName(path) + " :: " + clip.name);
        foreach (var b in UnityEditor.AnimationUtility.GetCurveBindings(clip))
        {
            if (!b.propertyName.StartsWith("m_LocalPosition")) continue;
            if (!(b.path.Contains("pelvis") || b.path.EndsWith("root"))) continue;
            var c = UnityEditor.AnimationUtility.GetEditorCurve(clip, b);
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var k in c.keys) { lo = UnityEngine.Mathf.Min(lo, k.value); hi = UnityEngine.Mathf.Max(hi, k.value); }
            W("  " + b.path + " " + b.propertyName + " min=" + lo.ToString("F4") + " max=" + hi.ToString("F4"));
        }
    }
}
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
