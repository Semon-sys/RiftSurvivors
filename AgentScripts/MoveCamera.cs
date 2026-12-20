using RiftSurvivors.Gameplay;
using UnityEngine;

CameraRig rig = Object.FindFirstObjectByType<CameraRig>();
rig.Yaw = 135f;
rig.Pitch = 34f;
rig.Distance = 16f;
return "yaw " + rig.Yaw + " pitch " + rig.Pitch + " distance " + rig.Distance;
