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
    W(step.PadRight(24) + " cur=" + HashName(st.shortNameHash).PadRight(15) + " next=" + nx + " sliding=" + anim.GetBool("Sliding") + " airborne=" + anim.GetBool("Airborne"));
}

anim.SetFloat("Speed", 0.5f);
anim.SetBool("Sliding", true);
for (int i = 0; i < 6; i++)
{
    anim.Update(0.2f);
    Dump("update " + i);
}
anim.SetBool("Airborne", true);
anim.Update(0.2f);
Dump("airborne=true");
anim.Update(0.4f);
Dump("+0.4s");
anim.SetBool("Airborne", false);
anim.Update(0.2f);
Dump("airborne=false");
anim.Update(0.4f);
Dump("+0.4s");
anim.SetBool("Sliding", false);
anim.Update(0.4f);
Dump("sliding=false");

UnityEngine.Object.DestroyImmediate(go);
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
