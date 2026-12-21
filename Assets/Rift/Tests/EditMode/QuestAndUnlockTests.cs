using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RiftSurvivors.Systems;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    /// <summary>Quest-board hooks feeding MetaProgression, plus meta persistence.</summary>
    public class QuestAndUnlockTests
    {
        /// <summary>Prefix for temporary meta files so tests never touch the real save.</summary>
        const string TestSavePrefix = "rift_meta_test_";

        [Test]
        public void KillProgressAccumulatesAcrossTwoRuns()
        {
            var meta = new MetaProgression(new MetaData());

            QuestTracker firstRun = QuestTracker.Load(meta);
            for (int i = 0; i < 10; i++) firstRun.OnEnemyKilled();
            firstRun.Save(meta);
            Assert.AreEqual(10, firstRun.ProgressOf("slay_25"));

            // Second run: a fresh tracker must reload the stored progress, not restart at zero.
            QuestTracker secondRun = QuestTracker.Load(meta);
            for (int i = 0; i < 10; i++) secondRun.OnEnemyKilled();
            secondRun.Save(meta);

            Assert.AreEqual(20, secondRun.ProgressOf("slay_25"));
            Assert.AreEqual(20, meta.GetProgress("slay_25"));
            Assert.AreEqual(1, secondRun.ProgressOf("first_blood"), "completed quests stay capped at their target");
        }

        [Test]
        public void CompletingAQuestQueuesItsRewardOnce()
        {
            var meta = new MetaProgression(new MetaData());
            QuestTracker tracker = QuestTracker.Load(meta);

            tracker.Report(QuestMetric.Kills, 100);
            List<QuestDefinition> completed = tracker.DrainCompleted();

            Assert.IsTrue(completed.Exists(q => q.Id == "slay_100"));
            Assert.AreEqual(0, meta.Data.Silver, "the tracker only queues; the caller pays");
            Assert.AreEqual(0, tracker.DrainCompleted().Count, "draining clears the queue");

            meta.ApplyQuestReward(QuestCatalog.Find("slay_100"));
            Assert.AreEqual(10, meta.Data.Silver);
            Assert.IsTrue(meta.IsUnlocked("cleric"));
            Assert.IsTrue(meta.Data.UnlockedCharacters.Contains("cleric"));
        }

        [Test]
        public void EventQuestsOnlyAdvanceFromTheirHook()
        {
            var meta = new MetaProgression(new MetaData());
            QuestTracker tracker = QuestTracker.Load(meta);

            tracker.Report(QuestMetric.Kills, 5);
            Assert.AreEqual(0, tracker.ProgressOf("shrine_1"), "kill reports must not feed shrine quests");

            tracker.OnShrineCharged();
            Assert.AreEqual(1, tracker.ProgressOf("shrine_1"));

            tracker.OnChestOpened();
            Assert.AreEqual(1, tracker.ProgressOf("chest_1"));

            tracker.OnBossCurseActivated();
            Assert.AreEqual(1, tracker.ProgressOf("curse_1"));
        }

        [Test]
        public void LevelAndStageHooksUseDeltas()
        {
            var meta = new MetaProgression(new MetaData());
            QuestTracker tracker = QuestTracker.Load(meta);

            tracker.OnLevelReached(5);
            tracker.OnLevelReached(5); // repeated feed must not double count
            Assert.AreEqual(5, tracker.ProgressOf("reach_10"));

            tracker.OnLevelReached(7);
            Assert.AreEqual(7, tracker.ProgressOf("reach_10"));

            tracker.OnStageCleared(2);
            tracker.OnStageCleared(2);
            Assert.AreEqual(2, tracker.ProgressOf("stage_2"));
        }

        [Test]
        public void OvertimeSecondsCarryFractions()
        {
            var meta = new MetaProgression(new MetaData());
            QuestTracker tracker = QuestTracker.Load(meta);

            tracker.OnOvertimeSeconds(0.6f);
            Assert.AreEqual(0, tracker.ProgressOf("overtime_60"));

            tracker.OnOvertimeSeconds(0.6f); // 1.2 -> one whole second
            Assert.AreEqual(1, tracker.ProgressOf("overtime_60"));

            tracker.OnOvertimeSeconds(2.5f); // 2.7 -> two more
            Assert.AreEqual(3, tracker.ProgressOf("overtime_60"));
        }

        [Test]
        public void MetaSavePathLivesUnderPersistentData()
        {
            Assert.AreEqual(Path.Combine(Application.persistentDataPath, MetaProgression.FileName),
                MetaProgression.SavePath);
            StringAssert.EndsWith("rift_meta.json", MetaProgression.SavePath);
        }

        [Test]
        public void MetaDataRoundTripsThroughATemporaryFile()
        {
            // SavePath is fixed, so a real Save()/Load() would touch the player's save.
            // This round-trips the exact same JsonUtility payload through a temporary file instead.
            string path = Path.Combine(Application.persistentDataPath,
                TestSavePrefix + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var meta = new MetaProgression(new MetaData { Silver = 123, TomeMight = 2 });
                meta.Unlock("cleric");
                meta.Unlock("void_orb");
                meta.CompleteQuest("slay_100");
                meta.SetProgress("slay_25", 7);

                File.WriteAllText(path, JsonUtility.ToJson(meta.Data, true));
                Assert.IsTrue(File.Exists(path));

                MetaData loaded = JsonUtility.FromJson<MetaData>(File.ReadAllText(path));
                var restored = new MetaProgression(loaded);

                Assert.AreEqual(123, restored.Data.Silver);
                Assert.AreEqual(2, restored.Data.TomeMight);
                Assert.IsTrue(restored.IsUnlocked("cleric"));
                Assert.IsTrue(restored.IsUnlocked("void_orb"));
                Assert.IsTrue(restored.IsQuestComplete("slay_100"));
                Assert.AreEqual(7, restored.GetProgress("slay_25"));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void LegacyCompletedQuestReadsAsAtLeastItsTarget()
        {
            var meta = new MetaProgression(new MetaData());
            meta.CompleteQuest("kill_50"); // legacy save: no QuestProgressList entry
            Assert.GreaterOrEqual(meta.GetProgress("kill_50"), 50);
        }
    }
}
