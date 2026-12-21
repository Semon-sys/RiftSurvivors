using RiftSurvivors.Core;
using NUnit.Framework;

namespace RiftSurvivors.Tests
{
    public class XpSystemTests
    {
        [Test]
        public void StartsAtLevelOne()
        {
            var xp = new XpSystem();
            Assert.AreEqual(1, xp.Level);
            Assert.AreEqual(5, xp.XpToNext);
        }

        [Test]
        public void AddBelowThresholdDoesNotLevel()
        {
            var xp = new XpSystem();
            Assert.IsFalse(xp.Add(4));
            Assert.AreEqual(1, xp.Level);
            Assert.AreEqual(4, xp.Xp);
        }

        [Test]
        public void CrossingThresholdLevelsUpAndCarriesRemainder()
        {
            var xp = new XpSystem();
            // Level 1 costs 5, so 10 XP levels once and carries the other 5 into level 2.
            Assert.IsTrue(xp.Add(10));
            Assert.AreEqual(2, xp.Level);
            Assert.AreEqual(5, xp.Xp);
            Assert.AreEqual(1, xp.PendingLevelUps);
        }

        [Test]
        public void LargeAddGrantsMultipleLevels()
        {
            var xp = new XpSystem();
            xp.Add(5 + 10 + 15 + 2); // three thresholds plus a remainder
            Assert.AreEqual(4, xp.Level);
            Assert.AreEqual(2, xp.Xp);
            Assert.AreEqual(3, xp.PendingLevelUps);
        }

        [Test]
        public void ConsumeLevelUpDecrements()
        {
            var xp = new XpSystem();
            xp.Add(5);
            xp.ConsumeLevelUp();
            Assert.AreEqual(0, xp.PendingLevelUps);
        }

        [Test]
        public void ProgressIsFraction()
        {
            var xp = new XpSystem();
            xp.Add(4);
            Assert.AreEqual(0.8f, xp.Progress, 0.001f);
        }
    }
}
