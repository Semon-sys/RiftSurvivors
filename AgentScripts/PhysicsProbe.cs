using RiftSurvivors.Gameplay;
using UnityEngine;

PlayerController player = GameDirector.I.Player;
Rigidbody rb = player.GetComponent<Rigidbody>();
return "pos " + player.transform.position.ToString("F2") + " grounded " + player.IsGrounded + " vy " + rb.linearVelocity.y.ToString("F2");
