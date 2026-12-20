using System.Collections.Generic;

namespace RiftSurvivors.Systems
{
    public enum QuestMetric
    {
        Kills,
        Level,
        SurviveSeconds,
        Wave
    }

    public sealed class QuestDefinition
    {
        public QuestDefinition(string id, string name, QuestMetric metric, int target, int silverReward)
        {
            Id = id;
            Name = name;
            Metric = metric;
            Target = target;
            SilverReward = silverReward;
        }

        public string Id { get; }
        public string Name { get; }
        public QuestMetric Metric { get; }
        public int Target { get; }
        public int SilverReward { get; }
    }

    public static class QuestDatabase
    {
        public static readonly List<QuestDefinition> All = new List<QuestDefinition>
        {
            new QuestDefinition("kill_50", "Kill 50 enemies", QuestMetric.Kills, 50, 10),
            new QuestDefinition("level_5", "Reach level 5", QuestMetric.Level, 5, 10),
            new QuestDefinition("survive_120", "Survive 2 minutes", QuestMetric.SurviveSeconds, 120, 15),
            new QuestDefinition("wave_5", "Reach wave 5", QuestMetric.Wave, 5, 15),
            new QuestDefinition("kill_250", "Kill 250 enemies", QuestMetric.Kills, 250, 25),
            new QuestDefinition("level_10", "Reach level 10", QuestMetric.Level, 10, 30)
        };
    }

    /// <summary>Evaluates quests against run stats. Pure logic, unit-testable.</summary>
    public static class QuestSystem
    {
        public static int Progress(QuestDefinition quest, int kills, int level, float time, int wave)
        {
            return quest.Metric switch
            {
                QuestMetric.Kills => kills,
                QuestMetric.Level => level,
                QuestMetric.SurviveSeconds => (int)time,
                QuestMetric.Wave => wave,
                _ => 0
            };
        }

        /// <summary>Marks newly completed quests in meta and returns them (silver is granted by the caller).</summary>
        public static List<QuestDefinition> Evaluate(MetaProgression meta, int kills, int level, float time, int wave)
        {
            var completed = new List<QuestDefinition>();
            foreach (QuestDefinition quest in QuestDatabase.All)
            {
                if (meta.IsQuestComplete(quest.Id)) continue;
                if (Progress(quest, kills, level, time, wave) < quest.Target) continue;
                if (meta.CompleteQuest(quest.Id)) completed.Add(quest);
            }
            return completed;
        }
    }
}
