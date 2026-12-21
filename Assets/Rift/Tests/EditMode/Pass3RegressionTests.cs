using System.Collections.Generic;
using NUnit.Framework;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using RiftSurvivors.World;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Pass 3 regressions: the single stat rebuild path, dedicated weapon dispatch,
    /// stage preservation, victory settlement and the supporting economy/quest math.
    /// </summary>
    public class Pass3RegressionTests
    {
        [Test]
        public void StatueAndDuplicatorPreserveTomeBonuses()
        {
            // ItemStatue/DuplicatorStation call Player.AddItem, which internally recomputes the
            // stat pipeline and drops every run-only layer. EditMode cannot drive their
            // interaction (they need a live player and the E key), so this pins the exact
            // director-side aggregation those objects now trigger after the pickup:
            // pipeline -> in-run tomes -> charge-shrine picks.
            CharacterDefinition character = CharacterDatabase.Get("knight");
            var items = new List<ItemDefinition>();
            var tomes = new List<TomeInstance>
            {
                new TomeInstance { Def = TomeDatabase.Get("might"), Level = 2 }
            };
            var shrinePicks = new List<string> { "damage" };

            PlayerStats beforePickup = GameDirector.ApplyRunStatLayers(
                StatPipeline.Compute(new PlayerStats(), character, items, 1, 0, 0), tomes, shrinePicks);
            float expectedAfterItem = beforePickup.Damage * 1.15f; // sharp_rounds: damage +15%

            // The statue/duplicator pickup: the item enters the list and the pipeline is rebuilt.
            items.Add(ItemDatabase.Get("sharp_rounds"));
            PlayerStats withoutLayers = StatPipeline.Compute(new PlayerStats(), character, items, 1, 0, 0);
            PlayerStats rebuilt = withoutLayers.Clone();
            GameDirector.ApplyRunStatLayers(rebuilt, tomes, shrinePicks);

            Assert.Less(withoutLayers.Damage, rebuilt.Damage, "the tome layer must be re-applied after the item recompute");
            Assert.AreEqual(expectedAfterItem, rebuilt.Damage, 0.0001f);
        }

        [Test]
        public void AllFifteenWeaponBehaviorsHaveDedicatedHandlers()
        {
            Assert.AreEqual(15, WeaponDatabase.All.Count, "the roster is the fifteen-weapon set");
            var go = new GameObject("WeaponHandlerProbe");
            try
            {
                WeaponRunner runner = go.AddComponent<WeaponRunner>();
                foreach (WeaponDefinition weapon in WeaponDatabase.All)
                {
                    Assert.IsTrue(runner.HasDedicatedHandler(weapon.Behavior),
                        weapon.Id + " (" + weapon.Behavior + ") fell back to the legacy archetype switch");

                    // The string overload keys off the behavior id (case-insensitive).
                    string id = weapon.Behavior.ToString();
                    Assert.IsTrue(runner.HasDedicatedHandler(id), "the string overload misses " + id);
                }

                foreach (WeaponBehavior behavior in (WeaponBehavior[])System.Enum.GetValues(typeof(WeaponBehavior)))
                    Assert.IsTrue(runner.HasDedicatedHandler(behavior), behavior + " has no dedicated handler");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void NextStageAdvancePreservesFullLoadout()
        {
            var weapons = new List<WeaponInstance>();
            var blade = new WeaponInstance(WeaponDatabase.Get("blade"));
            blade.LevelUp();
            blade.LevelUp();
            weapons.Add(blade);
            weapons.Add(new WeaponInstance(WeaponDatabase.Get("halo")));

            var tomes = new List<TomeInstance>
            {
                new TomeInstance { Def = TomeDatabase.Get("might"), Level = 3 },
                new TomeInstance { Def = TomeDatabase.Get("haste"), Level = 2 }
            };
            var items = new List<ItemDefinition> { ItemDatabase.Get("sharp_rounds"), ItemDatabase.Get("plating") };
            var shrinePicks = new List<string> { "damage", "crit", "maxhp" };

            StageSnapshot snapshot = StageSnapshot.Capture(12, 250, true, 0, weapons, tomes, items, shrinePicks);
            Assert.AreEqual(12, snapshot.Level);
            Assert.AreEqual(250, snapshot.Gold);
            Assert.IsTrue(snapshot.CameraTargetPresent);
            Assert.AreEqual(0, snapshot.ExtraShrines, "no Sanctuary Beacon extra-shrine counter exists yet");

            // The stage teardown clears every carried collection...
            weapons.Clear();
            tomes.Clear();
            items.Clear();
            shrinePicks.Clear();

            // ...and the restore puts them back exactly.
            snapshot.RestoreWeapons(weapons);
            snapshot.RestoreTomes(tomes);
            snapshot.RestoreItems(items);
            snapshot.RestoreShrineStatPicks(shrinePicks);

            Assert.AreEqual(2, weapons.Count);
            Assert.AreEqual(3, weapons[0].Level, "weapon levels carry over");
            Assert.AreEqual(1, weapons[1].Level);
            Assert.AreEqual(2, tomes.Count);
            Assert.AreEqual(3, tomes[0].Level, "tome levels carry over");
            Assert.AreEqual(2, items.Count, "items carry over");
            CollectionAssert.AreEqual(new[] { "damage", "crit", "maxhp" }, shrinePicks);

            Assert.IsTrue(snapshot.Matches(StageSnapshot.Capture(12, 250, true, 0, weapons, tomes, items, shrinePicks)));
            Assert.IsFalse(snapshot.Matches(StageSnapshot.Capture(11, 250, true, 0, weapons, tomes, items, shrinePicks)),
                "a lost level must be detected");
        }

        [Test]
        public void MultiWeaponTomeScalingMath()
        {
            var stats = new PlayerStats();
            float baseDamage = stats.Damage;
            float baseRate = stats.FireRate;
            float baseSize = stats.ProjectileSize;
            int baseProjectiles = stats.Projectiles;

            // One multi-tome loadout: Might 2, Quantity 3, Haste 2, Size 2.
            TomeDatabase.Get("might").Apply(stats, 2);
            TomeDatabase.Get("quantity").Apply(stats, 3);
            TomeDatabase.Get("haste").Apply(stats, 2);
            TomeDatabase.Get("tome_size").Apply(stats, 2);

            Assert.AreEqual(baseDamage * 1.2f, stats.Damage, 0.0001f);
            Assert.AreEqual(baseProjectiles + 3, stats.Projectiles);
            Assert.AreEqual(baseRate * 1.16f, stats.FireRate, 0.0001f);
            Assert.AreEqual(baseSize * 1.2f, stats.ProjectileSize, 0.0001f);

            // Multiplicative tomes stack on the already-scaled value, not on the base.
            TomeDatabase.Get("might").Apply(stats, 1);
            Assert.AreEqual(baseDamage * 1.2f * 1.1f, stats.Damage, 0.0001f);

            // The cap is five levels: the last level of Might is +50% damage.
            var capped = new PlayerStats();
            TomeDatabase.Get("might").Apply(capped, TomeDatabase.Get("might").MaxLevel);
            Assert.AreEqual(1.5f * 1.5f, capped.Damage, 0.0001f);
        }

        [Test]
        public void ChestCostCurveKeepsEscalatingDeepIntoARun()
        {
            Assert.AreEqual(30, GameDirector.ChestCost(-3));
            Assert.AreEqual(30, GameDirector.ChestCost(0));
            Assert.AreEqual(50, GameDirector.ChestCost(1));

            // 30, 50, then Fibonacci: every later chest costs the two before it combined.
            for (int i = 2; i <= 20; i++)
            {
                Assert.AreEqual(GameDirector.ChestCost(i - 1) + GameDirector.ChestCost(i - 2),
                    GameDirector.ChestCost(i), "chest " + i);
                Assert.Greater(GameDirector.ChestCost(i), GameDirector.ChestCost(i - 1), "chest " + i);
            }

            // The kill threshold escalates in lockstep: +25 kills per chest.
            for (int i = 1; i <= 20; i++)
                Assert.AreEqual(25, GameDirector.ChestThreshold(i) - GameDirector.ChestThreshold(i - 1), "chest " + i);
        }

        [Test]
        public void BossCopyQueueDrainsAndResetsForTheNextFight()
        {
            // PendingBossCopies only increments from the altar's interact tick (needs a live
            // player), so seed the queue through its private setter and pin the drain/reset
            // contract the director relies on when it spawns 1 + copies bosses.
            System.Reflection.PropertyInfo property =
                typeof(BossCurseAltar).GetProperty(nameof(BossCurseAltar.PendingBossCopies));
            Assert.IsNotNull(property);
            System.Reflection.MethodInfo setter = property.GetSetMethod(true);
            Assert.IsNotNull(setter, "PendingBossCopies must stay settable by the altar");

            var seen = new List<int>();
            System.Action<int> handler = seen.Add;
            BossCurseAltar.BossCopiesChanged += handler;
            try
            {
                setter.Invoke(null, new object[] { 2 });
                Assert.AreEqual(2, BossCurseAltar.ConsumePendingCopies(), "queued copies are handed to the boss fight");
                Assert.AreEqual(0, BossCurseAltar.PendingBossCopies, "the queue is empty after the boss fight");

                setter.Invoke(null, new object[] { 1 });
                Assert.AreEqual(1, BossCurseAltar.ConsumePendingCopies(), "copies queued for the next fight are kept");
                Assert.AreEqual(0, BossCurseAltar.ConsumePendingCopies(), "a drained queue yields nothing");

                setter.Invoke(null, new object[] { 3 });
                BossCurseAltar.ResetPendingCopies();
                Assert.AreEqual(0, BossCurseAltar.PendingBossCopies, "a new run clears the queue");
            }
            finally
            {
                BossCurseAltar.BossCopiesChanged -= handler;
                BossCurseAltar.ResetPendingCopies();
            }

            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0 }, seen, "every queue change is reported");
        }

        [Test]
        public void FinalStageClearFeedsStageQuestProgress()
        {
            // EndRun(victory) counts the final stage through QuestTracker.OnStageCleared(Tier)
            // before paying out; this pins that settlement path.
            var meta = new MetaProgression(new MetaData());
            QuestTracker tracker = QuestTracker.Load(meta);

            tracker.OnStageCleared(2);
            Assert.AreEqual(2, tracker.ProgressOf("stage_2"));
            List<QuestDefinition> completed = tracker.DrainCompleted();
            Assert.IsTrue(completed.Exists(q => q.Id == "stage_2"), "clearing stage 2 completes its quest");

            tracker.Save(meta);
            Assert.AreEqual(2, meta.GetProgress("stage_2"), "progress is written to the meta save");
        }

        [Test]
        public void QuestRewardUnlocksCharacterAndSurvivesReload()
        {
            var meta = new MetaProgression(new MetaData());
            meta.ApplyQuestReward(QuestCatalog.Find("slay_100"));

            Assert.AreEqual(10, meta.Data.Silver);
            Assert.IsTrue(meta.IsUnlocked("cleric"));
            Assert.IsTrue(meta.Data.UnlockedCharacters.Contains("cleric"), "the legacy character list mirrors the unlock");

            // The unlock must survive the save/load round trip (JsonUtility payload, no file).
            var restored = new MetaProgression(JsonUtility.FromJson<MetaData>(JsonUtility.ToJson(meta.Data)));
            Assert.IsTrue(restored.IsUnlocked("cleric"));
            Assert.AreEqual(10, restored.Data.Silver);
        }

        [Test]
        public void FallbackOffersAlternateHealAndSilver()
        {
            List<Offer> offers = OfferSystem.Skip(5);
            Assert.AreEqual(5, offers.Count);
            for (int i = 0; i < offers.Count; i++)
            {
                Assert.AreEqual(OfferType.Fallback, offers[i].Type);
                Assert.AreEqual(i % 2 == 0 ? "fallback_heal" : "fallback_silver", offers[i].Id, "fallback " + i);
            }
        }

        [Test]
        public void VictoryOutcomeUsesItsOwnTerminalState()
        {
            Assert.AreEqual(GameDirector.State.Victory, GameDirector.OutcomeState(true));
            Assert.AreEqual(GameDirector.State.GameOver, GameDirector.OutcomeState(false));
            Assert.AreNotEqual(GameDirector.OutcomeState(true), GameDirector.OutcomeState(false));
        }
    }
}
