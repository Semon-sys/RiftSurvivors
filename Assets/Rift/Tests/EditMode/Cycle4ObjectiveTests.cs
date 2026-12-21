using NUnit.Framework;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Gameplay.Abilities;
using RiftSurvivors.World;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Cycle 4 map-objective coverage: the objective half of the stage clock, the
    /// drake tint tables, jungle camp creep rolls, rift pit tuning, stealth brush
    /// defaults, keystone stat-change notifications and the player's invulnerability
    /// window. Pure statics are pinned directly; components are built on plain
    /// GameObjects and destroyed in finally so no scene is needed.
    /// </summary>
    public class Cycle4ObjectiveTests
    {
        const float Eps = 0.0001f;

        static readonly DrakeType[] AllDrakeTypes =
        {
            DrakeType.Ember, DrakeType.Tide, DrakeType.Terra, DrakeType.Storm
        };

        static void AssertTintsAreDistinct(System.Func<DrakeType, Color> tintFor, string label)
        {
            for (int i = 0; i < AllDrakeTypes.Length; i++)
            {
                for (int j = i + 1; j < AllDrakeTypes.Length; j++)
                {
                    Color a = tintFor(AllDrakeTypes[i]);
                    Color b = tintFor(AllDrakeTypes[j]);
                    Assert.AreNotEqual(a, b,
                        label + " gives " + AllDrakeTypes[i] + " and " + AllDrakeTypes[j] + " the same tint");
                    Assert.AreEqual(1f, a.a, Eps, label + " tint for " + AllDrakeTypes[i] + " should be opaque");
                    Assert.AreEqual(1f, b.a, Eps, label + " tint for " + AllDrakeTypes[j] + " should be opaque");
                }
            }
        }

        // ------------------------------------------------------ StageTimeline objectives

        [Test]
        public void ConsumeObjectiveFiresEachObjectiveOnceAtItsScheduledTime()
        {
            var timeline = new StageTimeline(1);

            Assert.IsNull(timeline.ConsumeObjective(89.99f), "the jungle camp fired early");
            Assert.AreEqual(ObjectiveEvent.JungleCamp, timeline.ConsumeObjective(90f));
            Assert.IsNull(timeline.ConsumeObjective(90f), "the jungle camp fired twice");

            Assert.IsNull(timeline.ConsumeObjective(149.99f), "the drake fired early");
            Assert.AreEqual(ObjectiveEvent.Drake, timeline.ConsumeObjective(150f));
            Assert.IsNull(timeline.ConsumeObjective(150f), "the drake fired twice");

            Assert.IsNull(timeline.ConsumeObjective(299.99f), "the rift pit fired early");
            Assert.AreEqual(ObjectiveEvent.RiftPit, timeline.ConsumeObjective(300f));
            Assert.IsNull(timeline.ConsumeObjective(300f), "the rift pit fired twice");
            Assert.IsNull(timeline.ConsumeObjective(1000f), "the objective schedule is exhausted");
        }

        [Test]
        public void ObjectivesSpawnedCountsEveryObjective()
        {
            var timeline = new StageTimeline(1);
            Assert.AreEqual(0, timeline.ObjectivesSpawned);

            timeline.ConsumeObjective(90f);
            Assert.AreEqual(1, timeline.ObjectivesSpawned);
            timeline.ConsumeObjective(90f); // a duplicate feed must not count again
            Assert.AreEqual(1, timeline.ObjectivesSpawned, "a repeated time spawns nothing more");

            timeline.ConsumeObjective(150f);
            Assert.AreEqual(2, timeline.ObjectivesSpawned);
            timeline.ConsumeObjective(300f);
            Assert.AreEqual(3, timeline.ObjectivesSpawned);

            timeline.ConsumeObjective(1000f);
            Assert.AreEqual(3, timeline.ObjectivesSpawned, "the count stops at the three scheduled objectives");
        }

        [Test]
        public void NextStageResetsTheObjectiveSchedule()
        {
            var timeline = new StageTimeline(2);
            timeline.ConsumeObjective(90f);
            timeline.ConsumeObjective(150f);
            Assert.AreEqual(ObjectiveEvent.RiftPit, timeline.ConsumeObjective(300f));
            Assert.AreEqual(3, timeline.ObjectivesSpawned);

            timeline.NextStage();

            Assert.AreEqual(1, timeline.StageIndex);
            Assert.AreEqual(0, timeline.ObjectivesSpawned, "the next stage starts with no objectives spawned");
            Assert.IsNull(timeline.ConsumeObjective(389.99f), "the schedule restarts from the new stage start");
            Assert.AreEqual(ObjectiveEvent.JungleCamp, timeline.ConsumeObjective(390f),
                "the jungle camp is due 90s into the new stage");
        }

        [Test]
        public void ConsumeObjectiveIgnoresNonFiniteTime()
        {
            var timeline = new StageTimeline(1);

            Assert.IsNull(timeline.ConsumeObjective(float.NaN));
            Assert.IsNull(timeline.ConsumeObjective(float.PositiveInfinity));
            Assert.IsNull(timeline.ConsumeObjective(float.NegativeInfinity));
            Assert.AreEqual(0f, timeline.StageElapsed, Eps);
            Assert.AreEqual(0, timeline.ObjectivesSpawned);

            Assert.AreEqual(ObjectiveEvent.JungleCamp, timeline.ConsumeObjective(90f),
                "the clock still works after bad input");
        }

        [Test]
        public void ConsumeObjectiveCatchesUpOneObjectivePerCall()
        {
            var timeline = new StageTimeline(1);

            Assert.AreEqual(ObjectiveEvent.JungleCamp, timeline.ConsumeObjective(300f),
                "a jump to 300s still fires the jungle camp first");
            Assert.AreEqual(ObjectiveEvent.Drake, timeline.ConsumeObjective(300f));
            Assert.AreEqual(ObjectiveEvent.RiftPit, timeline.ConsumeObjective(300f));
            Assert.IsNull(timeline.ConsumeObjective(300f));
            Assert.AreEqual(3, timeline.ObjectivesSpawned);
        }

        // ------------------------------------------------------ drake tints

        [Test]
        public void DrakeDirectorTintsAreDistinctPerDrakeType()
        {
            AssertTintsAreDistinct(DrakeDirector.TintFor, "DrakeDirector");
        }

        [Test]
        public void DrakeDirectorNeutralTintIsWhite()
        {
            Assert.AreEqual(Color.white, DrakeDirector.NeutralTint);
            Assert.AreEqual(Color.white, DrakeDirector.TintFor((DrakeType)99),
                "an unknown drake type falls back to the neutral tint");
        }

        [Test]
        public void ElementalDrakeTintsAreDistinctPerDrakeType()
        {
            AssertTintsAreDistinct(ElementalDrake.TintFor, "ElementalDrake");
        }

        // ------------------------------------------------------ world objectives

        [Test]
        public void CreepCountForIsDeterministicAndClamped()
        {
            Vector3[] positions =
            {
                Vector3.zero,
                new Vector3(1f, 0f, 2f),
                new Vector3(-7.3f, 0f, 4.1f),
                new Vector3(12.5f, 3f, -8.25f),
                new Vector3(-0.4f, 0f, -0.9f)
            };

            foreach (Vector3 position in positions)
            {
                int first = JungleCamp.CreepCountFor(position);
                int second = JungleCamp.CreepCountFor(position);
                Assert.AreEqual(first, second, "the creep count is deterministic for " + position);
                Assert.GreaterOrEqual(first, JungleCamp.MinCreeps, "below the minimum for " + position);
                Assert.LessOrEqual(first, JungleCamp.MaxCreeps, "above the maximum for " + position);
            }

            Assert.AreEqual(
                JungleCamp.CreepCountFor(new Vector3(1f, 0f, 2f)),
                JungleCamp.CreepCountFor(new Vector3(1f, 50f, 2f)),
                "height does not change the roll");
        }

        [Test]
        public void RiftPitConstantsAreSane()
        {
            Assert.Greater(RiftPit.PitRadius, RiftPit.ActivateRadius);
            Assert.Greater(RiftPit.ActivateRadius, 0f);
            Assert.Greater(RiftPit.GoldReward, 0);
        }

        [Test]
        public void StealthBrushDefaultsToFullTracking()
        {
            Assert.IsFalse(StealthBrush.PlayerInBrush, "EditMode has no player standing in a brush");
            Assert.AreEqual(1f, StealthBrush.EnemyTrackFactor, Eps,
                "enemies keep full tracking while the player is exposed");
            Assert.Greater(StealthBrush.BrushRadius, 0f);
        }

        // ------------------------------------------------------ components

        [Test]
        public void ChangingKeystoneRaisesStatsChanged()
        {
            var go = new GameObject("Cycle4KeystoneStatsChanged");
            try
            {
                var engine = go.AddComponent<KeystoneEngine>();
                int raises = 0;
                System.Action handler = () => raises++;
                engine.StatsChanged += handler;
                try
                {
                    Assert.AreEqual(KeystoneId.Warlord, engine.Keystone, "the default keystone");

                    engine.Keystone = KeystoneId.SoulHarvest;
                    Assert.GreaterOrEqual(raises, 1, "changing the keystone rebuilds the run stats");

                    int beforeSameValue = raises;
                    engine.Keystone = KeystoneId.SoulHarvest;
                    Assert.AreEqual(beforeSameValue, raises, "re-setting the same keystone raises nothing");
                }
                finally
                {
                    engine.StatsChanged -= handler;
                }

                int afterUnsubscribe = raises;
                engine.Keystone = KeystoneId.Windrunner;
                Assert.AreEqual(afterUnsubscribe, raises, "unsubscribed handlers stop receiving StatsChanged");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SetInvulnerableOnlyExtendsTheWindow()
        {
            var go = new GameObject("Cycle4PlayerInvulnerable");
            try
            {
                var player = go.AddComponent<PlayerController>();
                Assert.AreEqual(0f, player.InvulnerableRemaining, Eps);
                Assert.IsFalse(player.IsInvulnerable);

                player.SetInvulnerable(2f);
                Assert.Greater(player.InvulnerableRemaining, 1.9f);
                Assert.IsTrue(player.IsInvulnerable);

                player.SetInvulnerable(0.5f);
                Assert.Greater(player.InvulnerableRemaining, 1.9f, "a shorter request never cuts the window");

                player.SetInvulnerable(3f);
                Assert.AreEqual(3f, player.InvulnerableRemaining, Eps, "a longer request extends the window");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
