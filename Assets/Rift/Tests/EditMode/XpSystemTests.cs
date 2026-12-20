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
            Assert.AreEqual(6, xp.XpToNext);
        }

        [Test]
        public void AddBelowThresholdDoesNotLevel()
        {
            var xp = new XpSystem();
            Assert.IsFalse(xp.Add(5));
            Assert.AreEqual(1, xp.Level);
            Assert.AreEqual(5, xp.Xp);
        }

        [Test]
        public void CrossingThresholdLevelsUpAndCarriesRemainder()
        {
            var xp = new XpSystem();
            Assert.IsTrue(xp.Add(8));
            Assert.AreEqual(2, xp.Level);
            Assert.AreEqual(2, xp.Xp);
            Assert.AreEqual(1, xp.PendingLevelUps);
        }

        [Test]
        public void LargeAddGrantsMultipleLevels()
        {
            var xp = new XpSystem();
            xp.Add(6 + 11 + 16);
            Assert.AreEqual(4, xp.Level);
            Assert.AreEqual(3, xp.PendingLevelUps);
        }

        [Test]
        public void ConsumeLevelUpDecrements()
        {
            var xp = new XpSystem();
            xp.Add(6);
            xp.ConsumeLevelUp();
            Assert.AreEqual(0, xp.PendingLevelUps);
        }

        [Test]
        public void ProgressIsFraction()
        {
            var xp = new XpSystem();
            xp.Add(3);
            Assert.AreEqual(0.5f, xp.Progress, 0.001f);
        }
    }
}
