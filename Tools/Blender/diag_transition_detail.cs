var sb = new System.Text.StringBuilder();
var c = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/Rift/Resources/WarriorAnimator.controller");
var sm = c.layers[0].stateMachine;
for (int i = 0; i < sm.states.Length; i++)
{
    var st = sm.states[i].state;
    if (st.name != "Locomotion" && st.name != "Slide_Loop") continue;
    foreach (var t in st.transitions)
    {
        sb.AppendLine(st.name + " -> " + (t.destinationState == null ? "?" : t.destinationState.name) +
            "  exit=" + t.hasExitTime + " exitTime=" + t.exitTime + " dur=" + t.duration +
            " mute=" + t.mute + " solo=" + t.solo + " self=" + t.canTransitionToSelf);
        foreach (var cond in t.conditions)
            sb.AppendLine("    cond mode=" + cond.mode + " threshold=" + cond.threshold + " param=" + cond.parameter);
    }
}
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
