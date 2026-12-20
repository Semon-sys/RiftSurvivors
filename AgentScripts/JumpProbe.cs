using System.Reflection;
using RiftSurvivors.Gameplay;
using UnityEngine;

PlayerController player = GameDirector.I.Player;
MethodInfo jump = typeof(PlayerController).GetMethod("Jump", BindingFlags.NonPublic | BindingFlags.Instance);
jump.Invoke(player, null);
Rigidbody rb = player.GetComponent<Rigidbody>();
return "after jump: vy " + rb.linearVelocity.y.ToString("F2") + " grounded " + player.IsGrounded;
