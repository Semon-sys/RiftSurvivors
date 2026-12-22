var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

var pcAll = UnityEngine.Object.FindAnyObjectByType<RiftSurvivors.Gameplay.PlayerController>(UnityEngine.FindObjectsInactive.Include);
W("player (incl inactive): " + (pcAll == null ? "NOT FOUND" : pcAll.name + " active=" + pcAll.gameObject.activeInHierarchy));

var dir = UnityEngine.Object.FindAnyObjectByType<RiftSurvivors.Gameplay.GameDirector>();
var stateProp = typeof(RiftSurvivors.Gameplay.GameDirector).GetProperty("State");
W("director state: " + (stateProp != null ? stateProp.GetValue(dir).ToString() : "no State property"));

foreach (var anim in UnityEngine.Object.FindObjectsByType<UnityEngine.Animator>())
{
    var smr = anim.GetComponentInChildren<UnityEngine.SkinnedMeshRenderer>();
    W("anim " + anim.gameObject.name + " on " + anim.transform.root.name +
      " mesh=" + (smr == null ? "-" : smr.sharedMesh.name) +
      " rootBone=" + (smr == null || smr.rootBone == null ? "-" : smr.rootBone.name) +
      " skelLossy=" + (smr == null || smr.rootBone == null ? "-" : smr.rootBone.lossyScale.ToString("F3")));
    if (smr != null && smr.rootBone != null)
    {
        var pelvis = smr.rootBone.GetComponentsInChildren<UnityEngine.Transform>(true).FirstOrDefault(t => t.name == "pelvis");
        if (pelvis != null) W("   pelvis localPos=" + pelvis.localPosition.ToString("F4"));
    }
}

System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
