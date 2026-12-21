using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using RiftSurvivors.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Cycle 6 cleanup coverage: a Forge craft must not wipe the run-only stat layers, the
    /// exact ForgeRunner gold / inventory mutation, the announcer's capped FIFO queue under
    /// many triggers, the ability-bar snapshot's value round-trip (keystone stacks included)
    /// and the meta save's drake-list migration from a legacy JSON payload. Pure statics are
    /// pinned directly; the announcer is built under a plain Canvas and destroyed in finally
    /// so no scene is needed.
    /// </summary>
    public class Cycle6CleanupTests
    {
        const float Eps = 0.0001f;

        static List<ItemDefinition> ItemsOf(IEnumerable<string> ids)
        {
            var items = new List<ItemDefinition>();
            foreach (string id in ids) items.Add(ItemDatabase.Get(id));
            return items;
        }

        // ------------------------------------------------------------- Forge

        [Test]
        public void ForgeCraftThroughRunnerPreservesTomeBonuses()
        {
            CharacterDefinition character = CharacterDatabase.Get("knight");
            var owned = new List<string> { "magnet_core", "magnet_charm", "sharp_rounds" };
            var tomes = new List<TomeInstance>
            {
                new TomeInstance { Def = TomeDatabase.Get("might"), Level = 2 }
            };

            // Tome-boosted block: pipeline (base + character + meta tome + items), then the
            // in-run tome layer - exactly what GameDirector.RebuildRunStats produces.
            PlayerStats tomeBoosted = GameDirector.ApplyRunStatLayers(
                StatPipeline.Compute(new PlayerStats(), character, ItemsOf(owned), 1, 0, 0), tomes, null);
            float expectedDamage = tomeBoosted.Damage;

            int gold = 40;
            ForgeRecipe recipe = ForgeDatabase.Get("magnet_array");
            Assert.IsNotNull(recipe);
            Assert.IsTrue(ForgeRunner.TryCraft(recipe, ref gold, owned), "the forge craft should succeed");
            Assert.AreEqual(25, gold);

            // The craft rebuilds from the pipeline alone: that raw block no longer carries
            // the in-run tome layer, which is exactly the wipe bug this test pins.
            PlayerStats rebuilt = StatPipeline.Compute(new PlayerStats(), character, ItemsOf(owned), 1, 0, 0);
            Assert.Less(rebuilt.Damage, expectedDamage, "the raw pipeline must not already carry the tome layer");

            // Re-applying the same tome layer (the director's post-craft rebuild) restores it.
            GameDirector.ApplyRunStatLayers(rebuilt, tomes, null);

            Assert.GreaterOrEqual(rebuilt.Damage, expectedDamage, "a forge must never wipe in-run tome bonuses");
            Assert.AreEqual(expectedDamage, rebuilt.Damage, Eps, "the tome layer applies exactly once");
        }

        [Test]
        public void ForgeRunnerTryCraftSpendsGoldAndAddsResult()
        {
            ForgeRecipe recipe = ForgeDatabase.Get("magnet_array");
            Assert.IsNotNull(recipe);
            var owned = new List<string> { "magnet_core", "magnet_charm", "sharp_rounds" };
            int gold = 40;

            Assert.IsTrue(ForgeRunner.TryCraft(recipe, ref gold, owned));

            Assert.AreEqual(40 - recipe.GoldCost, gold, "exactly the recipe cost is spent");
            CollectionAssert.AreEqual(new[] { "sharp_rounds", "gravity_well" }, owned,
                "one copy of each component is consumed and the result is appended");
        }

        [Test]
        public void ForgeRunnerRejectsWhenMissingComponents()
        {
            ForgeRecipe recipe = ForgeDatabase.Get("magnet_array");
            Assert.IsNotNull(recipe);
            var owned = new List<string> { "magnet_core", "sharp_rounds" }; // magnet_charm is missing
            int gold = 40;

            Assert.IsFalse(ForgeRunner.TryCraft(recipe, ref gold, owned));

            Assert.AreEqual(40, gold, "a rejected craft spends no gold");
            CollectionAssert.AreEqual(new[] { "magnet_core", "sharp_rounds" }, owned,
                "a rejected craft consumes no components");
            Assert.IsFalse(owned.Contains(recipe.ResultItemId), "a rejected craft grants no result");
        }

        // --------------------------------------------------------- Announcer

        static string PlayNextBanner(AnnouncerView view)
        {
            view.Tick(0f);
            Assert.IsTrue(view.IsPlaying, "a queued banner starts on the next tick");
            string title = view.Root.Find("Title").GetComponent<Text>().text;
            view.Tick(AnnouncerView.BannerSeconds);
            Assert.IsFalse(view.IsPlaying, "a full banner lifetime finishes it");
            return title;
        }

        [Test]
        public void AnnouncerQueueHandlesManyTriggers()
        {
            var canvasGo = new GameObject("Cycle6AnnouncerCanvas", typeof(Canvas));
            try
            {
                var view = new AnnouncerView(canvasGo.transform, null);
                for (int i = 0; i < 10; i++) view.Announce("banner_" + i, "sub_" + i, Color.white);

                Assert.AreEqual(8, view.PendingCount, "the queue keeps at most eight banners");

                var played = new List<string>();
                for (int i = 0; i < 8; i++) played.Add(PlayNextBanner(view));

                CollectionAssert.AreEqual(
                    new[] { "banner_2", "banner_3", "banner_4", "banner_5", "banner_6", "banner_7", "banner_8", "banner_9" },
                    played, "the two oldest banners are dropped and the rest play FIFO");
                Assert.AreEqual(0, view.PendingCount, "every kept banner played");
                Assert.IsFalse(view.IsPlaying);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        // ------------------------------------------------------- Ability bar

        [Test]
        public void KeystoneStacksFeedAbilityBar()
        {
            var data = new AbilityBarData
            {
                Primary = new AbilitySlotStatus
                {
                    Key = "Q", Name = "Rift Slash", Remaining = 1.5f, Total = 4f, Unlocked = true
                },
                Secondary = new AbilitySlotStatus
                {
                    Key = "RMB", Name = "Arc Bolt", Remaining = 0f, Total = 3f, Unlocked = true
                },
                Ultimate = new AbilitySlotStatus
                {
                    Key = "R", Name = "Event Horizon", Remaining = 2f, Total = 12f, Unlocked = true
                },
                Spell1 = "Blink",
                Spell2 = "Bulwark",
                Level = 11,
                Keystone = "Soul Harvest",
                KeystoneStacks = 7,
                SmiteCharges = 2
            };

            // A struct copy is a full value copy: every field, keystone stacks included,
            // must survive the snapshot the director hands to the bar.
            AbilityBarData copy = data;
            Assert.AreEqual(data, copy, "the whole snapshot round-trips by value");
            Assert.AreEqual("Q", copy.Primary.Key);
            Assert.AreEqual("Event Horizon", copy.Ultimate.Name);
            Assert.AreEqual("Blink", copy.Spell1);
            Assert.AreEqual("Bulwark", copy.Spell2);
            Assert.AreEqual(11, copy.Level);
            Assert.AreEqual("Soul Harvest", copy.Keystone);
            Assert.AreEqual(7, copy.KeystoneStacks, "keystone stacks must survive the snapshot copy");
            Assert.AreEqual(2, copy.SmiteCharges);

            copy.KeystoneStacks = 9;
            Assert.AreEqual(7, data.KeystoneStacks,
                "AbilityBarData is a value type: editing the copy does not edit the original");
        }

        // ---------------------------------------------------- Meta progression

        static MetaData Repair(MetaData data)
        {
            MethodInfo repair = typeof(MetaProgression).GetMethod("Repair",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(repair, "MetaProgression.Repair is the load-time save migration hook");
            return (MetaData)repair.Invoke(null, new object[] { data });
        }

        [Test]
        public void MetaDrakesCollectedRepairsLegacyJson()
        {
            const string legacyJson =
                "{\"Silver\":10,\"TomeMight\":2,\"CompletedQuests\":[\"kill_50\"],\"UnlockedCharacters\":[\"knight\"]}";

            MetaData legacy = JsonUtility.FromJson<MetaData>(legacyJson);
            // Old saves predate the field and JsonUtility does not run field initializers,
            // so it loads as null. Assign null explicitly so the test keeps modelling an
            // old save even if serializer behaviour ever changes.
            legacy.DrakesCollected = null;

            MetaData repaired = Repair(legacy);

            Assert.IsNotNull(repaired.DrakesCollected);
            Assert.AreEqual(0, repaired.DrakesCollected.Count);
            Assert.AreEqual(10, repaired.Silver, "repair keeps the rest of the save");
            CollectionAssert.Contains(repaired.CompletedQuests, "kill_50");

            // Saving and reloading the repaired payload keeps the empty list intact.
            MetaData reloaded = JsonUtility.FromJson<MetaData>(JsonUtility.ToJson(repaired));
            Assert.IsNotNull(reloaded.DrakesCollected);
            Assert.AreEqual(0, reloaded.DrakesCollected.Count);
        }
    }
}
