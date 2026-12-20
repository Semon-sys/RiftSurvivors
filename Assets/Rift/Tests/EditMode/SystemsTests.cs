using System.Collections.Generic;
using NUnit.Framework;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Systems;

namespace RiftSurvivors.Tests
{
    public class StatPipelineTests
    {
        [Test]
        public void CharacterModifiersApply()
        {
            var baseStats = new PlayerStats();
            PlayerStats knight = StatPipeline.Compute(baseStats, CharacterDatabase.Get("knight"), null);
            PlayerStats ranger = StatPipeline.Compute(baseStats, CharacterDatabase.Get("ranger"), null);

            Assert.Greater(ranger.MoveSpeed, knight.MoveSpeed);
            Assert.Greater(ranger.CritChance, knight.CritChance);
            Assert.AreEqual(6.5f * 1.12f, ranger.MoveSpeed, 0.0001f);
            Assert.AreEqual(0.05f + 0.10f, ranger.CritChance, 0.0001f);
        }

        [Test]
        public void ItemEffectsStackMultiplicatively()
        {
            ItemDefinition sharp = ItemDatabase.Get("sharp_rounds"); // +15% damage each
            var items = new List<ItemDefinition> { sharp, sharp };
            var baseStats = new PlayerStats();

            PlayerStats result = StatPipeline.Compute(baseStats, null, items);

            Assert.AreEqual(baseStats.Damage * 1.15f * (1f + 0.15f * 0.85f), result.Damage, 0.0001f);
            Assert.Greater(result.Damage, baseStats.Damage * 1.15f); // still stacks
            Assert.Less(result.Damage, baseStats.Damage * 1.30f);   // but with diminishing returns
        }

        [Test]
        public void MaxHpStaysAtLeastOne()
        {
            var baseStats = new PlayerStats { MaxHp = 1 };
            PlayerStats result = StatPipeline.Compute(baseStats, CharacterDatabase.Get("ranger"), null); // 1 - 1 = 0 → clamped

            Assert.AreEqual(1, result.MaxHp);
            Assert.AreEqual(1, baseStats.MaxHp);
        }

        [Test]
        public void TomeBonusesApply()
        {
            var baseStats = new PlayerStats();
            PlayerStats result = StatPipeline.Compute(baseStats, null, null,
                tomeMight: 2, tomeVitality: 3, tomeHaste: 5);

            Assert.AreEqual(baseStats.Damage * 1.10f, result.Damage, 0.0001f);
            Assert.AreEqual(baseStats.MaxHp + 3, result.MaxHp);
            Assert.AreEqual(baseStats.FireRate * 1.20f, result.FireRate, 0.0001f);
        }

        [Test]
        public void ComputeDoesNotMutateInputStats()
        {
            var baseStats = new PlayerStats();
            float damage = baseStats.Damage;
            float fireRate = baseStats.FireRate;
            float moveSpeed = baseStats.MoveSpeed;
            float critChance = baseStats.CritChance;
            int maxHp = baseStats.MaxHp;

            var items = new List<ItemDefinition> { ItemDatabase.Get("sharp_rounds"), ItemDatabase.Get("servos") };
            StatPipeline.Compute(baseStats, CharacterDatabase.Get("ranger"), items, 3, 2, 1);

            Assert.AreEqual(damage, baseStats.Damage);
            Assert.AreEqual(fireRate, baseStats.FireRate);
            Assert.AreEqual(moveSpeed, baseStats.MoveSpeed);
            Assert.AreEqual(critChance, baseStats.CritChance);
            Assert.AreEqual(maxHp, baseStats.MaxHp);
        }
    }

    public class RunStateTests
    {
        [Test]
        public void SameSeedProducesSameSequence()
        {
            var a = new RunState(12345);
            var b = new RunState(12345);

            for (int i = 0; i < 32; i++)
                Assert.AreEqual(a.NextInt(1000), b.NextInt(1000), "roll " + i);
        }

        [Test]
        public void DifferentSeedsProduceDifferentSequences()
        {
            var a = new RunState(1);
            var b = new RunState(2);
            bool anyDifferent = false;

            for (int i = 0; i < 32 && !anyDifferent; i++)
                anyDifferent = a.NextInt(1000) != b.NextInt(1000);

            Assert.IsTrue(anyDifferent);
        }

        [Test]
        public void CountersAccumulateAndNegativeSilverIsIgnored()
        {
            var run = new RunState(7);
            run.AddKill();
            run.AddKill();
            run.AddTime(1.5f);
            run.AddTime(2.25f);
            run.AddSilver(10);
            run.AddSilver(-5);
            run.AddSilver(3);

            Assert.AreEqual(2, run.Kills);
            Assert.AreEqual(3.75f, run.Time, 0.0001f);
            Assert.AreEqual(13, run.SilverEarned);
        }
    }

    public class MetaProgressionTests
    {
        static MetaProgression NewMeta() => new MetaProgression(new MetaData());

        [Test]
        public void AddAndSpendSilver()
        {
            MetaProgression meta = NewMeta();
            meta.AddSilver(100);
            meta.AddSilver(-5); // ignored
            Assert.AreEqual(100, meta.Data.Silver);

            Assert.IsTrue(meta.SpendSilver(30));
            Assert.AreEqual(70, meta.Data.Silver);
        }

        [Test]
        public void SpendSilverFailsWhenPoor()
        {
            MetaProgression meta = NewMeta();
            meta.AddSilver(5);

            Assert.IsFalse(meta.SpendSilver(10));
            Assert.AreEqual(5, meta.Data.Silver);
        }

