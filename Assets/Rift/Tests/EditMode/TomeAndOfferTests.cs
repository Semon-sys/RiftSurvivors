using System;
using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Systems;
using NUnit.Framework;

namespace RiftSurvivors.Tests
{
    /// <summary>In-run tomes: offer-pool rules, slot caps, banishment and stat application.</summary>
    public class TomeAndOfferTests
    {
        /// <summary>A context where nothing can be offered any more (weapons, items and stats capped, no tomes owned).</summary>
        static OfferContext CappedContext()
        {
            var ctx = new OfferContext { MaxWeapons = 0 };
            foreach (WeaponDefinition weapon in WeaponDatabase.All)
            {
                ctx.OwnedWeaponIds.Add(weapon.Id);
                ctx.WeaponLevels[weapon.Id] = weapon.MaxLevel;
            }
            foreach (ItemDefinition item in ItemDatabase.All)
                for (int i = 0; i < ctx.MaxItemCopies; i++) ctx.OwnedItemIds.Add(item.Id);
            foreach (Upgrade upgrade in UpgradePool.CreateDefault().All) ctx.StatPicks[upgrade.Id] = ctx.MaxStatPicks;
            return ctx;
        }

        [Test]
        public void ATomeCanBeOfferedFromAnEmptyContext()
        {
            UpgradePool pool = UpgradePool.CreateDefault();
            var ctx = new OfferContext();
            bool sawTome = false;
            for (int seed = 0; seed < 100 && !sawTome; seed++)
            {
                List<Offer> offers = OfferSystem.Roll(new Random(seed), ctx, pool, 3);
                sawTome = offers.Exists(o => o.Type == OfferType.Tome && TomeDatabase.Get(o.Id) != null);
            }
            Assert.IsTrue(sawTome, "no tome appeared across 100 deterministic seeds");
        }

        [Test]
        public void NewTomesStopWhenTomeSlotsAreFull()
        {
            var ctx = new OfferContext { MaxTomes = 2 };
            ctx.OwnedTomeIds.Add("might");
            ctx.OwnedTomeIds.Add("haste");
            ctx.TomeLevels["might"] = 1;
            ctx.TomeLevels["haste"] = 1;

            List<Offer> offers = OfferSystem.Roll(new Random(17), ctx, UpgradePool.CreateDefault(), 200);

            foreach (Offer offer in offers)
                Assert.AreNotEqual(OfferType.Tome, offer.Type, "new tome offered while full: " + offer.Id);
            Assert.IsTrue(offers.Exists(o => o.Type == OfferType.TomeLevel), "owned tomes must still level up");
        }

        [Test]
        public void MaxLevelTomeStopsOfferingItsNextLevel()
        {
            var ctx = new OfferContext();
            ctx.OwnedTomeIds.Add("might");
            ctx.TomeLevels["might"] = TomeDatabase.Get("might").MaxLevel;

            List<Offer> offers = OfferSystem.Roll(new Random(23), ctx, UpgradePool.CreateDefault(), 200);

            foreach (Offer offer in offers)
                Assert.IsFalse(offer.Type == OfferType.TomeLevel && offer.Id == "might",
                    "max-level tome was offered as a level-up");
            Assert.IsTrue(offers.Exists(o => o.Type == OfferType.Tome && o.Id != "might"),
                "a free tome slot must still offer other tomes");
        }

        [Test]
        public void BanishedTomeNeverAppears()
        {
            var banished = new HashSet<string> { "might" };
            List<Offer> offers = OfferSystem.Roll(new Random(29), new OfferContext(),
                UpgradePool.CreateDefault(), 200, banished);

            foreach (Offer offer in offers) Assert.AreNotEqual("might", offer.Id, "banished tome was offered");
        }

        [Test]
        public void CappedPoolStillReturnsNonEmptyFallbacks()
        {
            List<Offer> offers = OfferSystem.Roll(new Random(31), CappedContext(), UpgradePool.CreateDefault(), 3);
            Assert.AreEqual(3, offers.Count);
            foreach (Offer offer in offers) Assert.AreEqual(OfferType.Fallback, offer.Type);
        }

        [Test]
        public void SkipReturnsTheFallbackRewards()
        {
            List<Offer> offers = OfferSystem.Skip(3);
            Assert.AreEqual(3, offers.Count);
            foreach (Offer offer in offers) Assert.AreEqual(OfferType.Fallback, offer.Type);
        }

        [Test]
        public void TomeDatabaseHasUniqueIdsAndFiveLevels()
        {
            var ids = new HashSet<string>();
            foreach (InRunTomeDefinition tome in TomeDatabase.All)
            {
                Assert.IsTrue(ids.Add(tome.Id), "duplicate tome " + tome.Id);
                Assert.AreEqual(5, tome.MaxLevel);
                Assert.AreEqual(tome.Name, tome.NameAt(1));
                Assert.AreNotEqual(tome.Name, tome.NameAt(2));
            }
            Assert.Greater(ids.Count, 0);
        }

        [Test]
        public void TomeApplyScalesTheRequestedStat()
        {
            var mightStats = new PlayerStats();
            TomeDatabase.Get("might").Apply(mightStats, 2);
            Assert.AreEqual(1.5f * 1.2f, mightStats.Damage, 0.0001f);

            var quantityStats = new PlayerStats();
            TomeDatabase.Get("quantity").Apply(quantityStats, 2);
            Assert.AreEqual(3, quantityStats.Projectiles);

            var tormentStats = new PlayerStats();
            TomeDatabase.Get("torment").Apply(tormentStats, 3);
            Assert.AreEqual(1.5f * 1.6f, tormentStats.Damage, 0.0001f);
            Assert.AreEqual(2, tormentStats.MaxHp);
        }
    }
}
