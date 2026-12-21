using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

if (!Application.isPlaying) return "not playing";

var sb = new System.Text.StringBuilder();
GameDirector director = GameDirector.I;

EventSystem eventSystem = Object.FindAnyObjectByType<EventSystem>();
sb.AppendLine("EventSystem: " + (eventSystem != null) + " InputSystemUIInputModule: " + (eventSystem != null && eventSystem.GetComponent<InputSystemUIInputModule>() != null));

Canvas canvas = Object.FindAnyObjectByType<Canvas>();
sb.AppendLine("Canvas GraphicRaycaster: " + (canvas != null && canvas.GetComponent<GraphicRaycaster>() != null));

PixelStage pixel = Object.FindAnyObjectByType<PixelStage>();
RawImage raw = pixel != null ? pixel.GetComponent<RawImage>() : null;
sb.AppendLine("PixelStage RawImage raycastTarget: " + (raw != null ? raw.raycastTarget.ToString() : "n/a"));

ThirdPersonCamera camera = Object.FindAnyObjectByType<ThirdPersonCamera>();
sb.AppendLine("ThirdPersonCamera active: " + (camera != null && camera.isActiveAndEnabled)
    + " target: " + (camera != null && camera.Target != null ? camera.Target.name : "null")
    + " zoom bounds: " + (camera != null ? camera.MinDistance + "-" + camera.MaxDistance : "n/a"));

if (director != null && director.Player != null)
{
    sb.AppendLine("Player speed: " + director.Player.CurrentSpeed.ToString("F2") + " base: " + director.Player.Stats.MoveSpeed.ToString("F2"));
    director.Player.Launch(new Vector3(8f, 0f, 8f));
}
sb.AppendLine("State: " + (director != null ? director.Current.ToString() : "null"));
sb.AppendLine("QuestTracker type present: " + (System.Type.GetType("RiftSurvivors.Systems.QuestTracker") != null));
return sb.ToString();
