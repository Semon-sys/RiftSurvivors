using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RiftSurvivors.EditorTools
{
    /// <summary>Builds the main scene and applies player settings. Run from menu or headless.</summary>
    public static class ProjectSetup
    {
        [MenuItem("Rift Survivors/Setup Project")]
        public static void SetupProject()
        {
            Directory.CreateDirectory("Assets/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("RiftSurvivors");
            go.AddComponent<GameBootstrap>();
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/RiftSurvivors.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/RiftSurvivors.unity", true) };

            PlayerSettings.productName = "Rift Survivors";
            PlayerSettings.companyName = "Rift";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;

            AssetDatabase.SaveAssets();
            Debug.Log("Rift Survivors: project setup complete (scene, build settings, player settings).");
        }
    }
}
