var sb = new System.Text.StringBuilder();
void W(string s) { sb.AppendLine(s); }

var pc = UnityEngine.Object.FindAnyObjectByType<RiftSurvivors.Gameplay.PlayerController>();
W("player: " + (pc == null ? "NOT FOUND" : pc.name + " active=" + pc.gameObject.activeInHierarchy));

var director = UnityEngine.Object.FindAnyObjectByType<RiftSurvivors.Gameplay.GameDirector>();
W("director: " + (director == null ? "NOT FOUND" : director.name));

var warrior = UnityEngine.Resources.Load<UnityEngine.GameObject>("Art/Models/char_warrior_custom");
W("warrior prefab: " + (warrior == null ? "NULL" : warrior.name));
var ctrl = UnityEngine.Resources.Load<UnityEngine.RuntimeAnimatorController>("WarriorAnimator");
W("warrior controller: " + (ctrl == null ? "NULL" : ctrl.name));

var animators = UnityEngine.Object.FindObjectsByType<UnityEngine.Animator>(UnityEngine.FindObjectsSortMode.None);
W("animators in scene: " + animators.Length);
foreach (var a in animators)
    W("  anim on " + a.gameObject.name + " ctrl=" + (a.runtimeAnimatorController == null ? "NULL" : a.runtimeAnimatorController.name) + " enabled=" + a.enabled + " inHierarchy=" + a.isActiveAndEnabled);

foreach (var name in new[] { "char_warrior_custom", "Model" })
{
    var go = UnityEngine.GameObject.Find(name);
    W("find '" + name + "': " + (go == null ? "none" : go.transform.root.name + "/" + go.name));
}

System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
