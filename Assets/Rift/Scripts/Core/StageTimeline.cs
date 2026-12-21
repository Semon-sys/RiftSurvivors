using System;

namespace RiftSurvivors.Core
{
    /// <summary>Scripted beats inside one stage.</summary>
    public enum StageEvent
    {
        Miniboss1,
        Swarm1,
        Swarm2,
        Miniboss2,
        Overtime
    }

    /// <summary>Map objectives scheduled inside one stage.</summary>
    public enum ObjectiveEvent
    {
        JungleCamp,
        Drake,
        RiftPit
    }

    /// <summary>
    /// Pure clock for the stage script: each stage lasts ten minutes and fires a
    /// fixed event schedule. A run has <see cref="Tier"/> stages (1-3); the final
    /// stage ends in the boss victory. No Unity types are used, so this is
    /// directly unit-testable.
    /// </summary>
    public sealed class StageTimeline
    {
        public const float StageSeconds = 600f;

        static readonly StageEvent[] Schedule =
        {
            StageEvent.Miniboss1,
            StageEvent.Swarm1,
            StageEvent.Swarm2,
            StageEvent.Miniboss2,
            StageEvent.Overtime
        };

        static readonly float[] ScheduleTimes = { 180f, 240f, 420f, 480f, 600f };

        /// <summary>Map objective order inside one stage: camp, first drake, rift pit.</summary>
        static readonly ObjectiveEvent[] ObjectiveSchedule =
        {
            ObjectiveEvent.JungleCamp,
            ObjectiveEvent.Drake,
            ObjectiveEvent.RiftPit
        };

        static readonly float[] ObjectiveTimes = { 90f, 150f, 300f };

        float _clock;
        float _stageStart;
        int _next;
        int _nextObjective;
        int _objectivesSpawned;

        public StageTimeline(int tier)
        {
            Tier = Math.Max(1, Math.Min(3, tier));
        }

        /// <summary>How many stages this run has (1-3).</summary>
        public int Tier { get; }

        /// <summary>Zero-based index of the stage currently being played.</summary>
        public int StageIndex { get; private set; }

        /// <summary>Length of one stage in seconds.</summary>
        public float StageLength => StageSeconds;

        /// <summary>True once the overtime event of the current stage has fired.</summary>
        public bool IsOvertime { get; private set; }

        /// <summary>True on the last stage of the run, the one that ends in the boss victory.</summary>
        public bool IsFinalStage => StageIndex >= Tier - 1;

        /// <summary>Seconds played inside the current stage.</summary>
        public float StageElapsed => Math.Max(0f, _clock - _stageStart);

        /// <summary>Seconds until the next scheduled event (0 when none are left).</summary>
        public float TimeToNextEvent => _next < ScheduleTimes.Length
            ? Math.Max(0f, ScheduleTimes[_next] - StageElapsed)
            : 0f;

        /// <summary>Objectives fired so far in the current stage; NextStage resets it.</summary>
        public int ObjectivesSpawned => _objectivesSpawned;

        /// <summary>
        /// Feeds the run clock in and returns the next map objective once its
        /// time has been reached, exactly once each per stage: the jungle camp
        /// at 90s, the first drake at 150s and the rift pit at 300s. Null while
        /// nothing is due. Shares the stage clock with <see cref="Consume"/>.
        /// </summary>
        public ObjectiveEvent? ConsumeObjective(float elapsed)
        {
            if (float.IsNaN(elapsed) || float.IsInfinity(elapsed)) return null;
            if (elapsed > _clock) _clock = elapsed;
            if (_nextObjective >= ObjectiveSchedule.Length) return null;

            if (_clock - _stageStart < ObjectiveTimes[_nextObjective]) return null;

            ObjectiveEvent next = ObjectiveSchedule[_nextObjective];
            _nextObjective++;
            _objectivesSpawned++;
            return next;
        }

        /// <summary>
        /// Feeds the run clock in and returns the next scheduled event once its
        /// time has been reached, exactly once per event. Null while nothing is due.
        /// </summary>
        public StageEvent? Consume(float elapsed)
        {
            if (float.IsNaN(elapsed) || float.IsInfinity(elapsed)) return null;
            if (elapsed > _clock) _clock = elapsed;
            if (_next >= Schedule.Length) return null;

            if (_clock - _stageStart < ScheduleTimes[_next]) return null;

            StageEvent next = Schedule[_next];
            _next++;
            if (next == StageEvent.Overtime) IsOvertime = true;
            return next;
        }

        /// <summary>
        /// Advances to the next stage, restarting the event schedule at the last
        /// consumed time. No-op on the final stage.
        /// </summary>
        public void NextStage()
        {
            if (IsFinalStage) return;
            StageIndex++;
            _next = 0;
            _nextObjective = 0;
            _objectivesSpawned = 0;
            _stageStart = _clock;
            IsOvertime = false;
        }
    }
}
