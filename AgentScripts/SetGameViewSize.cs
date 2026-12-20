using System;
using System.Reflection;
using UnityEditor;

Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
EditorWindow gameView = EditorWindow.GetWindow(gameViewType);

Type sizesType = Type.GetType("UnityEditor.GameViewSizes,UnityEditor");
Type singletonType = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
object instance = singletonType.GetProperty("instance").GetValue(null);
object group = sizesType.GetProperty("currentGroup").GetValue(instance);
Type groupType = group.GetType();

int total = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
int target = -1;
for (int i = 0; i < total; i++)
{
    object size = groupType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
    string name = (string)size.GetType().GetProperty("displayText").GetValue(size);
    if (name != null && name.Contains("1920") && name.Contains("1080"))
    {
        target = i;
        break;
    }
}

if (target < 0)
{
    Type sizeType = Type.GetType("UnityEditor.GameViewSize,UnityEditor");
    Type sizeEnum = Type.GetType("UnityEditor.GameViewSizeType,UnityEditor");
    object fixedRes = Enum.Parse(sizeEnum, "FixedResolution");
    object custom = Activator.CreateInstance(sizeType, new object[] { fixedRes, 1920, 1080, "1920x1080" });
    groupType.GetMethod("AddCustomSize").Invoke(group, new[] { custom });
    target = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
}

BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
PropertyInfo prop = gameViewType.GetProperty("selectedSizeIndex", flags);
if (prop != null)
{
    prop.SetValue(gameView, target);
}
else
{
    FieldInfo field = gameViewType.GetField("selectedSizeIndex", flags);
    if (field == null) return "FAILED: no selectedSizeIndex member";
    field.SetValue(gameView, target);
}
gameView.Repaint();
return "selected size index " + target;
