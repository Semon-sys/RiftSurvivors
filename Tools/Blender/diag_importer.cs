var sb = new System.Text.StringBuilder();
sb.AppendLine("ModelImporterClipAnimation scale-related members:");
foreach (var p in typeof(UnityEditor.ModelImporterClipAnimation).GetProperties())
    if (p.Name.ToLower().Contains("scale") || p.Name.ToLower().Contains("root") || p.Name.ToLower().Contains("original"))
        sb.AppendLine("  " + p.Name + " : " + p.PropertyType.Name);
sb.AppendLine("ModelImporter animation-related members:");
foreach (var p in typeof(UnityEditor.ModelImporter).GetProperties())
    if (p.Name.ToLower().Contains("scale") || p.Name.ToLower().Contains("root") || p.Name.ToLower().Contains("resample"))
        sb.AppendLine("  " + p.Name + " : " + p.PropertyType.Name);
System.IO.File.WriteAllText(@"C:\Users\PC\Projects\RiftSurvivors\Tools\Blender\diag.txt", sb.ToString());
UnityEngine.Debug.Log("DIAG written");
