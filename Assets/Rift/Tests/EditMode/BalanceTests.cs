using System;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Systems;
using NUnit.Framework;

namespace RiftSurvivors.Tests
{
    /// <summary>Guards the anti-snowball rules that keep runs from getting OP too easily.</summary>
    public class BalanceTests
    {
        [Test]
        public void ItemOffersAreCapped()
        {
            var ctx = new OfferContext { MaxItemCopies = 0 };
            var offers = OfferSystem.Roll(new Random(1), ctx, UpgradePool.CreateDefault(), 3);
            foreach (Offer offer in offers) Assert.AreNotEqual(OfferType.Item, offer.Type);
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
            var xp = new XpSystem();
            Assert.AreEqual(8, xp.XpToNext);
            xp.Add(8);
            Assert.AreEqual(15, xp.XpToNext);
            xp.Add(15);
            Assert.AreEqual(22, xp.XpToNext);
        }

        [Test]
        public void TomeCostsGrowByTwentyPerLevel()
        {
            var meta = new MetaProgression(new MetaData { Silver = 1000 });
            int cost = meta.TomeCost(0);
            Assert.AreEqual(25, cost);
            Assert.IsTrue(meta.BuyTome(0));
            Assert.AreEqual(cost + 20, meta.TomeCost(0));
        }

        [Test]
        public void DuplicateItemEffectsDiminish()
        {
            ItemDefinition item = ItemDatabase.Get("sharp_rounds");
            var one = StatPipeline.Compute(new PlayerStats(), null, new[] { item });
            var two = StatPipeline.Compute(new PlayerStats(), null, new[] { item, item });
            float firstGain = one.Damage / 1.5f;      // 1.15
            float secondGain = two.Damage / one.Damage; // 1.1125
            Assert.Less(secondGain, firstGain, "the second copy must be weaker");
            Assert.Greater(secondGain, 1f, "but it must still do something");
        }
    }
}
