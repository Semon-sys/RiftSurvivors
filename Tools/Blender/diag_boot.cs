var sb = new System.Text.StringBuilder();
var bootstrap = UnityEngine.Object.FindAnyObjectByType<RiftSurvivors.GameBootstrap>(UnityEngine.FindObjectsInactive.Include);
sb.AppendLine("bootstrap: " + (bootstrap == null ? "NOT FOUND" : bootstrap.name + " enabled=" + bootstrap.enabled + " activeInHierarchy=" + bootstrap.gameObject.activeInHierarchy));
sb.AppendLine("isPlaying: " + UnityEngine.Application.isPlaying + " paused: " + UnityEditor.EditorApplication.isPaused);
sb.AppendLine("frameCount: " + UnityEngine.Time.frameCount + " time: " + UnityEngine.Time.time);
sb.AppendLine("children of root: " + (bootstrap == null ? "-" : bootstrap.transform.childCount));
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
