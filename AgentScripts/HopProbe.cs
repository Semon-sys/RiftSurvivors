using System;
using System.Reflection;
using RiftSurvivors.Gameplay;
using UnityEngine;

// Live hop probe (Chat 4): measures one grounded jump and six chained hops
// using the real PlayerController.Jump, then reports exact numbers.
// Run in Play Mode via: unity command script eval --file AgentScripts/HopProbe.cs

GameDirector director = GameDirector.I;
if (director == null) return "no director";

if (director.Current.ToString() != "Playing")
{
    MethodInfo startRun = typeof(GameDirector).GetMethod("StartRun", BindingFlags.NonPublic | BindingFlags.Instance);
    startRun.Invoke(director, null);
    await Task.Delay(250);
}

PlayerController player = director.Player;
if (player == null) return "no player";
Rigidbody rb = player.GetComponent<Rigidbody>();
MethodInfo jump = typeof(PlayerController).GetMethod("Jump", BindingFlags.NonPublic | BindingFlags.Instance);

await Wait.Until(() => player.IsGrounded, timeoutMs: 8000);
await Task.Delay(120);

// ---- one normal jump from walk speed -------------------------------------
Vector3 start = player.transform.position;
rb.linearVelocity = new Vector3(player.WalkSpeed, 0f, 0f);
jump.Invoke(player, null);

float peakHeight = 0f;
float peakSpeed = 0f;
float t0 = Time.time;
while (Time.time - t0 < 1.4f)
{
    await Task.Delay(16);
    peakHeight = Mathf.Max(peakHeight, player.transform.position.y - start.y);
    peakSpeed = Mathf.Max(peakSpeed, player.CurrentSpeed);
}
Vector3 end = player.transform.position;
float singleDistance = new Vector2(end.x - start.x, end.z - start.z).magnitude;

// ---- six chained hops ------------------------------------------------------
float[] hopSpeeds = new float[6];
float[] hopDistances = new float[6];
float carry = player.WalkSpeed;
for (int hop = 0; hop < 6; hop++)
{
    await Wait.Until(() => player.IsGrounded, timeoutMs: 8000);
    Vector3 hopStart = player.transform.position;
    Vector3 v = rb.linearVelocity;
    rb.linearVelocity = new Vector3(carry, v.y, 0f);
    jump.Invoke(player, null);

    float hopPeak = 0f;
    float hopT0 = Time.time;
    while (Time.time - hopT0 < 1.4f)
    {
        await Task.Delay(16);
        hopPeak = Mathf.Max(hopPeak, player.CurrentSpeed);
        if (player.IsGrounded && Time.time - hopT0 > 0.2f) break;
    }
    Vector3 hopEnd = player.transform.position;
    hopSpeeds[hop] = hopPeak;
    hopDistances[hop] = new Vector2(hopEnd.x - hopStart.x, hopEnd.z - hopStart.z).magnitude;
    carry = hopPeak;
}

string speeds = string.Join(" ", Array.ConvertAll(hopSpeeds, s => s.ToString("F2")));
string distances = string.Join(" ", Array.ConvertAll(hopDistances, d => d.ToString("F2")));
return string.Format(
    "single jump: dist {0:F2}u (< 9u required), peakH {1:F2}u, peakSpeed {2:F2}\n" +
    "6-hop peak speeds: {3}\n6-hop distances: {4}\nfinal multiplier {5:F2}x",
    singleDistance, peakHeight, peakSpeed, speeds, distances,
    hopSpeeds[5] / Mathf.Max(1f, player.WalkSpeed));
