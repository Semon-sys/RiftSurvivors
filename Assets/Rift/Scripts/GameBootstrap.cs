using RiftSurvivors.Audio;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.UI;
using RiftSurvivors.Visuals;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RiftSurvivors
{
    /// <summary>Single entry point in the scene: builds camera, light, terrain, post-processing, audio, UI and the director.</summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        void Awake()
        {
            Application.targetFrameRate = 144;
            QualitySettings.vSyncCount = 0;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.30f, 0.34f, 0.48f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Bg;
            RenderSettings.fogStartDistance = 32f;
            RenderSettings.fogEndDistance = 95f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 11f, -9f);
            camGo.transform.LookAt(new Vector3(0f, 1f, 0f));
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Bg;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 250f;
            camGo.AddComponent<AudioListener>();
            UniversalAdditionalCameraData cameraData = cam.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;

            // Retro look: render the world at low resolution with point filtering, then
            // stretch it to the screen behind a crisp UI.
            var pixelRt = new RenderTexture(480, 270, 24)
            {
                filterMode = FilterMode.Point,
                name = "PixelRT"
            };
            cam.targetTexture = pixelRt;

            var displayGo = new GameObject("PixelDisplay", typeof(Canvas), typeof(UnityEngine.UI.RawImage));
            var displayCanvas = displayGo.GetComponent<Canvas>();
            displayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            displayCanvas.sortingOrder = -100;
            var rawImage = displayGo.GetComponent<UnityEngine.UI.RawImage>();
            rawImage.texture = pixelRt;
            var displayRect = (RectTransform)displayGo.transform;
            displayRect.anchorMin = Vector2.zero;
            displayRect.anchorMax = Vector2.one;
            displayRect.offsetMin = Vector2.zero;
            displayRect.offsetMax = Vector2.zero;

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.75f, 0.8f, 1f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            TerrainBuilder terrain = TerrainBuilder.Create(transform);

            var volumeGo = new GameObject("PostProcessing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = profile;

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.8f);
            bloom.intensity.Override(1.3f);
            bloom.scatter.Override(0.6f);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.38f);
            vignette.smoothness.Override(0.6f);

            var rig = camGo.AddComponent<CameraRig>();
            rig.Distance = 10f;
            rig.Pitch = 45f;

            AudioDirector audio = new GameObject("Audio").AddComponent<AudioDirector>();
            Hud hud = Hud.Create();
            var director = gameObject.AddComponent<GameDirector>();
            director.Initialize(cam, hud, audio, rig, terrain);
        }
    }
}
