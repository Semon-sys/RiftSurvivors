using System;
using System.Collections.Generic;
using RiftSurvivors.Core;
using NUnit.Framework;

namespace RiftSurvivors.Tests
{
    public class WaveDirectorTests
    {
        [Test]
        public void SpawnsImmediatelyThenAtInterval()
        {
            var wave = new WaveDirector();
            var kinds = new List<EnemyKind>();
            Assert.AreEqual(1, wave.Tick(0.01f, new Random(1), kinds.Add));
            Assert.AreEqual(0, wave.Tick(wave.SpawnInterval * 0.5f, new Random(1), kinds.Add));
            Assert.AreEqual(1, wave.Tick(wave.SpawnInterval, new Random(1), kinds.Add));
            Assert.AreEqual(2, kinds.Count);
        }

        [Test]
        public void SpawnRateIncreasesOverTime()
        {
            var wave = new WaveDirector();
            float start = wave.SpawnInterval;
            wave.Tick(120f, new Random(2), _ => { });
            Assert.Less(wave.SpawnInterval, start);
            Assert.Greater(wave.Wave, 1);
            Assert.Greater(wave.HpScale, 1f);
        }

        [Test]
        public void WardenMilestonesFireOnceEach()
        {
            var wave = new WaveDirector();
            wave.Tick(29f, new Random(3), _ => { });
            Assert.IsFalse(wave.ConsumeWarden());
            wave.Tick(2f, new Random(3), _ => { });
            Assert.IsTrue(wave.ConsumeWarden());
            Assert.IsFalse(wave.ConsumeWarden());
        }

        [Test]
        public void EarlyPoolOnlySpawnsChasers()
        {
            var wave = new WaveDirector();
            var rng = new Random(4);
            for (int i = 0; i < 50; i++)
                Assert.AreEqual(EnemyKind.Chaser, wave.PickKind(rng));
        }

        [Test]
        public void LatePoolUnlocksMoreKinds()
        {
            var wave = new WaveDirector();
            wave.Tick(60f, new Random(5), _ => { });
            var seen = new HashSet<EnemyKind>();
            var rng = new Random(6);
            for (int i = 0; i < 300; i++) seen.Add(wave.PickKind(rng));
            Assert.Greater(seen.Count, 1);
        }

        [Test]
        public void BossMilestoneFiresEveryMinute()
        {
            var wave = new WaveDirector();
            wave.Tick(59f, new Random(8), _ => { });
            Assert.IsFalse(wave.ConsumeBoss());
            wave.Tick(2f, new Random(8), _ => { });
            Assert.IsTrue(wave.ConsumeBoss());
            Assert.IsFalse(wave.ConsumeBoss());
        }

        [Test]
        public void ResetReturnsToStart()
        {
            var wave = new WaveDirector();
            wave.Tick(50f, new Random(7), _ => { });
            wave.Reset();
            Assert.AreEqual(0f, wave.Elapsed);
            Assert.AreEqual(1, wave.Wave);
        }
    }
}
