using System;
using System.Reflection;
using NUnit.Framework;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using UnityEngine;
using Random = System.Random;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Guards the movement feel (one normal jump stays short, bunnyhop chains build
    /// slowly and are capped) and the ten-minute pacing curve of the wave director.
    /// </summary>
    public class BunnyhopAndPacingTests
    {
        /// <summary>Reads a (possibly private) constant off PlayerController by name.</summary>
        static float Constant(string name)
        {
            FieldInfo field = typeof(PlayerController).GetField(
                name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, "PlayerController." + name + " must exist");
            return Convert.ToSingle(field.GetRawConstantValue());
        }

        [Test]
        public void SingleJumpDoesNotLaunchPlayerAcrossMap()
        {
            float jumpSpeed = Constant("JumpSpeed");
            Assert.AreEqual(9.4f, jumpSpeed, 0.0001f, "JumpSpeed");
            Assert.AreEqual(-24f, PlayerController.Gravity, 0.0001f, "Gravity");

            // Apex = v^2 / (2g): 9.4^2 / 48 = 1.84 units, a normal platformer jump.
            float apex = jumpSpeed * jumpSpeed / (2f * Mathf.Abs(PlayerController.Gravity));
            Assert.GreaterOrEqual(apex, 1.8f, "the jump must clear a small step");
            Assert.LessOrEqual(apex, 2.1f, "the jump must not clear a whole screen");
            Assert.AreEqual(1.84f, apex, 0.01f);

            // Air time = 2v/g = 0.78s; at the 6.5 walk speed that is a 5.1 unit arc.
            float airTime = 2f * jumpSpeed / Mathf.Abs(PlayerController.Gravity);
            float forwardArc = airTime * new PlayerStats().MoveSpeed;
            Assert.AreEqual(5.1f, forwardArc, 0.1f);
            Assert.LessOrEqual(forwardArc, 9.0f, "one hop must stay well inside the arena");

            // The 2.2x hop ceiling is a chain reward, not a first-hop launcher:
            // hop #1 has zero gains, so no constant can multiply it.
            Assert.AreEqual(1f, Mathf.Pow(1f + PlayerController.HopSpeedGain, 0), 0.0001f,
                "hop #1 is exactly 1.0x");
            Assert.Greater(PlayerController.HopSpeedGain, 0f);
            Assert.AreEqual(0.13f, PlayerController.HopGraceWindow, 0.0001f, "HopGraceWindow");
            Assert.Greater(PlayerController.MaxHopSpeedMultiplier, 1f, "the cap only matters once a chain exists");
        }

        [Test]
        public void ChainedBunnyhopsGraduallyBuildSpeed()
        {
            float gain = PlayerController.HopSpeedGain;
            float flatCap = PlayerController.MaxHopSpeedMultiplier;
            float slideCap = PlayerController.MaxSlideHopMultiplier;
            Assert.AreEqual(0.05f, gain, 0.0001f, "HopSpeedGain");
            Assert.AreEqual(2.2f, flatCap, 0.0001f, "MaxHopSpeedMultiplier");
            Assert.AreEqual(2.4f, slideCap, 0.0001f, "MaxSlideHopMultiplier");

            // Documented math: 1.0x * (1 + 0.05)^n with n = hops after the first,
            // clamped every hop to the flat-ground ceiling.
            const int hops = 40;
            var speed = new float[hops + 1];
            speed[1] = 1f;
            for (int hop = 2; hop <= hops; hop++)
                speed[hop] = Mathf.Min(speed[hop - 1] * (1f + gain), flatCap);

            Assert.AreEqual(1f, speed[1], 0.0001f, "hop 1 grants nothing");
            Assert.AreEqual(1f + gain, speed[2], 0.0001f, "hop 2 is the first hop with a gain");
            Assert.GreaterOrEqual(speed[4], 1.15f);
            Assert.LessOrEqual(speed[4], 1.65f);
            // 1.05^15 = 2.08: hop 16 sits just under the cap...
            Assert.GreaterOrEqual(speed[16], 2.0f, "hop 16 is within a hop of the 2.2x cap");
            // ...and 1.05^17 = 2.29 is the first value the cap actually clamps.
            Assert.AreEqual(flatCap, speed[18], 0.0001f, "the 2.2x flat cap is reached at hop 18");

            Assert.Greater(Mathf.Pow(1f + gain, hops - 1), slideCap,
                "uncapped, the chain would blow past 2.4x: the cap is what bounds it");
            for (int hop = 1; hop <= hops; hop++)
            {
                Assert.LessOrEqual(speed[hop], flatCap, "flat hops never exceed 2.2x");
                Assert.LessOrEqual(speed[hop], slideCap, "even a downhill hop never exceeds 2.4x");
            }
        }

        [Test]
        public void MissedHopBleedsSpeedBackToWalk()
        {
            float friction = Constant("GroundFriction");
            float acceleration = Constant("GroundAcceleration");
            Assert.AreEqual(7f, friction, 0.0001f, "GroundFriction");
            Assert.Greater(friction, 0f);
            Assert.AreEqual(0.13f, PlayerController.HopGraceWindow, 0.0001f);

            // Friction only runs once the 0.13s landing window is gone. From a 2.2x
            // hop, friction (7.0) bleeds the speed away and walk acceleration refills
            // only up to 1.0x MoveSpeed.
            var stats = new PlayerStats();
            const float dt = 1f / 120f;
            const float stopSpeed = 1.5f;
            float speed = stats.MoveSpeed * PlayerController.MaxHopSpeedMultiplier;
            for (int step = 0; step < 240; step++) // two seconds
            {
                float control = Mathf.Max(speed, stopSpeed);
                speed = Mathf.Max(0f, speed - control * friction * dt);
                float addSpeed = stats.MoveSpeed - speed;
                if (addSpeed > 0f) speed += Mathf.Min(acceleration * dt, addSpeed);
            }

            Assert.AreEqual(stats.MoveSpeed, speed, 0.05f, "friction settles the player back at walk speed");
        }

        [Test]
        public void HoldingForwardInTheAirNeverAddsSpeed()
        {
            // W held at walk speed: the projection on the wish direction already exceeds
            // the CS air wish speed, so air-accelerate must add exactly nothing - the
            // "hold W + jump and explode" bug cannot exist.
            var stats = new PlayerStats();
            Vector3 velocity = Vector3.forward * stats.MoveSpeed;
            for (int step = 0; step < 200; step++)
            {
                velocity = PlayerController.AirAccelerate(velocity, Vector3.forward, 1f / 50f,
                    PlayerController.AirAcceleration, PlayerController.AirWishSpeed);
            }
            Assert.AreEqual(stats.MoveSpeed, velocity.magnitude, 0.0001f);
        }

        [Test]
        public void AirStrafeGainIsCappedPerStepAndPerSecond()
        {
            const float dt = 1f / 50f;
            Vector3 velocity = Vector3.forward * new PlayerStats().MoveSpeed;
            Vector3 wish = Vector3.right; // perpendicular: the full wish-speed shortfall

            Vector3 after = PlayerController.AirAccelerate(velocity, wish, dt,
                PlayerController.AirAcceleration, PlayerController.AirWishSpeed);
            float gain = (after - velocity).magnitude;
            float cap = PlayerController.AirAcceleration * PlayerController.AirWishSpeed * dt;
            Assert.LessOrEqual(gain, cap + 0.0001f, "one step can never exceed the CS accel cap");
            Assert.Less(gain, 0.1f, "one step is never a launch");

            // A whole second of perfect strafing adds airAccel * wishSpeed (2.5 u/s):
            // less than half walk speed, so speed ramps over hops instead of snapping.
            velocity = Vector3.forward * new PlayerStats().MoveSpeed;
            for (int step = 0; step < 50; step++)
            {
                velocity = PlayerController.AirAccelerate(velocity, wish, dt,
                    PlayerController.AirAcceleration, PlayerController.AirWishSpeed);
            }
            float perSecond = velocity.magnitude - new PlayerStats().MoveSpeed;
            Assert.LessOrEqual(perSecond, PlayerController.AirAcceleration * PlayerController.AirWishSpeed + 0.01f);
            Assert.Less(perSecond, new PlayerStats().MoveSpeed * 0.5f, "air strafing alone cannot double speed in a second");
        }

        [Test]
        public void VerticalCeilingSitsAboveEveryLegitLaunch()
        {
            float jumpSpeed = Constant("JumpSpeed");
            Assert.Greater(PlayerController.MaxUpSpeed, jumpSpeed, "a normal jump must never be clipped");
            Assert.GreaterOrEqual(PlayerController.MaxUpSpeed, 15f, "jump pads launch at 15");
            Assert.Less(PlayerController.MaxUpSpeed, 30f, "the ceiling must still catch a solver blow-up");
        }

        [Test]
        public void OpeningMinutePacingIsSlowAndManageable()
        {
            var wave = new WaveDirector();
            AssertOpeningPacing(wave, 0f);
            wave.Tick(30f, new Random(1), null);
            AssertOpeningPacing(wave, 30f);
            wave.Tick(25f, new Random(1), null);
            AssertOpeningPacing(wave, 55f);
        }

        static void AssertOpeningPacing(WaveDirector wave, float elapsed)
        {
            Assert.AreEqual(elapsed, wave.Elapsed, 0.001f);
            Assert.GreaterOrEqual(wave.SpawnInterval, 1.45f, "spawn interval at " + elapsed + "s");
            Assert.AreEqual(1, wave.BurstSize, "burst size at " + elapsed + "s");
            Assert.AreEqual(0f, wave.EliteChance, "elite chance at " + elapsed + "s");
            Assert.Less(wave.SpeedScale, 0.95f, "speed scale at " + elapsed + "s");
        }

        [Test]
        public void TenMinuteCurveEscalatesSmoothly()
        {
            var wave = new WaveDirector();
            float[] sampleTimes = { 60f, 180f, 420f, 599f, 600f };
            var intervals = new float[sampleTimes.Length];
            for (int i = 0; i < sampleTimes.Length; i++)
            {
                wave.Tick(sampleTimes[i] - wave.Elapsed, new Random(1), null);
                intervals[i] = wave.SpawnInterval;
            }

            Assert.AreEqual(1.45f, intervals[0], 0.02f, "interval at 60s");
            Assert.AreEqual(0.85f, intervals[1], 0.02f, "interval at 180s");
            Assert.AreEqual(0.38f, intervals[2], 0.02f, "interval at 420s");
            Assert.AreEqual(0.18f, intervals[3], 0.02f, "interval just before 600s");
            Assert.AreEqual(0.14f, intervals[4], 0.02f, "600s drops to the overtime floor");
            for (int i = 1; i < intervals.Length; i++)
                Assert.Less(intervals[i], intervals[i - 1], "the spawn interval must keep falling");

            Assert.AreEqual(0.12f, wave.EliteChance, 0.0001f, "elite chance at 600s");
            Assert.AreEqual(1.55f, wave.SpeedScale, 0.0001f, "speed scale is at its hard cap at 600s");

            // The stage script still fires on the same ten-minute beats.
            var timeline = new StageTimeline(1);
            float[] eventTimes = { 180f, 240f, 420f, 480f, 600f };
            StageEvent[] expected =
            {
                StageEvent.Miniboss1, StageEvent.Swarm1, StageEvent.Swarm2,
                StageEvent.Miniboss2, StageEvent.Overtime
            };
            for (int i = 0; i < eventTimes.Length; i++)
            {
                Assert.IsNull(timeline.Consume(eventTimes[i] - 0.01f), expected[i] + " fired early");
                Assert.AreEqual(expected[i], timeline.Consume(eventTimes[i]));
            }
        }
    }
}
