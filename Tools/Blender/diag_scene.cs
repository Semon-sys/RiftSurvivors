var sb = new System.Text.StringBuilder();
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
int count = 0;
foreach (var go in scene.GetRootGameObjects())
{
    foreach (var t in go.GetComponentsInChildren<Transform>(true))
    {
        count++;
        if (count <= 80)
        {
            sb.AppendLine(t.gameObject.name + " active=" + t.gameObject.activeInHierarchy + " comps=" + string.Join(",", System.Linq.Enumerable.Select(t.GetComponents<UnityEngine.Component>(), c => c.GetType().Name)));
        }
    }
}
sb.AppendLine("total transforms: " + count);
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
