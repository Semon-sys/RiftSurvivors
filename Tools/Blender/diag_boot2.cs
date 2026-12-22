var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

W("frames: " + UnityEngine.Time.frameCount);
var dir = UnityEngine.Object.FindAnyObjectByType<RiftSurvivors.Gameplay.GameDirector>(UnityEngine.FindObjectsInactive.Include);
W("director: " + (dir == null ? "NOT FOUND" : dir.name));
if (dir != null)
{
    foreach (var p in typeof(RiftSurvivors.Gameplay.GameDirector).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
    {
        try { W("  prop " + p.Name + " = " + p.GetValue(dir)); } catch { }
    }
}
var pc = UnityEngine.Object.FindAnyObjectByType<RiftSurvivors.Gameplay.PlayerController>(UnityEngine.FindObjectsInactive.Include);
W("player: " + (pc == null ? "NOT FOUND" : pc.name + " active=" + pc.gameObject.activeInHierarchy));

var animators = UnityEngine.Object.FindObjectsByType<UnityEngine.Animator>(UnityEngine.FindObjectsInactive.Include);
W("animators: " + animators.Length);
foreach (var a in animators)
{
    var smr = a.GetComponentInChildren<UnityEngine.SkinnedMeshRenderer>(true);
    W("  " + a.gameObject.name + " on " + a.transform.root.name +
      " ctrl=" + (a.runtimeAnimatorController == null ? "NULL" : a.runtimeAnimatorController.name) +
      " mesh=" + (smr == null ? "-" : smr.sharedMesh.name) +
      " skelLossy=" + (smr == null || smr.rootBone == null ? "-" : smr.rootBone.lossyScale.ToString("F3")) +
      " bounds=" + (smr == null ? "-" : smr.bounds.size.ToString("F3")));
}
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
