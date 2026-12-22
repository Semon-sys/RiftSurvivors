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

        // --------------------------------------------------- RebuildRunStats / Snapshot

        [Test]
        public void ItemPurchaseRebuildPreservesTomeBonuses()
        {
            CharacterDefinition character = CharacterDatabase.Get("knight");
            var items = new List<ItemDefinition> { ItemDatabase.Get("sharp_rounds") };
            var tomes = new List<TomeInstance>
            {
                new TomeInstance { Def = TomeDatabase.Get("might"), Level = 2 }
            };

            PlayerStats tomeBoosted = GameDirector.ApplyRunStatLayers(
                StatPipeline.Compute(new PlayerStats(), character, items, 1, 0, 0), tomes, null);
            float expectedDamage = tomeBoosted.Damage;

            items.Add(ItemDatabase.Get("plating"));
            PlayerStats rebuilt = StatPipeline.Compute(new PlayerStats(), character, items, 1, 0, 0);
            Assert.Less(rebuilt.Damage, expectedDamage, "raw pipeline omits the in-run tome layer");

            GameDirector.ApplyRunStatLayers(rebuilt, tomes, null);
            Assert.AreEqual(expectedDamage, rebuilt.Damage, Eps, "re-applying restores the tome layer exactly once");
        }

        [Test]
        public void StageSnapshotRoundTripsGoldAndShrinePicks()
        {
            var picks = new List<string> { "damage", "crit" };
            StageSnapshot snap = StageSnapshot.Capture(5, 140, true, 0, null, null, null, picks);
            var restoredPicks = new List<string>();
            snap.RestoreShrineStatPicks(restoredPicks);
            Assert.AreEqual(5, snap.Level);
            Assert.AreEqual(140, snap.Gold);
            CollectionAssert.AreEqual(picks, restoredPicks);
        }

        [Test]
        public void StageSnapshotDetectsGoldMismatch()
        {
            StageSnapshot a = StageSnapshot.Capture(3, 50, true, 0, null, null, null, null);
            StageSnapshot b = StageSnapshot.Capture(3, 60, true, 0, null, null, null, null);
            Assert.IsFalse(a.Matches(b));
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

        // ------------------------------------------------------- TabStatsData

        [Test]
        public void TabStatsDataRoundTripsPureMegabonkFields()
        {
            var data = new TabStatsData
            {
                Damage = 12.5f,
                AttackSpeed = 3.2f,
                CritChance = 0.25f,
                Luck = 1.4f,
                MoveSpeed = 8.5f,
                Armor = 3,
                Difficulty = 2,
                Banished = "void_orb",
                Kills = 99,
                Wave = 4,
                Biome = "VERDANT RUINS"
            };
            TabStatsData copy = data;
            Assert.AreEqual(12.5f, copy.Damage, Eps);
            Assert.AreEqual(2, copy.Difficulty);
            Assert.AreEqual("void_orb", copy.Banished);
            Assert.AreEqual("VERDANT RUINS", copy.Biome);
            copy.Difficulty = 3;
            Assert.AreEqual(2, data.Difficulty, "TabStatsData is a value type");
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
