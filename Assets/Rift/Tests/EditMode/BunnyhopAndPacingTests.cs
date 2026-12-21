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
    /// Guards the movement safety ceiling and the ten-minute pacing curve of the wave
    /// director. The Megabonk movement itself is covered by MegabonkBhopTests.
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
