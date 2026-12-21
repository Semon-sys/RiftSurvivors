using System;
using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using NUnit.Framework;

namespace RiftSurvivors.Tests
{
    /// <summary>Guards the anti-snowball rules that keep runs from getting OP too easily.</summary>
    public class BalanceTests
    {
        /// <summary>
        /// A context where nothing can be offered any more - every weapon owned at max level,
        /// every stat at its pick cap, every item at 3 copies - except <paramref name="itemId"/>
        /// which is owned <paramref name="itemCopies"/> times.
        /// </summary>
        static OfferContext CappedContext(string itemId, int itemCopies)
        {
            var ctx = new OfferContext { MaxWeapons = 0 };
            foreach (WeaponDefinition weapon in WeaponDatabase.All)
            {
                ctx.OwnedWeaponIds.Add(weapon.Id);
                ctx.WeaponLevels[weapon.Id] = weapon.MaxLevel;
            }
            foreach (ItemDefinition item in ItemDatabase.All)
            {
                int copies = item.Id == itemId ? itemCopies : 3;
                for (int i = 0; i < copies; i++) ctx.OwnedItemIds.Add(item.Id);
            }
            foreach (Upgrade upgrade in UpgradePool.CreateDefault().All) ctx.StatPicks[upgrade.Id] = 4;
            return ctx;
        }

        [Test]
        public void ItemOffersAreCapped()
        {
            // The only item below its copy cap is the only possible offer.
            OfferContext belowCap = CappedContext("sharp_rounds", 2);
            List<Offer> offers = OfferSystem.Roll(new Random(1), belowCap, UpgradePool.CreateDefault(), 3);
            Assert.IsTrue(offers.Exists(o => o.Type == OfferType.Item && o.Id == "sharp_rounds"),
                "an item at 2 copies must still be offered");

            // Third copy: no item may be offered any more; fallback rewards may fill the row.
            OfferContext atCap = CappedContext("sharp_rounds", 3);
            offers = OfferSystem.Roll(new Random(1), atCap, UpgradePool.CreateDefault(), 3);
            foreach (Offer offer in offers) Assert.AreNotEqual(OfferType.Item, offer.Type, offer.Id);
        }

        [Test]
        public void IntegerItemEffectsCapAtTwo()
        {
            // Projectiles/Pierce items stop being offered at 2 copies even though MaxItemCopies is 3.
            OfferContext oneCopy = CappedContext("splitter_lens", 1);
            List<Offer> offers = OfferSystem.Roll(new Random(9), oneCopy, UpgradePool.CreateDefault(), 3);
            Assert.IsTrue(offers.Exists(o => o.Type == OfferType.Item && o.Id == "splitter_lens"),
                "the first projectile item copy must be offered");

            OfferContext twoCopies = CappedContext("splitter_lens", 2);
            offers = OfferSystem.Roll(new Random(9), twoCopies, UpgradePool.CreateDefault(), 3);
            foreach (Offer offer in offers) Assert.AreNotEqual(OfferType.Item, offer.Type, offer.Id);
        }

        [Test]
        public void OfferPoolExhaustionReturnsFallback()
        {
            OfferContext ctx = CappedContext("sharp_rounds", 3);
            List<Offer> offers = OfferSystem.Roll(new Random(5), ctx, UpgradePool.CreateDefault(), 3);

            Assert.Greater(offers.Count, 0, "the offer row must never be empty");
            foreach (Offer offer in offers) Assert.AreEqual(OfferType.Fallback, offer.Type, offer.Id);
        }

        [Test]
        public void StatOffersAreCapped()
        {
            UpgradePool pool = UpgradePool.CreateDefault();
            var ctx = new OfferContext();
            foreach (Upgrade upgrade in pool.All) ctx.StatPicks[upgrade.Id] = 4;

            var offers = OfferSystem.Roll(new Random(2), ctx, pool, 3);
            foreach (Offer offer in offers) Assert.AreNotEqual(OfferType.Stat, offer.Type);
        }

