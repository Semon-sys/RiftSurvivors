var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

string[] Names = { "Idle", "Locomotion", "Jump", "Air_Fall", "Land", "Slide_Enter", "Slide_Loop", "Slide_Hop_Launch", "Attack1", "Attack2", "Hit", "Death" };
string HashName(int hash)
{
    foreach (var n in Names) if (UnityEngine.Animator.StringToHash(n) == hash) return n;
    return "#" + hash;
}

var go = RiftSurvivors.Gameplay.PlayerController.SpawnWarriorModel(null, UnityEngine.Vector3.zero, 1.8f);
var anim = go.GetComponentInChildren<UnityEngine.Animator>(true);
void Dump(string step)
{
    var st = anim.GetCurrentAnimatorStateInfo(0);
    var nx = anim.IsInTransition(0) ? HashName(anim.GetNextAnimatorStateInfo(0).shortNameHash) : "-";
    W(step.PadRight(30) + " cur=" + HashName(st.shortNameHash).PadRight(15) + " next=" + nx);
}

anim.SetFloat("Speed", 0.5f);
anim.Update(0.5f);
Dump("settled in run");
anim.SetBool("Sliding", true);
anim.Update(0.1f);
Dump("sliding=true");
anim.Update(0.3f);
Dump("+0.3s (loop)");
anim.SetBool("Airborne", true);
anim.Update(0.1f);
Dump("airborne=true (hop)");
anim.Update(0.3f);
Dump("+0.3s (air)");
anim.SetBool("Airborne", false);
anim.Update(0.1f);
Dump("airborne=false (land)");
anim.SetBool("Sliding", false);
anim.Update(0.5f);
Dump("sliding=false +0.5s");

UnityEngine.Object.DestroyImmediate(go);
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
