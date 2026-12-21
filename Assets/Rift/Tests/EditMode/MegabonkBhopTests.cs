using System.Collections.Generic;
using NUnit.Framework;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Deterministic fixed-step tests (dt = 0.02) for the Megabonk movement model in
    /// <see cref="PlayerController.StepMegabonkHorizontal"/>: a single jump stays short,
    /// strafe gains ramp gradually, crouch preserves momentum, slopes build it and a
    /// jump carries 100% of it into the air.
    /// </summary>
    public class MegabonkBhopTests
    {
        const float Dt = 0.02f;
        static readonly Vector3 Forward = Vector3.forward;
        static readonly Vector3 Right = Vector3.right;
        static readonly float MaxSpeed = new PlayerStats().MoveSpeed;
        static readonly float AirTime =
            2f * PlayerController.JumpSpeed / Mathf.Abs(PlayerController.Gravity);
        static int AirSteps => Mathf.RoundToInt(AirTime / Dt);

        /// <summary>One fixed step on a flat floor, camera aligned to world axes.</summary>
        static Vector3 Step(Vector3 velocity, Vector2 input, bool grounded = true,
            bool crouching = false, bool jumped = false, Vector3 normal = default,
            float maxSpeed = 0f)
        {
            if (normal == default) normal = Vector3.up;
            if (maxSpeed <= 0f) maxSpeed = MaxSpeed;
            return PlayerController.StepMegabonkHorizontal(velocity, input, Forward, Right,
                maxSpeed, grounded, crouching, jumped, normal, Dt);
        }

        [Test]
        public void StraightWalkAndSingleJumpStaysAtBaseSpeed()
        {
            // The jump clears a step without clearing a screen: 10.4^2 / (2 * 26) = 2.08.
            float apex = PlayerController.JumpSpeed * PlayerController.JumpSpeed /
                         (2f * Mathf.Abs(PlayerController.Gravity));
            Assert.GreaterOrEqual(apex, 1.9f, "jump apex clears a terrace step");
            Assert.LessOrEqual(apex, 2.3f, "jump apex is not a launch");

            Vector3 velocity = Vector3.zero;
            for (int step = 0; step < 60; step++)
            {
                velocity = Step(velocity, new Vector2(0f, 1f));
                Assert.LessOrEqual(velocity.magnitude, MaxSpeed * 1.05f,
                    "walking never exceeds ~1.05x");
            }
            Assert.AreEqual(MaxSpeed, velocity.magnitude, 0.05f, "walking settles at base speed");

            float peak = velocity.magnitude;
            float distance = 0f;
            for (int step = 0; step < AirSteps; step++)
            {
                velocity = Step(velocity, new Vector2(0f, 1f), grounded: false);
                peak = Mathf.Max(peak, velocity.magnitude);
                distance += velocity.magnitude * Dt;
            }

            Assert.LessOrEqual(peak, MaxSpeed * 1.05f, "one straight jump never exceeds ~1.05x");
            Assert.Less(distance, 9f, "one jump stays well inside the arena - no map flinging");
        }

        [Test]
        public void AirStrafeWithSmoothCameraPanGainsSpeed()
        {
            Vector3 velocity = Forward * MaxSpeed;
            float yaw = 0f;
            const float panDegreesPerSecond = 60f;
            var ratios = new List<float>();

            for (int hop = 0; hop < 5; hop++)
            {
                for (int step = 0; step < AirSteps; step++)
                {
                    yaw += panDegreesPerSecond * Dt;
                    Quaternion look = Quaternion.Euler(0f, yaw, 0f);
                    velocity = PlayerController.StepMegabonkHorizontal(velocity,
                        new Vector2(1f, 1f), look * Forward, look * Right,
                        MaxSpeed, false, false, false, Vector3.up, Dt);
                }
                ratios.Add(velocity.magnitude / MaxSpeed);
            }

            Assert.Greater(ratios[0], 1.15f, "one strafe hop already gains speed");
            Assert.Greater(ratios[2], ratios[0], "the gain keeps building over hops");
            Assert.Greater(ratios[4], 1.5f, "five hops land well above base speed");
            for (int i = 0; i < ratios.Count; i++)
            {
                Assert.LessOrEqual(ratios[i], PlayerController.SafetySpeedMultiplier,
                    "even a perfect strafe stays under the safety ceiling");
            }
        }

        [Test]
        public void HoldingCrouchOnMissedLandingPreservesMomentum()
        {
            Vector3 start = Forward * (MaxSpeed * 1.8f);
            Vector3 crouched = start;
            Vector3 standing = start;
            int steps = Mathf.RoundToInt(0.25f / Dt);
            for (int step = 0; step < steps; step++)
            {
                crouched = Step(crouched, Vector2.zero, crouching: true);
                standing = Step(standing, Vector2.zero);
            }

            Assert.Greater(crouched.magnitude, start.magnitude * 0.85f,
                "holding crouch keeps > 85% of the momentum");
            Assert.Less(standing.magnitude, MaxSpeed * 1.35f,
                "landing standing bleeds back toward 1.0x");
            Assert.Less(standing.magnitude, crouched.magnitude,
                "crouch is the better momentum safety net");
        }

        [Test]
        public void DownhillSlideBuildsMomentumAndCarriesIntoJump()
        {
            // A 20 degree ramp descending toward +X: the surface normal tilts toward +X.
            float slope = 20f * Mathf.Deg2Rad;
            Vector3 normal = new Vector3(Mathf.Sin(slope), Mathf.Cos(slope), 0f);

            Vector3 velocity = new Vector3(MaxSpeed, 0f, 0f);
            for (int step = 0; step < 50; step++) // one second
                velocity = Step(velocity, Vector2.zero, crouching: true, normal: normal);
            Assert.Greater(velocity.magnitude, MaxSpeed * 1.4f,
                "a 20 degree crouch-slide accelerates past 1.4x");

            float beforeJump = velocity.magnitude;
            velocity = Step(velocity, Vector2.zero, crouching: true, jumped: true, normal: normal);
            for (int step = 0; step < 10; step++)
                velocity = Step(velocity, Vector2.zero, grounded: false);
            Assert.AreEqual(beforeJump, velocity.magnitude, 0.0001f,
                "the jump keeps 100% of the slide speed");
        }

        [Test]
        public void ChainedBufferedJumpsPreserveAirMomentum()
        {
            Vector3 velocity = Forward * (MaxSpeed * 1.6f);

            Vector3 buffered = Step(velocity, Vector2.zero, jumped: true);
            Assert.AreEqual(velocity.magnitude, buffered.magnitude, 0.0001f,
                "a buffered jump skips ground counter movement entirely");

            Vector3 settled = velocity;
            for (int step = 0; step < 10; step++) settled = Step(settled, Vector2.zero);
            Assert.Less(settled.magnitude, velocity.magnitude,
                "missing the jump frame bleeds speed");
            Assert.Less(settled.magnitude, MaxSpeed * 1.3f,
                "and it decays toward walk speed");
        }
    }
}
