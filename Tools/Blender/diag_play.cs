var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

W("frameCount: " + UnityEngine.Time.frameCount + " time: " + UnityEngine.Time.time);
var director = UnityEngine.Object.FindAnyObjectByType<RiftSurvivors.Gameplay.GameDirector>();
W("director: " + (director == null ? "NOT FOUND" : director.name));
var pc = UnityEngine.Object.FindAnyObjectByType<RiftSurvivors.Gameplay.PlayerController>();
W("player: " + (pc == null ? "NOT FOUND" : pc.name));

var animators = UnityEngine.Object.FindObjectsByType<UnityEngine.Animator>();
W("animators: " + animators.Length);
foreach (var a in animators)
    W("  " + a.gameObject.name + " ctrl=" + (a.runtimeAnimatorController == null ? "NULL" : a.runtimeAnimatorController.name) + " state=" + a.GetCurrentAnimatorStateInfo(0).fullPathHash + " norm=" + a.GetCurrentAnimatorStateInfo(0).normalizedTime.ToString("0.00"));

var skinned = UnityEngine.Object.FindObjectsByType<UnityEngine.SkinnedMeshRenderer>();
W("skinned renderers: " + skinned.Length);
foreach (var r in skinned)
    W("  " + r.gameObject.name + " enabled=" + r.enabled + " visible=" + r.isVisible + " bounds=" + r.bounds.size.ToString("F2") + " root=" + r.transform.root.name);

System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
