using System;
using RiftSurvivors.Core;
using NUnit.Framework;
using Random = System.Random;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Locks the Megabonk-style ten-minute pacing contract: a breathable opening
    /// minute, a monotone escalation, runners/elites/brutes at 75/105/135s and the
    /// overtime floor at 600s. Also locks the XP curve that pairs with it, so a
    /// minute of early kills buys two or three crisp upgrades while late swarms
    /// do not spam endless level-up pauses.
    /// </summary>
    public class MegabonkPacingTests
    {
        static WaveDirector At(float seconds)
        {
            var wave = new WaveDirector();
            wave.Tick(seconds, new Random(1), null);
            return wave;
        }

        // ------------------------------------------------------------ pacing

        [Test]
        public void OpeningMinuteIsBreathable()
        {
            var wave = new WaveDirector();
            Assert.AreEqual(2.0f, wave.SpawnInterval, 0.0001f, "0s interval");
            Assert.AreEqual(1, wave.BurstSize, "0s burst");
            Assert.AreEqual(0f, wave.EliteChance, "0s elites");
            Assert.AreEqual(0.80f, wave.SpeedScale, 0.0001f, "0s speed");

            wave.Tick(30f, new Random(1), null);
            Assert.AreEqual(1.725f, wave.SpawnInterval, 0.0001f, "30s interval");
            Assert.AreEqual(1, wave.BurstSize, "30s burst");
            Assert.AreEqual(0f, wave.EliteChance, "30s elites");
            Assert.Less(wave.SpeedScale, 0.90f, "starter mobs stay slow");

            wave.Tick(30f, new Random(1), null);
            Assert.AreEqual(1.45f, wave.SpawnInterval, 0.0001f, "60s interval");
            Assert.AreEqual(1, wave.BurstSize, "60s burst");
            Assert.AreEqual(0f, wave.EliteChance, "60s elites");

            // The first minute is chasers only.
            var rng = new Random(3);
            for (int i = 0; i < 100; i++) Assert.AreEqual(EnemyKind.Chaser, wave.PickKind(rng));
        }

        [Test]
        public void SpawnIntervalHitsEveryMilestone()
        {
            // 2:00 -> 1:45 -> 0:85 -> 0:61 -> 0:38 -> overtime floor.
            var cases = new (float Time, float Interval)[]
            {
                (0f, 2.000f), (60f, 1.450f), (120f, 1.150f), (180f, 0.850f),
                (300f, 0.615f), (420f, 0.380f), (480f, 0.313f), (540f, 0.247f),
                (599f, 0.181f), (600f, 0.140f), (900f, 0.140f)
            };
            foreach ((float time, float expected) in cases)
            {
                WaveDirector wave = At(time);
                Assert.AreEqual(time, wave.Elapsed, 0.001f);
                Assert.AreEqual(expected, wave.SpawnInterval, 0.002f, "interval at " + time + "s");
            }
        }

        [Test]
        public void SpawnRateAndBurstNeverStepBackwards()
        {
            float lastInterval = float.MaxValue;
            int lastBurst = 0;
            for (int t = 0; t <= 720; t++)
            {
                WaveDirector wave = At(t);
                Assert.LessOrEqual(wave.SpawnInterval, lastInterval + 0.0001f, "interval rose at " + t + "s");
                Assert.GreaterOrEqual(wave.BurstSize, lastBurst, "burst dropped at " + t + "s");
                lastInterval = wave.SpawnInterval;
                lastBurst = wave.BurstSize;
            }

            Assert.AreEqual(1, At(0f).BurstSize);
            Assert.AreEqual(2, At(180f).BurstSize);
            Assert.AreEqual(4, At(420f).BurstSize, "Swarm #2 must not dip the burst");
            Assert.AreEqual(5, At(600f).BurstSize);
            Assert.AreEqual(5, At(700f).BurstSize, "overtime keeps the max burst");
        }

        [Test]
        public void EnemyKindsUnlockInOrder()
        {
            AssertOnlyChasers(At(74f));

            var seen = new System.Collections.Generic.HashSet<EnemyKind>();
            WaveDirector wave = At(75f);
            var rng = new Random(6);
            for (int i = 0; i < 400; i++) seen.Add(wave.PickKind(rng));
            Assert.IsTrue(seen.Contains(EnemyKind.Swarm), "runners join at 75s");
            Assert.IsFalse(seen.Contains(EnemyKind.Brute), "brutes are locked before 135s");

            seen.Clear();
            wave = At(135f);
            for (int i = 0; i < 400; i++) seen.Add(wave.PickKind(rng));
            Assert.IsTrue(seen.Contains(EnemyKind.Brute), "brutes join at 135s");
        }

        static void AssertOnlyChasers(WaveDirector wave)
        {
            var rng = new Random(4);
            for (int i = 0; i < 100; i++) Assert.AreEqual(EnemyKind.Chaser, wave.PickKind(rng));
        }

        [Test]
        public void EliteChanceStartsAt105sAndRampsTo12Percent()
        {
            Assert.AreEqual(0f, At(104.9f).EliteChance);
            Assert.AreEqual(0.04f, At(105f).EliteChance, 0.0001f);
            Assert.AreEqual(0.08f, At(352.5f).EliteChance, 0.0001f);
            Assert.AreEqual(0.12f, At(600f).EliteChance, 0.0001f);
            Assert.AreEqual(0.12f, At(900f).EliteChance, 0.0001f, "elites cap in overtime");
        }

        [Test]
        public void SpeedStartsSlowReachesWalkPaceThenCaps()
        {
            Assert.AreEqual(0.80f, At(0f).SpeedScale, 0.0001f);
            Assert.AreEqual(0.90f, At(75f).SpeedScale, 0.0001f);
            Assert.AreEqual(1.00f, At(150f).SpeedScale, 0.0001f, "normal speed by 2:30");
            Assert.AreEqual(1.55f, At(540f).SpeedScale, 0.0001f, "hard cap from 9:00");
            Assert.AreEqual(1.55f, At(900f).SpeedScale, 0.0001f);
        }

        [Test]
        public void HpScaleAcceleratesMidRunAndStacksWithStages()
        {
            Assert.AreEqual(1f, At(0f).HpScale, 0.0001f);
            Assert.AreEqual(2f, At(90f).HpScale, 0.0001f);
            Assert.AreEqual(3f, At(180f).HpScale, 0.0001f);
            Assert.AreEqual(6f, At(300f).HpScale, 0.0001f);
            Assert.AreEqual(13.5f, At(600f).HpScale, 0.0001f);

            WaveDirector stage2 = At(0f);
            stage2.ApplyStagePressure(1, false);
            Assert.AreEqual(1.15f, stage2.HpScale, 0.0001f, "stage 2 is +15%");

            WaveDirector stage3 = At(600f);
            stage3.ApplyStagePressure(2, false);
            Assert.AreEqual(13.5f * 1.3f, stage3.HpScale, 0.001f, "stage 3 is +30%");

            WaveDirector overtime = At(600f);
            overtime.ApplyStagePressure(0, true);
            Assert.IsTrue(overtime.IsOvertime);
        }

        [Test]
        public void FirstMinuteSpawnsFarLessThanTheFinalMinute()
        {
            int firstMinute = CountSpawns(new WaveDirector(), 60f);
            Assert.GreaterOrEqual(firstMinute, 30, "the opening minute still feeds the player");
            Assert.LessOrEqual(firstMinute, 40, "the opening minute stays calm");

            int lastMinute = CountSpawns(At(540f), 60f);
            Assert.Greater(lastMinute, firstMinute * 10, "9:00-10:00 is the frantic horde");

            int fullRun = CountSpawns(new WaveDirector(), 600f);
            Assert.Greater(fullRun, 1000, "a ten-minute run is a real horde");
            Assert.Greater(fullRun, firstMinute * 30, "the run accelerates across its whole length");
        }

        static int CountSpawns(WaveDirector wave, float seconds)
        {
            int count = 0;
            const float step = 0.1f;
            int steps = (int)Math.Round(seconds / step);
            for (int i = 0; i < steps; i++) count += wave.Tick(step, new Random(i), _ => { });
            return count;
        }

        // ---------------------------------------------------------------- XP

        [Test]
        public void XpCurveMatchesTheMegabonkFormula()
        {
            // 5 + 5 * (L - 1) + floor(0.75 * max(0, L - 8)^2)
            int[] expected = { 5, 10, 15, 20, 25, 30, 35, 40, 45, 53, 61, 72 };
            var xp = new XpSystem();
            for (int level = 1; level <= expected.Length; level++)
            {
                Assert.AreEqual(level, xp.Level);
                Assert.AreEqual(expected[level - 1], xp.XpToNext, "XpToNext at level " + level);
                xp.Add(xp.XpToNext - xp.Xp);
            }
        }

        [Test]
        public void XpCurveIsMonotoneAndBendsLate()
        {
            var xp = new XpSystem();
            int previous = xp.XpToNext;
            int earlyStep = 0;
            for (int level = 1; level < 30; level++)
            {
                xp.Add(xp.XpToNext - xp.Xp);
                int next = xp.XpToNext;
                Assert.Greater(next, previous, "the curve must keep rising at level " + xp.Level);
                if (level == 9) earlyStep = next - previous;
                previous = next;
            }

            var late = new XpSystem();
            while (late.Level < 19) late.Add(late.XpToNext - late.Xp);
            int lateStep = late.XpToNext;
            late.Add(late.XpToNext - late.Xp);
            lateStep = late.XpToNext - lateStep;
            Assert.Greater(lateStep, earlyStep, "level 20 costs far more than level 10 per level");
        }

        [Test]
        public void TwentyFiveXpIsLevelThree()
        {
            var xp = new XpSystem();
            xp.Add(25);
            Assert.AreEqual(3, xp.Level);
            Assert.AreEqual(2, xp.PendingLevelUps);

            var next = new XpSystem();
            next.Add(45);
            Assert.AreEqual(4, next.Level);
            Assert.AreEqual(3, next.PendingLevelUps);
        }

        [Test]
        public void HugeXpDropDoesNotHangAndLevelsSensibly()
        {
            var xp = new XpSystem();
            Assert.IsTrue(xp.Add(1000));
            Assert.GreaterOrEqual(xp.Level, 18, "1000 XP is a late-run swarm, not a single level");
            Assert.AreEqual(xp.Level - 1, xp.PendingLevelUps);
            Assert.Less(xp.Xp, xp.XpToNext, "the remainder is always below the next threshold");
        }
    }
}
