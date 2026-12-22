UnityEditor.AssetDatabase.Refresh();
var clips = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Rift/Resources/Art/Models/SM_WarriorKnight.fbx")
    .OfType<UnityEngine.AnimationClip>()
    .Where(c => !c.name.StartsWith("__preview__"))
    .Select(c => c.name + " [" + c.length.ToString("F2") + "s]")
    .ToArray();
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt",
    "clips (" + clips.Length + "):\n" + string.Join("\n", clips));
UnityEngine.Debug.Log("DIAG written");
