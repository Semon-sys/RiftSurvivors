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
            VerifyEventSystem();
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

        /// <summary>
        /// The scene intentionally ships without an EventSystem: Hud.Create() builds one at
        /// runtime with InputSystemUIInputModule and AssignDefaultActions(). A serialized
        /// EventSystem (typically carrying the legacy StandaloneInputModule) would shadow it
        /// and break mouse clicks under the Input System, so flag one if it ever appears.
        /// </summary>
        static void VerifyEventSystem()
        {
            System.Type eventSystemType = System.Type.GetType("UnityEngine.EventSystems.EventSystem, UnityEngine.UI");
            if (eventSystemType == null) return;
            if (Object.FindAnyObjectByType(eventSystemType) == null) return;
            Debug.LogWarning("Rift Survivors: the scene already has an EventSystem. Hud.Create() keeps it, " +
                             "so make sure it uses InputSystemUIInputModule with default actions, not StandaloneInputModule.");
        }
    }
}
