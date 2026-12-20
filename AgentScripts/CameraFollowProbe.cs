using RiftSurvivors.Gameplay;
using UnityEngine;

GameDirector director = GameDirector.I;
if (director == null || director.Player == null) return "not playing";
PlayerController player = director.Player;
Rigidbody rb = player.GetComponent<Rigidbody>();
CameraRig rig = Object.FindAnyObjectByType<CameraRig>();

Vector3 p0 = player.transform.position;
Vector3 c0 = rig.transform.position;
rb.linearVelocity = new Vector3(6f, 0f, 10f);
float t0 = Time.time;
await Wait.Until(() => Time.time > t0 + 0.7f);
Vector3 p1 = player.transform.position;
Vector3 c1 = rig.transform.position;

return "target " + (rig.Target != null ? rig.Target.name : "NULL")
       + " | player moved " + (p1 - p0).magnitude.ToString("F1")
       + " | camera moved " + (c1 - c0).magnitude.ToString("F1")
       + " | gap now " + (p1 - c1).magnitude.ToString("F1")
       + " | pitch " + rig.Pitch.ToString("F0") + " yaw " + rig.Yaw.ToString("F0");
