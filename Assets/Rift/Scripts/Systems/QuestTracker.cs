using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Systems
{
    /// <summary>Event keys fed by the QuestTracker hooks and stored on <see cref="QuestEntry.EventKey"/>.</summary>
    public static class QuestEvents
    {
        public const string EnemyKilled = "enemy_killed";
        public const string ShrineCharged = "shrine_charged";
        public const string ChestOpened = "chest_opened";
        public const string LevelReached = "level_reached";
        public const string BossCurseActivated = "boss_curse_activated";
        public const string StageCleared = "stage_cleared";
        public const string OvertimeSeconds = "overtime_seconds";
    }

    /// <summary>One quest in <see cref="QuestCatalog"/>: what to do, what it pays and what it unlocks.</summary>
    public sealed class QuestEntry
    {
        public QuestEntry(string id, string name, QuestMetric metric, int target, int silverReward, string unlockId)
            : this(id, name, metric, target, silverReward, unlockId, "")
        {
        }

        /// <summary>Event-backed quest: progress comes from a QuestTracker hook instead of a QuestMetric.</summary>
        public QuestEntry(string id, string name, string eventKey, int target, int silverReward, string unlockId)
            : this(id, name, QuestMetric.Wave, target, silverReward, unlockId, eventKey)
        {
        }

        QuestEntry(string id, string name, QuestMetric metric, int target, int silverReward, string unlockId,
            string eventKey)
        {
            Id = id;
            Name = name;
            Metric = metric;
            Target = target < 1 ? 1 : target;
            SilverReward = silverReward;
            UnlockId = unlockId ?? "";
            EventKey = eventKey ?? "";
        }

        public string Id { get; }
        public string Name { get; }
        public QuestMetric Metric { get; }
        public int Target { get; }
        public int SilverReward { get; }
        /// <summary>Character id unlocked when this quest completes (empty for none).</summary>
        public string UnlockId { get; }
        /// <summary>QuestTracker hook that feeds this quest (empty for metric-driven quests).</summary>
        public string EventKey { get; }

        public QuestDefinition ToDefinition() => new QuestDefinition(Id, Name, Metric, Target, SilverReward);
    }

    /// <summary>
    /// The quest board used by <see cref="QuestTracker"/>. Kept separate from QuestDatabase so the
    /// old system keeps its own six quests and both can share one meta save.
    /// </summary>
    public static class QuestCatalog
    {
        public static readonly List<QuestEntry> All = new List<QuestEntry>
        {
            // Kills
            new QuestEntry("first_blood", "Get your first kill", QuestMetric.Kills, 1, 5, ""),
            new QuestEntry("slay_25", "Kill 25 enemies", QuestMetric.Kills, 25, 5, ""),
            new QuestEntry("slay_100", "Kill 100 enemies", QuestMetric.Kills, 100, 10, "cleric"),
            new QuestEntry("slay_300", "Kill 300 enemies", QuestMetric.Kills, 300, 15, ""),
            new QuestEntry("slay_750", "Kill 750 enemies", QuestMetric.Kills, 750, 25, ""),
            new QuestEntry("slay_1500", "Kill 1500 enemies", QuestMetric.Kills, 1500, 40, ""),
            new QuestEntry("slay_3000", "Kill 3000 enemies", QuestMetric.Kills, 3000, 60, ""),

            // Levels
            new QuestEntry("reach_5", "Reach level 5", QuestMetric.Level, 5, 5, ""),
            new QuestEntry("reach_10", "Reach level 10", QuestMetric.Level, 10, 10, ""),
            new QuestEntry("reach_15", "Reach level 15", QuestMetric.Level, 15, 15, "ninja"),
            new QuestEntry("reach_25", "Reach level 25", QuestMetric.Level, 25, 25, ""),
            new QuestEntry("reach_40", "Reach level 40", QuestMetric.Level, 40, 40, ""),

            // Survival time
            new QuestEntry("survive_60", "Survive 1 minute", QuestMetric.SurviveSeconds, 60, 5, ""),
            new QuestEntry("survive_180", "Survive 3 minutes", QuestMetric.SurviveSeconds, 180, 10, ""),
            new QuestEntry("survive_300", "Survive 5 minutes", QuestMetric.SurviveSeconds, 300, 15, ""),
            new QuestEntry("survive_600", "Survive 10 minutes", QuestMetric.SurviveSeconds, 600, 25, "gunslinger"),
            new QuestEntry("survive_1200", "Survive 20 minutes", QuestMetric.SurviveSeconds, 1200, 50, ""),

            // Waves
            new QuestEntry("wave_3", "Reach wave 3", QuestMetric.Wave, 3, 5, ""),
            new QuestEntry("wave_10", "Reach wave 10", QuestMetric.Wave, 10, 15, "druid"),
            new QuestEntry("wave_25", "Reach wave 25", QuestMetric.Wave, 25, 40, ""),

            // Pass 2 event quests, fed by the QuestTracker hooks (EventKey instead of QuestMetric).
            new QuestEntry("shrine_1", "Charge a shrine", QuestEvents.ShrineCharged, 1, 5, ""),
            new QuestEntry("shrine_10", "Charge 10 shrines", QuestEvents.ShrineCharged, 10, 15, ""),
            new QuestEntry("chest_1", "Open a chest", QuestEvents.ChestOpened, 1, 5, ""),
            new QuestEntry("chest_10", "Open 10 chests", QuestEvents.ChestOpened, 10, 15, ""),
            new QuestEntry("curse_1", "Activate a boss curse", QuestEvents.BossCurseActivated, 1, 10, ""),
            new QuestEntry("curse_5", "Activate 5 boss curses", QuestEvents.BossCurseActivated, 5, 25, ""),
            new QuestEntry("stage_2", "Clear stage 2", QuestEvents.StageCleared, 2, 10, ""),
            new QuestEntry("stage_5", "Clear stage 5", QuestEvents.StageCleared, 5, 30, ""),
            new QuestEntry("overtime_60", "Survive a minute of overtime", QuestEvents.OvertimeSeconds, 60, 10, ""),
            new QuestEntry("overtime_300", "Survive 5 minutes of overtime", QuestEvents.OvertimeSeconds, 300, 30, "")
        };

        public static QuestEntry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Id == id) return All[i];
            }
            return null;
        }

        public static int TargetOf(string id)
        {
            QuestEntry entry = Find(id);
            return entry != null ? entry.Target : 0;
        }
    }

    /// <summary>
    /// Tracks <see cref="QuestCatalog"/> progress into a <see cref="MetaProgression"/>.
    /// Report() is incremental (pass how much happened since the last call), marks quests
    /// complete as they cross their target, and queues them for DrainCompleted().
    /// </summary>
    public sealed class QuestTracker
    {
        MetaProgression _meta;
        readonly Dictionary<string, int> _progress = new Dictionary<string, int>();
        readonly List<QuestDefinition> _pending = new List<QuestDefinition>();
        int _lastLevel;
        int _lastStage;
        float _overtimeCarry;

        QuestTracker()
        {
        }

        /// <summary>Rebuilds tracker state from the meta save (legacy CompletedQuests count as done).</summary>
        public static QuestTracker Load(MetaProgression meta)
        {
            var tracker = new QuestTracker { _meta = meta };
            if (meta == null) return tracker;

            for (int i = 0; i < QuestCatalog.All.Count; i++)
            {
                QuestEntry quest = QuestCatalog.All[i];
                int progress = meta.GetProgress(quest.Id);
                if (meta.IsQuestComplete(quest.Id) && progress < quest.Target) progress = quest.Target;
                tracker._progress[quest.Id] = Mathf.Clamp(progress, 0, quest.Target);
            }
            // Hooks report deltas: start them at the best stored value so a new run never double counts.
            tracker._lastLevel = tracker.HighestProgress(QuestMetric.Level, null);
            tracker._lastStage = tracker.HighestProgress(QuestMetric.Wave, QuestEvents.StageCleared);
            return tracker;
        }

        int HighestProgress(QuestMetric metric, string eventKey)
        {
            int highest = 0;
            for (int i = 0; i < QuestCatalog.All.Count; i++)
            {
                QuestEntry quest = QuestCatalog.All[i];
                if (quest.Metric != metric) continue;
                if (eventKey == null ? !string.IsNullOrEmpty(quest.EventKey) : quest.EventKey != eventKey) continue;
                if (_progress.TryGetValue(quest.Id, out int value) && value > highest) highest = value;
            }
            return highest;
        }

        /// <summary>Adds <paramref name="amount"/> to every quest that watches <paramref name="metric"/>.</summary>
        public void Report(QuestMetric metric, int amount)
        {
            if (amount <= 0) return;
            for (int i = 0; i < QuestCatalog.All.Count; i++)
            {
                QuestEntry quest = QuestCatalog.All[i];
                if (quest.Metric != metric) continue;
                if (!string.IsNullOrEmpty(quest.EventKey)) continue; // event quests are fed by their hook
                Advance(quest, amount);
            }
        }

        /// <summary>Adds <paramref name="amount"/> to every quest backed by <paramref name="eventKey"/>.</summary>
        public void ReportEvent(string eventKey, int amount)
        {
            if (string.IsNullOrEmpty(eventKey) || amount <= 0) return;
            for (int i = 0; i < QuestCatalog.All.Count; i++)
            {
                QuestEntry quest = QuestCatalog.All[i];
                if (quest.EventKey != eventKey) continue;
                Advance(quest, amount);
            }
        }

        void Advance(QuestEntry quest, int amount)
        {
            if (_meta != null && _meta.IsQuestComplete(quest.Id)) return;

            _progress.TryGetValue(quest.Id, out int current);
            int next = Mathf.Min(quest.Target, current + amount);
            if (next == current) return;

            _progress[quest.Id] = next;
            _meta?.SetProgress(quest.Id, next);
            if (next >= quest.Target) Complete(quest);
        }

        // ------------------------------------------------------------ hooks

        /// <summary>One enemy died: feeds every kill quest.</summary>
        public void OnEnemyKilled() => Report(QuestMetric.Kills, 1);

        /// <summary>A charge shrine finished: feeds shrine quests.</summary>
        public void OnShrineCharged() => ReportEvent(QuestEvents.ShrineCharged, 1);

        /// <summary>A chest was opened: feeds chest quests.</summary>
        public void OnChestOpened() => ReportEvent(QuestEvents.ChestOpened, 1);

        /// <summary>Player reached <paramref name="level"/>: feeds level quests with the delta since the last call.</summary>
        public void OnLevelReached(int level)
        {
            if (level <= _lastLevel) return;
            int delta = level - _lastLevel;
            _lastLevel = level;
            Report(QuestMetric.Level, delta);
        }

        /// <summary>A boss curse altar was activated: feeds boss-curse quests.</summary>
        public void OnBossCurseActivated() => ReportEvent(QuestEvents.BossCurseActivated, 1);

        /// <summary>Stage <paramref name="stage"/> was cleared: feeds stage quests with the delta since the last call.</summary>
        public void OnStageCleared(int stage)
        {
            if (stage <= _lastStage) return;
            int delta = stage - _lastStage;
            _lastStage = stage;
            ReportEvent(QuestEvents.StageCleared, delta);
        }

        /// <summary>Adds overtime seconds: whole seconds feed overtime quests, the fraction is carried.</summary>
        public void OnOvertimeSeconds(float seconds)
        {
            if (seconds <= 0f) return;
            _overtimeCarry += seconds;
            int whole = Mathf.FloorToInt(_overtimeCarry);
            if (whole <= 0) return;
            _overtimeCarry -= whole;
            ReportEvent(QuestEvents.OvertimeSeconds, whole);
        }

        void Complete(QuestEntry quest)
        {
            if (_meta == null || !_meta.CompleteQuest(quest.Id)) return;
            if (!string.IsNullOrEmpty(quest.UnlockId)) _meta.Unlock(quest.UnlockId);
            _pending.Add(quest.ToDefinition());
        }

        /// <summary>Returns the quests completed since the last drain (the caller grants their silver).</summary>
        public List<QuestDefinition> DrainCompleted()
        {
            var drained = new List<QuestDefinition>(_pending);
            _pending.Clear();
            return drained;
        }

        /// <summary>Writes tracked progress into the meta. Does not touch the save file - call meta.Save() after.</summary>
        public void Save(MetaProgression meta)
        {
            MetaProgression target = meta ?? _meta;
            if (target == null) return;
            foreach (KeyValuePair<string, int> pair in _progress) target.SetProgress(pair.Key, pair.Value);
        }

        /// <summary>Current tracked progress for one quest (0 when unknown).</summary>
        public int ProgressOf(string questId)
        {
            if (string.IsNullOrEmpty(questId)) return 0;
            return _progress.TryGetValue(questId, out int value) ? value : 0;
        }
    }
}
