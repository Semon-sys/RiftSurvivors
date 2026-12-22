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
    W(step.PadRight(26) + " cur=" + HashName(st.shortNameHash).PadRight(15) + " norm=" + st.normalizedTime.ToString("F2") + " next=" + nx);
}

anim.SetFloat("Speed", 0.5f);
anim.Update(0.2f);
Dump("speed 0.5 (run)");
anim.SetBool("Sliding", true);
anim.Update(0.1f);
Dump("sliding=true");
anim.Update(0.3f);
Dump("+0.3s");
anim.SetBool("Airborne", true);
anim.Update(0.1f);
Dump("airborne=true");
anim.Update(0.5f);
Dump("+0.5s");
anim.SetBool("Airborne", false);
anim.Update(0.1f);
Dump("airborne=false");
anim.Update(0.5f);
Dump("+0.5s");
anim.SetBool("Sliding", false);
anim.Update(0.1f);
Dump("sliding=false");
anim.Update(0.5f);
Dump("+0.5s");

UnityEngine.Object.DestroyImmediate(go);
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
