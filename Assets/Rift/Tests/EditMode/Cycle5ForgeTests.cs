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
    /// Cycle 5 coverage: the Forge math, iconic item passives, the announcer banner queue
    /// and the meta save's drake collection. Pure statics are pinned directly; the
    /// announcer is built under a plain Canvas and destroyed in finally so no scene is needed.
    /// </summary>
    public class Cycle5ForgeTests
    {
        const float Eps = 0.0001f;

        // ------------------------------------------------------------ Economy / Shop

        [Test]
        public void ChestCostStartsAtThirtyAndScalesUp()
        {
            Assert.AreEqual(30, GameDirector.ChestCost(0));
            Assert.AreEqual(50, GameDirector.ChestCost(1));
            Assert.AreEqual(80, GameDirector.ChestCost(2));
            Assert.Greater(GameDirector.ChestCost(4), GameDirector.ChestCost(3));
        }

        [Test]
        public void ChestThresholdGrowsLinearlyByTwentyFive()
        {
            Assert.AreEqual(50, GameDirector.ChestThreshold(0));
            Assert.AreEqual(75, GameDirector.ChestThreshold(1));
            Assert.AreEqual(100, GameDirector.ChestThreshold(2));
            Assert.AreEqual(150, GameDirector.ChestThreshold(4));
        }

        [Test]
        public void ApplyRunStatLayersStacksTomesAndShrinePicks()
        {
            var stats = new PlayerStats();
            float baseDamage = stats.Damage;
            var tomes = new List<TomeInstance>
            {
                new TomeInstance { Def = TomeDatabase.Get("might"), Level = 2 }
            };
            GameDirector.ApplyRunStatLayers(stats, tomes, new[] { "damage" });
            Assert.Greater(stats.Damage, baseDamage * 1.2f);
        }

        [Test]
        public void ApplyRunStatLayersHandlesNullInputsSafely()
        {
            var stats = new PlayerStats();
            float baseDamage = stats.Damage;
            Assert.IsNull(GameDirector.ApplyRunStatLayers(null, null, null));
            Assert.AreSame(stats, GameDirector.ApplyRunStatLayers(stats, null, null));
            Assert.AreEqual(baseDamage, stats.Damage, Eps);
        }

        [Test]
        public void ItemDatabaseHasValidNonTomeShopItems()
        {
            int nonTome = 0;
            for (int i = 0; i < ItemDatabase.All.Count; i++)
            {
                ItemDefinition item = ItemDatabase.All[i];
                if (item != null && item.Tag != "tome") nonTome++;
            }
            Assert.GreaterOrEqual(nonTome, 5, "gold shops need a healthy non-tome pool");
        }

        [Test]
        public void AllTenCharactersExistWithUniqueIds()
        {
            Assert.AreEqual(10, CharacterDatabase.All.Count);
            var ids = new HashSet<string>();
            for (int i = 0; i < CharacterDatabase.All.Count; i++)
                Assert.IsTrue(ids.Add(CharacterDatabase.All[i].Id), "duplicate id " + CharacterDatabase.All[i].Id);
        }

        // ------------------------------------------------------- IconicPassives

        [Test]
        public void PassiveForMapsExactlyTheSixIconicItems()
        {
            IconicPassive[] expected =
            {
                IconicPassive.Executioner,
                IconicPassive.Thorns,
                IconicPassive.Vampiric,
                IconicPassive.Overclock,
                IconicPassive.Freeze,
                IconicPassive.Greed
            };

            Assert.AreEqual(expected.Length, IconicPassives.ItemIds.Count);
            var seen = new HashSet<string>();
            for (int i = 0; i < IconicPassives.ItemIds.Count; i++)
            {
                string id = IconicPassives.ItemIds[i];
                Assert.IsTrue(seen.Add(id), "duplicate iconic id " + id);
                Assert.IsNotNull(ItemDatabase.Get(id), id + " is not a real item id");

                IconicPassive? passive = IconicPassives.PassiveFor(id);
                Assert.IsTrue(passive.HasValue, id + " should map to a passive");
                Assert.AreEqual(expected[i], passive.Value);
            }

            Assert.IsNull(IconicPassives.PassiveFor("sharp_rounds"), "ordinary items grant no iconic passive");
            Assert.IsNull(IconicPassives.PassiveFor("not_an_item"));
            Assert.IsNull(IconicPassives.PassiveFor(null));
            Assert.IsNull(IconicPassives.PassiveFor(""));
        }

        static void AssertIconicStatsUnchanged(PlayerStats stats)
        {
            var baseline = new PlayerStats();
            Assert.AreEqual(baseline.CritChance, stats.CritChance, Eps);
            Assert.AreEqual(baseline.Thorns, stats.Thorns);
            Assert.AreEqual(baseline.Lifesteal, stats.Lifesteal, Eps);
            Assert.AreEqual(baseline.FireRate, stats.FireRate, Eps);
            Assert.AreEqual(baseline.ProjectileSpeed, stats.ProjectileSpeed, Eps);
            Assert.AreEqual(baseline.SilverGain, stats.SilverGain, Eps);
        }

        [Test]
        public void ApplyToEmptyOrNullListLeavesStatsUnchanged()
        {
            var stats = new PlayerStats();

            IconicPassives.Apply(stats, new List<ItemDefinition>());
            IconicPassives.Apply(stats, null);

            AssertIconicStatsUnchanged(stats);
        }

        [Test]
        public void ApplyIgnoresNullAndNonIconicItems()
        {
            var stats = new PlayerStats();

            IconicPassives.Apply(stats, new List<ItemDefinition>
            {
                ItemDatabase.Get("sharp_rounds"),
                null,
                ItemDatabase.Get("servos")
            });

            AssertIconicStatsUnchanged(stats);
        }

        static PlayerStats StatsAfter(IconicPassive passive)
        {
            var stats = new PlayerStats();
            IconicPassives.Apply(stats, passive);
            return stats;
        }

        [Test]
        public void ExecutionerRaisesCritChance()
        {
            var baseline = new PlayerStats();
            PlayerStats stats = StatsAfter(IconicPassive.Executioner);

            Assert.AreEqual(baseline.CritChance + IconicPassives.ExecutionerCritChance, stats.CritChance, Eps);
            Assert.AreEqual(baseline.FireRate, stats.FireRate, Eps, "only crit chance changes");
        }

        [Test]
        public void ThornsRaisesThorns()
        {
            var baseline = new PlayerStats();
            PlayerStats stats = StatsAfter(IconicPassive.Thorns);

            Assert.AreEqual(baseline.Thorns + IconicPassives.ThornsReflect, stats.Thorns);
            Assert.AreEqual(baseline.CritChance, stats.CritChance, Eps, "only thorns changes");
        }

        [Test]
        public void VampiricRaisesLifesteal()
        {
            var baseline = new PlayerStats();
            PlayerStats stats = StatsAfter(IconicPassive.Vampiric);

            Assert.AreEqual(baseline.Lifesteal + IconicPassives.VampiricLifesteal, stats.Lifesteal, Eps);
        }

        [Test]
        public void OverclockMultipliesFireRate()
        {
            var baseline = new PlayerStats();
            PlayerStats stats = StatsAfter(IconicPassive.Overclock);

            Assert.AreEqual(baseline.FireRate * IconicPassives.OverclockFireRateMultiplier, stats.FireRate, Eps);
            Assert.Greater(stats.FireRate, baseline.FireRate);
        }

        [Test]
        public void FreezeMultipliesProjectileSpeed()
        {
            var baseline = new PlayerStats();
            PlayerStats stats = StatsAfter(IconicPassive.Freeze);

            Assert.AreEqual(baseline.ProjectileSpeed * IconicPassives.FreezeProjectileSpeedMultiplier,
                stats.ProjectileSpeed, Eps);
            Assert.Greater(stats.ProjectileSpeed, baseline.ProjectileSpeed);
        }

        [Test]
        public void GreedMultipliesSilverGain()
        {
            var baseline = new PlayerStats();
            PlayerStats stats = StatsAfter(IconicPassive.Greed);

            Assert.AreEqual(baseline.SilverGain * IconicPassives.GreedSilverGainMultiplier, stats.SilverGain, Eps);
            Assert.Greater(stats.SilverGain, baseline.SilverGain);
        }

        [Test]
        public void TwoIconicCopiesStackTwice()
        {
            ItemDefinition thorns = ItemDatabase.Get("spike_mail");
            var thornStats = new PlayerStats();
            IconicPassives.Apply(thornStats, new List<ItemDefinition> { thorns, thorns });
            Assert.AreEqual(2 * IconicPassives.ThornsReflect, thornStats.Thorns, "two copies reflect twice");

            ItemDefinition overclock = ItemDatabase.Get("overclock_battery");
            var rateStats = new PlayerStats();
            IconicPassives.Apply(rateStats, new List<ItemDefinition> { overclock, overclock });
            Assert.AreEqual(
                new PlayerStats().FireRate
                    * IconicPassives.OverclockFireRateMultiplier
                    * IconicPassives.OverclockFireRateMultiplier,
                rateStats.FireRate, Eps);
        }

        // --------------------------------------------------------- AnnouncerView

        static string TickAndReadTitle(AnnouncerView view)
        {
            view.Tick(0f);
            Assert.IsTrue(view.IsPlaying, "a queued banner should start playing");
            string title = view.Root.Find("Title").GetComponent<Text>().text;
            view.Tick(AnnouncerView.BannerSeconds);
            Assert.IsFalse(view.IsPlaying, "a full banner lifetime finishes it");
            return title;
        }

        [Test]
        public void AnnounceQueuesBannerAndTickPlaysAndCompletesIt()
        {
            var canvasGo = new GameObject("AnnouncerCanvas", typeof(Canvas));
            try
            {
                var view = new AnnouncerView(canvasGo.transform, null);
                Assert.IsNotNull(view.Root);
                Assert.IsFalse(view.IsPlaying);
                Assert.AreEqual(0, view.PendingCount);

                view.Announce("Wave 5", "incoming", Color.white);
                Assert.AreEqual(1, view.PendingCount, "Announce queues a banner");
                Assert.IsFalse(view.IsPlaying, "queueing does not start playback");

                view.Tick(0f);
                Assert.IsTrue(view.IsPlaying, "the first tick starts the banner");
                Assert.AreEqual(0, view.PendingCount);
                Assert.AreEqual(0f, view.CurrentAlpha, Eps, "a banner starts fully faded out");

                view.Tick(AnnouncerView.BannerSeconds * 0.5f);
                Assert.IsTrue(view.IsPlaying, "the banner is still on screen mid-lifetime");
                Assert.AreEqual(1f, view.CurrentAlpha, Eps, "the middle of the banner is fully opaque");

                view.Tick(AnnouncerView.BannerSeconds);
                Assert.IsFalse(view.IsPlaying, "a full lifetime completes the banner");
                Assert.AreEqual(0f, view.CurrentAlpha, Eps);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void EmptyTitleIsIgnored()
        {
            var canvasGo = new GameObject("AnnouncerCanvas", typeof(Canvas));
            try
            {
                var view = new AnnouncerView(canvasGo.transform, null);

                view.Announce("", "subtitle only", Color.white);
                view.Announce(null, null, Color.white);

                Assert.AreEqual(0, view.PendingCount);
                Assert.IsFalse(view.IsPlaying);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void QueuePlaysInFifoOrder()
        {
            var canvasGo = new GameObject("AnnouncerCanvas", typeof(Canvas));
            try
            {
                var view = new AnnouncerView(canvasGo.transform, null);
                view.Announce("first", "", Color.white);
                view.Announce("second", "", Color.white);
                view.Announce("third", "", Color.white);
                Assert.AreEqual(3, view.PendingCount);

                Assert.AreEqual("first", TickAndReadTitle(view));
                Assert.AreEqual("second", TickAndReadTitle(view));
                Assert.AreEqual("third", TickAndReadTitle(view));
                Assert.AreEqual(0, view.PendingCount);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void QueueIsCappedAtEight()
        {
            var canvasGo = new GameObject("AnnouncerCanvas", typeof(Canvas));
            try
            {
                var view = new AnnouncerView(canvasGo.transform, null);
                for (int i = 0; i < 10; i++) view.Announce("banner_" + i, "", Color.white);

                Assert.AreEqual(8, view.PendingCount, "the queue keeps at most eight banners");

                view.Tick(0f);
                Assert.AreEqual("banner_2", view.Root.Find("Title").GetComponent<Text>().text,
                    "the two oldest banners were dropped");
                Assert.AreEqual(7, view.PendingCount);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // ------------------------------------------------------- MetaProgression

        [Test]
        public void FreshMetaDataHasANonNullDrakesCollectedList()
        {
            var data = new MetaData();
            Assert.IsNotNull(data.DrakesCollected);
            Assert.AreEqual(0, data.DrakesCollected.Count);

            var meta = new MetaProgression(null);
            Assert.IsNotNull(meta.Data);
            Assert.IsNotNull(meta.Data.DrakesCollected);
        }

        [Test]
        public void DrakesCollectedSurvivesJsonRoundTrip()
        {
            var data = new MetaData();
            data.DrakesCollected.Add("ember");
            data.DrakesCollected.Add("tide");

            MetaData loaded = JsonUtility.FromJson<MetaData>(JsonUtility.ToJson(data));

            Assert.IsNotNull(loaded.DrakesCollected);
            CollectionAssert.AreEqual(new[] { "ember", "tide" }, loaded.DrakesCollected);
        }

        static MetaData Repair(MetaData data)
        {
            MethodInfo repair = typeof(MetaProgression).GetMethod("Repair",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(repair, "MetaProgression.Repair is the load-time save migration hook");
            return (MetaData)repair.Invoke(null, new object[] { data });
        }

        [Test]
        public void LegacyJsonWithoutDrakesFieldRepairsToAnEmptyList()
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
        }
    }
}
