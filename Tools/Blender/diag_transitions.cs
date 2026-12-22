var sb = new System.Text.StringBuilder();
var c = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/Rift/Resources/WarriorAnimator.controller");
sb.AppendLine("parameters: " + string.Join(", ", System.Linq.Enumerable.Select(c.parameters, p => p.name + ":" + p.type)));
foreach (var st in c.layers[0].stateMachine.states)
{
    var outgoing = string.Join(", ", System.Linq.Enumerable.Select(st.state.transitions, t => t.destinationState == null ? "?" : t.destinationState.name));
    sb.AppendLine(st.state.name + " -> [" + outgoing + "]");
}
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
