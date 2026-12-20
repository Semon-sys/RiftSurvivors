using RiftSurvivors.Gameplay;
using UnityEngine;

GameDirector director = GameDirector.I;
CameraRig rig = Object.FindAnyObjectByType<CameraRig>();
float dist = Vector3.Distance(director.Camera.transform.position, director.Player.transform.position);
Vector3 flat = director.Camera.transform.position - director.Player.transform.position;
flat.y = 0f;
return "camera distance " + dist.ToString("F2") + " flat " + flat.magnitude.ToString("F2") + " pitch " + rig.Pitch.ToString("F0") + " yaw " + rig.Yaw.ToString("F0");
