var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

foreach (var path in new[] { "Assets/Rift/Resources/Art/Models/char_warrior_custom.fbx", "Assets/Rift/Resources/Art/Models/SM_WarriorKnight.fbx" })
{
    foreach (var clip in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path).OfType<UnityEngine.AnimationClip>().Where(c => c.name.EndsWith("Idle") && !c.name.StartsWith("__preview__")))
    {
        W("clip " + System.IO.Path.GetFileName(path) + " :: " + clip.name);
        int scaleCurves = 0, objectCurves = 0;
        foreach (var b in UnityEditor.AnimationUtility.GetCurveBindings(clip))
        {
            if (b.propertyName.StartsWith("m_LocalScale"))
            {
                scaleCurves++;
                var c = UnityEditor.AnimationUtility.GetEditorCurve(clip, b);
                if (scaleCurves <= 3) W("  SCALE " + b.path + " " + b.propertyName + " v0=" + c.Evaluate(0).ToString("F4"));
            }
            if (b.path == "RIG_WarriorKnight" || b.path == "RIG_WarriorKnight/root")
            {
                objectCurves++;
                if (!b.propertyName.StartsWith("m_LocalPosition") || b.path == "RIG_WarriorKnight")
                {
                    var c = UnityEditor.AnimationUtility.GetEditorCurve(clip, b);
                    W("  OBJ " + b.path + " " + b.propertyName + " v0=" + c.Evaluate(0).ToString("F4"));
                }
            }
        }
        W("  scale curves total: " + scaleCurves + " root-related curves: " + objectCurves);
    }
}
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