        [Test]
        public void CompleteQuestOnlySucceedsOnce()
        {
            MetaProgression meta = NewMeta();

            Assert.IsTrue(meta.CompleteQuest("kill_50"));
            Assert.IsFalse(meta.CompleteQuest("kill_50"));
            Assert.IsTrue(meta.IsQuestComplete("kill_50"));
            Assert.AreEqual(1, meta.Data.CompletedQuests.Count);
        }

        [Test]
        public void BuyTomeSpendsSilverAndRaisesLevelAndCost()
        {
            MetaProgression meta = NewMeta();
            meta.AddSilver(1000);
            int cost = meta.TomeCost(0);

            Assert.AreEqual(15, cost);
            Assert.AreEqual(0, meta.TomeLevel(0));

            Assert.IsTrue(meta.BuyTome(0));
            Assert.AreEqual(1, meta.TomeLevel(0));
            Assert.AreEqual(cost + 25, meta.TomeCost(0));
            Assert.AreEqual(1000 - cost, meta.Data.Silver);
        }

        [Test]
        public void BuyTomeFailsWithoutSilver()
        {
            MetaProgression meta = NewMeta();

            Assert.IsFalse(meta.BuyTome(1));
            Assert.AreEqual(0, meta.TomeLevel(1));
        }
    }

    public class QuestSystemTests
    {
        static QuestDefinition Quest(string id, QuestMetric metric)
            => new QuestDefinition(id, id, metric, 1, 0);

        [Test]
        public void ProgressMapsEachMetric()
        {
            Assert.AreEqual(7, QuestSystem.Progress(Quest("kills", QuestMetric.Kills), 7, 3, 4.9f, 2));
            Assert.AreEqual(3, QuestSystem.Progress(Quest("level", QuestMetric.Level), 7, 3, 4.9f, 2));
            Assert.AreEqual(4, QuestSystem.Progress(Quest("time", QuestMetric.SurviveSeconds), 7, 3, 4.9f, 2));
            Assert.AreEqual(2, QuestSystem.Progress(Quest("wave", QuestMetric.Wave), 7, 3, 4.9f, 2));
        }

        [Test]
        public void EvaluateCompletesQuestAndReturnsItOnce()
        {
            MetaProgression meta = new MetaProgression(new MetaData());

            List<QuestDefinition> first = QuestSystem.Evaluate(meta, 50, 1, 0f, 1);
            Assert.AreEqual(1, first.Count);
            Assert.AreEqual("kill_50", first[0].Id);
            Assert.IsTrue(meta.IsQuestComplete("kill_50"));

            List<QuestDefinition> second = QuestSystem.Evaluate(meta, 50, 1, 0f, 1);
            Assert.AreEqual(0, second.Count);
        }

        [Test]
        public void EvaluateReturnsEveryNewlyCompletedQuest()
        {
            MetaProgression meta = new MetaProgression(new MetaData());

            List<QuestDefinition> completed = QuestSystem.Evaluate(meta, 250, 10, 120f, 5);

            Assert.AreEqual(QuestDatabase.All.Count, completed.Count);
        }
    }

    public class OfferSystemTests
    {
        [Test]
        public void RollReturnsThreeDistinctIds()
        {
            List<Offer> offers = OfferSystem.Roll(new System.Random(42), new OfferContext(),
                UpgradePool.CreateDefault(), 3);

            Assert.AreEqual(3, offers.Count);
            var ids = new HashSet<string>();
            foreach (Offer offer in offers)
                Assert.IsTrue(ids.Add(offer.Id), "duplicate " + offer.Id);
        }

        [Test]
        public void NoNewWeaponOfferWhenWeaponSlotsFull()
        {
            var ctx = new OfferContext { MaxWeapons = 2 };
            ctx.OwnedWeaponIds.Add("blade");
            ctx.OwnedWeaponIds.Add("bolter");

            List<Offer> offers = OfferSystem.Roll(new System.Random(7), ctx,
                UpgradePool.CreateDefault(), 200);

            foreach (Offer offer in offers)
                Assert.AreNotEqual(OfferType.NewWeapon, offer.Type, offer.Id);
        }

        [Test]
        public void BanishedIdsNeverAppear()
        {
            var banished = new HashSet<string> { "sharp_rounds", "blade" };

            List<Offer> offers = OfferSystem.Roll(new System.Random(11), new OfferContext(),
                UpgradePool.CreateDefault(), 200, banished);

            foreach (Offer offer in offers)
                Assert.IsFalse(banished.Contains(offer.Id), "banished " + offer.Id + " was offered");
        }

        [Test]
        public void WeaponLevelOffersRespectMaxLevel()
        {
            var ctx = new OfferContext();
            ctx.OwnedWeaponIds.Add("blade");
            ctx.WeaponLevels["blade"] = 8; // MaxLevel

            List<Offer> offers = OfferSystem.Roll(new System.Random(3), ctx,
                UpgradePool.CreateDefault(), 200);

            foreach (Offer offer in offers)
                Assert.IsFalse(offer.Type == OfferType.WeaponLevel && offer.Id == "blade",
                    "max-level blade was offered as a WeaponLevel upgrade");
        }

        [Test]
        public void WeaponLevelOfferAppearsBelowMaxLevel()
        {
            var ctx = new OfferContext();
            ctx.OwnedWeaponIds.Add("blade");
            ctx.WeaponLevels["blade"] = 7;

            List<Offer> offers = OfferSystem.Roll(new System.Random(3), ctx,
                UpgradePool.CreateDefault(), 200);

            Assert.IsTrue(offers.Exists(o => o.Type == OfferType.WeaponLevel && o.Id == "blade"));
        }
    }
}
