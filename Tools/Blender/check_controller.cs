var c = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/Rift/Resources/WarriorAnimator.controller");
foreach (var s in c.layers[0].stateMachine.states)
{
    var m = s.state.motion;
    UnityEngine.Debug.Log("STATE " + s.state.name + " => " + (m == null ? "none" : m.name));
    if (m is UnityEditor.Animations.BlendTree t)
        foreach (var ch in t.children)
            UnityEngine.Debug.Log("   TREE " + (ch.motion == null ? "null" : ch.motion.name) + " @ " + ch.threshold);
}
