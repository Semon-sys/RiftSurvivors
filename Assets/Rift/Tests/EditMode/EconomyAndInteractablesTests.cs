using System.Collections.Generic;
using NUnit.Framework;
using RiftSurvivors.Gameplay;
using RiftSurvivors.World;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Static economy contracts. Chest only asks SpendGoldRequested(Cost); the director
    /// owns the paid-chest price curve, so this pins GameDirector's curves plus the
    /// shrine/altar constants instead of building scene objects.
    /// </summary>
    public class EconomyAndInteractablesTests
    {
        [Test]
        public void ChestThresholdGrowsEveryChest()
        {
            Assert.AreEqual(50, GameDirector.ChestThreshold(0));
            Assert.AreEqual(75, GameDirector.ChestThreshold(1));
            Assert.AreEqual(100, GameDirector.ChestThreshold(2));
            Assert.AreEqual(125, GameDirector.ChestThreshold(3));
        }

        [Test]
        public void ChestCostEscalatesOnTheDirector()
        {
            int[] expected = { 30, 50, 80, 130, 210 };
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], GameDirector.ChestCost(i), "chest " + i);

            for (int i = 1; i <= 10; i++)
                Assert.Greater(GameDirector.ChestCost(i), GameDirector.ChestCost(i - 1), "chest " + i);
        }

        [Test]
        public void ChestCostClampsNegativeIndicesToTheFloor()
        {
            Assert.AreEqual(30, GameDirector.ChestCost(0));
            Assert.AreEqual(30, GameDirector.ChestCost(-5));
        }

        [Test]
        public void GreedShrinePaysGoldAndScalesByStage()
        {
            Assert.GreaterOrEqual(GreedShrine.GoldReward, 1);
            Assert.AreEqual(12, GreedShrine.GoldReward);
            Assert.AreEqual(12, GreedShrine.SilverReward);
            Assert.AreEqual(6, GreedShrine.GoldPerStage);
            Assert.AreEqual(0.05f, GreedShrine.DifficultyStep, 0.0001f);
        }

        [Test]
        public void BossCurseCounterResetsToZero()
        {
            BossCurseAltar.ResetPendingCopies();
            Assert.AreEqual(0, BossCurseAltar.PendingBossCopies);
        }

        [Test]
        public void BossCurseCounterConsumeIsSafeWhenEmpty()
        {
            // PendingBossCopies increments in BossCurseAltar.Tick (needs a live player and the
            // interact key), so EditMode can only pin the public static drain/reset API.
            BossCurseAltar.ResetPendingCopies();
            Assert.AreEqual(0, BossCurseAltar.ConsumePendingCopies());
            Assert.AreEqual(0, BossCurseAltar.PendingBossCopies);
        }

        [Test]
        public void BossCurseChangedEventReportsTheCounter()
        {
            var seen = new List<int>();
            System.Action<int> handler = seen.Add;
            BossCurseAltar.BossCopiesChanged += handler;
            try
            {
                BossCurseAltar.ResetPendingCopies();
                BossCurseAltar.ConsumePendingCopies();
            }
            finally
            {
                BossCurseAltar.BossCopiesChanged -= handler;
                BossCurseAltar.ResetPendingCopies();
            }
            CollectionAssert.AreEqual(new[] { 0, 0 }, seen);
        }
    }
}
