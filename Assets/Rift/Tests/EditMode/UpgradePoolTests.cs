using System;
using System.Collections.Generic;
using RiftSurvivors.Core;
using NUnit.Framework;

namespace RiftSurvivors.Tests
{
    public class UpgradePoolTests
    {
        [Test]
        public void DefaultPoolHasUniqueIds()
        {
            var pool = UpgradePool.CreateDefault();
            var ids = new HashSet<string>();
            foreach (var u in pool.All) Assert.IsTrue(ids.Add(u.Id), "duplicate " + u.Id);
            Assert.AreEqual(14, ids.Count);
        }

        [Test]
        public void RollReturnsRequestedCountDistinct()
        {
            var pool = UpgradePool.CreateDefault();
            var roll = pool.Roll(new Random(1), 3);
            Assert.AreEqual(3, roll.Count);
            var ids = new HashSet<string>();
            foreach (var u in roll) Assert.IsTrue(ids.Add(u.Id));
        }

        [Test]
        public void RollSkipsExcluded()
        {
            var pool = UpgradePool.CreateDefault();
            var excluded = new HashSet<string>();
            foreach (var u in pool.All) if (u.Id != "damage") excluded.Add(u.Id);
            var roll = pool.Roll(new Random(1), 3, excluded);
            Assert.AreEqual(1, roll.Count);
            Assert.AreEqual("damage", roll[0].Id);
        }

        [Test]
        public void RollDeterministicForSeed()
        {
            var pool = UpgradePool.CreateDefault();
            var a = pool.Roll(new Random(42), 3);
            var b = pool.Roll(new Random(42), 3);
            for (int i = 0; i < 3; i++) Assert.AreEqual(a[i].Id, b[i].Id);
        }

        [Test]
        public void PlayerStatsApplyMutates()
        {
            var stats = new PlayerStats();
            float damage = stats.Damage;
            Assert.IsTrue(stats.Apply("damage"));
            Assert.Greater(stats.Damage, damage);
            Assert.IsTrue(stats.Apply("multishot"));
            Assert.AreEqual(2, stats.Projectiles);
            Assert.IsFalse(stats.Apply("nope"));
        }
    }
}
