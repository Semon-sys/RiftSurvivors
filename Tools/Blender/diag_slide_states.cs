var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

var go = RiftSurvivors.Gameplay.PlayerController.SpawnWarriorModel(null, UnityEngine.Vector3.zero, 1.8f);
var anim = go.GetComponentInChildren<UnityEngine.Animator>(true);
bool InState(UnityEngine.Animator a, string name)
{
    if (a.GetCurrentAnimatorStateInfo(0).IsName(name)) return true;
    return a.IsInTransition(0) && a.GetNextAnimatorStateInfo(0).IsName(name);
}
string Current(UnityEngine.Animator a)
{
    string cur = "?";
    foreach (var candidate in new[] { "Idle", "Locomotion", "Jump", "Air_Fall", "Land", "Slide_Enter", "Slide_Loop", "Slide_Hop_Launch", "Attack1", "Hit", "Death" })
        if (InState(a, candidate)) cur = candidate;
    return cur;
}

anim.SetFloat("Speed", 0.5f);
anim.Update(0.05f);
W("start (Speed .5)            -> " + Current(anim));
anim.SetBool("Sliding", true);
anim.Update(0.1f);
W("Sliding=true               -> " + Current(anim));
anim.Update(1.0f);
W("after enter                 -> " + Current(anim));
anim.SetBool("Airborne", true);
anim.Update(0.1f);
W("Airborne=true (slide hop)   -> " + Current(anim));
anim.Update(1.0f);
W("after hop                   -> " + Current(anim));
anim.SetBool("Airborne", false);
anim.Update(0.1f);
W("Airborne=false (landing)    -> " + Current(anim));
anim.Update(1.0f);
W("after land                  -> " + Current(anim));

UnityEngine.Object.DestroyImmediate(go);
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
