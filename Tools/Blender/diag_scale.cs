var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

string[] paths = { "Assets/Rift/Resources/Art/Models/char_warrior_custom.fbx", "Assets/Rift/Resources/Art/Models/SM_WarriorKnight.fbx" };
foreach (var path in paths)
{
    W("=== " + System.IO.Path.GetFileName(path));
    var importer = (UnityEditor.ModelImporter)UnityEditor.AssetImporter.GetAtPath(path);
    W("globalScale=" + importer.globalScale + " useFileScale=" + importer.useFileScale + " fileScale=" + importer.fileScale);
    foreach (var clip in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path).OfType<UnityEngine.AnimationClip>().Where(c => !c.name.StartsWith("__preview__") && c.name.EndsWith("Idle")))
    {
        W(" clip " + clip.name + " frameRate=" + clip.frameRate + " len=" + clip.length);
        foreach (var b in UnityEditor.AnimationUtility.GetCurveBindings(clip))
        {
            if (!b.path.Contains("pelvis") || b.propertyName != "m_LocalPosition") continue;
            var curve = UnityEditor.AnimationUtility.GetEditorCurve(clip, b);
            W("  pelvis pos path=" + b.path + " keys=" + curve.length + " v0=" + curve.Evaluate(0) + " vmid=" + curve.Evaluate(clip.length / 2));
        }
    }
    var model = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
    if (model != null)
    {
        W(" model root scale=" + model.transform.localScale);
        foreach (var t in model.GetComponentsInChildren<UnityEngine.Transform>(true))
            if (t.name == "pelvis") W("  pelvis rest localPos=" + t.localPosition + " lossyScale=" + t.lossyScale);
    }
}
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