        [Test]
        public void WeaponLevelsScaleDamageUpAndCooldownDown()
        {
            WeaponDefinition weapon = WeaponDatabase.All[0];
            Assert.AreEqual(weapon.BaseDamage, weapon.DamageAt(1), 0.0001f);
            Assert.Greater(weapon.DamageAt(2), weapon.DamageAt(1));
            Assert.Less(weapon.CooldownAt(2), weapon.CooldownAt(1));
        }

        [Test]
        public void XpCurveIsSteep()
        {
            // 5 + 5 * (L - 1) + floor(0.75 * max(0, L - 8)^2)
            var xp = new XpSystem();
            Assert.AreEqual(5, xp.XpToNext, "level 1");
            xp.Add(5);
            Assert.AreEqual(10, xp.XpToNext, "level 2");
            xp.Add(10);
            Assert.AreEqual(15, xp.XpToNext, "level 3");
            LevelTo(xp, 8);
            Assert.AreEqual(40, xp.XpToNext, "level 8 is the end of the linear part");
        }

        [Test]
        public void XpCurveBendsAfterLevelTen()
        {
            var xp = new XpSystem();
            Assert.AreEqual(5, xp.XpToNext);
            xp.Add(5);
            Assert.AreEqual(10, xp.XpToNext);
            xp.Add(10);
            Assert.AreEqual(15, xp.XpToNext);

            LevelTo(xp, 10);
            Assert.AreEqual(53, xp.XpToNext);
            Assert.Greater(xp.XpToNext, 5 + 5 * (xp.Level - 1), "level 10 must cost more than the linear part");

            LevelTo(xp, 15);
            Assert.AreEqual(111, xp.XpToNext);
            Assert.Greater(xp.XpToNext, 5 + 5 * (xp.Level - 1), "level 15 must cost more than the linear part");

            LevelTo(xp, 20);
            Assert.AreEqual(208, xp.XpToNext);
            Assert.Greater(xp.XpToNext, 5 + 5 * (xp.Level - 1), "level 20 must cost more than the linear part");
        }

        static void LevelTo(XpSystem xp, int level)
        {
            while (xp.Level < level) xp.Add(xp.XpToNext - xp.Xp);
        }

        [Test]
        public void EnemySpeedScalingIsCapped()
        {
            var wave = new WaveDirector();
            wave.Tick(600f, new Random(1), null); // t = 600
            Assert.LessOrEqual(wave.SpeedScale, 1.65f);
            Assert.Greater(wave.SpeedScale, 1f);

            wave.Tick(1200f, new Random(1), null); // t = 1800
            Assert.LessOrEqual(wave.SpeedScale, 1.65f);
            Assert.Greater(wave.SpeedScale, 1f);
        }

        [Test]
        public void ProgressiveChestIntervalEscalates()
        {
            Assert.AreEqual(50, GameDirector.ChestThreshold(0));
            Assert.AreEqual(75, GameDirector.ChestThreshold(1));
            Assert.AreEqual(100, GameDirector.ChestThreshold(2));
        }

        [Test]
        public void TomeCostsFollowNonlinearCurve()
        {
            var meta = new MetaProgression(new MetaData { Silver = 1000 });
            int[] expected = { 15, 40, 85, 150, 235 };
            for (int level = 0; level < expected.Length; level++)
            {
                Assert.AreEqual(expected[level], meta.TomeCost(0), "cost at tome level " + level);
                if (level < expected.Length - 1) Assert.IsTrue(meta.BuyTome(0));
            }
        }

        [Test]
        public void DuplicateItemEffectsDiminish()
        {
            ItemDefinition item = ItemDatabase.Get("sharp_rounds"); // +15% damage
            var baseStats = new PlayerStats();
            PlayerStats one = StatPipeline.Compute(baseStats, null, new[] { item });
            PlayerStats two = StatPipeline.Compute(baseStats, null, new[] { item, item });

            Assert.AreEqual(baseStats.Damage * 1.15f, one.Damage, 0.0001f);
            Assert.AreEqual(baseStats.Damage * 1.15f * (1f + 0.15f * 0.85f), two.Damage, 0.0001f);
            Assert.Less(two.Damage / one.Damage, one.Damage / baseStats.Damage, "the second copy must be weaker");
        }
    }
}
