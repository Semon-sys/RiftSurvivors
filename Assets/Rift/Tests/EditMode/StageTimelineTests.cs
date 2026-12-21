using NUnit.Framework;
using RiftSurvivors.Core;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// The stage clock is pure logic: ten-minute stages, five scripted events at
    /// 180/240/420/480/600s, one to three stages per run.
    /// </summary>
    public class StageTimelineTests
    {
        static readonly float[] EventTimes = { 180f, 240f, 420f, 480f, 600f };

        static readonly StageEvent[] EventOrder =
        {
            StageEvent.Miniboss1, StageEvent.Swarm1, StageEvent.Swarm2,
            StageEvent.Miniboss2, StageEvent.Overtime
        };

        [Test]
        public void StageLengthIsTenMinutes()
        {
            Assert.AreEqual(600f, StageTimeline.StageSeconds, 0.0001f);
            for (int tier = 1; tier <= 3; tier++)
                Assert.AreEqual(600f, new StageTimeline(tier).StageLength, 0.0001f);
        }

        [Test]
        public void EventsFireOnceEachAtTheirScheduledTime()
        {
            var timeline = new StageTimeline(1);
            for (int i = 0; i < EventTimes.Length; i++)
            {
                Assert.IsNull(timeline.Consume(EventTimes[i] - 0.01f), EventOrder[i] + " fired early");
                Assert.AreEqual(EventOrder[i], timeline.Consume(EventTimes[i]));
                Assert.IsNull(timeline.Consume(EventTimes[i]), EventOrder[i] + " fired twice");
            }

            Assert.IsTrue(timeline.IsOvertime, "the 600s event is overtime");
            Assert.IsNull(timeline.Consume(1000f), "the schedule is exhausted after overtime");
        }

        [Test]
        public void TimeToNextEventCountsDownWithinTheStage()
        {
            var timeline = new StageTimeline(1);
            Assert.AreEqual(180f, timeline.TimeToNextEvent, 0.0001f);

            timeline.Consume(180f);
            Assert.AreEqual(60f, timeline.TimeToNextEvent, 0.0001f);

            for (int i = 0; i < 5; i++) timeline.Consume(600f);
            Assert.AreEqual(0f, timeline.TimeToNextEvent, 0.0001f);
        }

        [Test]
        public void ClockNeverRewinds()
        {
            var timeline = new StageTimeline(1);
            Assert.AreEqual(StageEvent.Miniboss1, timeline.Consume(300f), "catch-up fires the first due event");
            Assert.AreEqual(StageEvent.Swarm1, timeline.Consume(10f), "a smaller feed must not rewind the clock");
            Assert.IsNull(timeline.Consume(10f));
            Assert.AreEqual(300f, timeline.StageElapsed, 0.0001f);
        }

        [Test]
        public void NonFiniteTimeIsIgnored()
        {
            var timeline = new StageTimeline(1);
            Assert.IsNull(timeline.Consume(float.NaN));
            Assert.IsNull(timeline.Consume(float.PositiveInfinity));
            Assert.AreEqual(0f, timeline.StageElapsed, 0.0001f);
        }

        [Test]
        public void TierIsClampedToOneThroughThree()
        {
            Assert.AreEqual(1, new StageTimeline(0).Tier);
            Assert.AreEqual(1, new StageTimeline(1).Tier);
            Assert.AreEqual(2, new StageTimeline(2).Tier);
            Assert.AreEqual(3, new StageTimeline(3).Tier);
            Assert.AreEqual(3, new StageTimeline(99).Tier);
        }

        [Test]
        public void IsFinalStageMatchesTheTier()
        {
            for (int tier = 1; tier <= 3; tier++)
            {
                var timeline = new StageTimeline(tier);
                for (int stage = 0; stage < tier; stage++)
                {
                    Assert.AreEqual(stage == tier - 1, timeline.IsFinalStage, "tier " + tier + " stage " + stage);
                    if (stage < tier - 1) timeline.NextStage();
                }
                Assert.AreEqual(tier - 1, timeline.StageIndex);
            }
        }

        [Test]
        public void NextStageRestartsTheScheduleFromTheCurrentClock()
        {
            var timeline = new StageTimeline(2);
            Assert.AreEqual(StageEvent.Miniboss1, timeline.Consume(180f));
            timeline.NextStage();

            Assert.AreEqual(1, timeline.StageIndex);
            Assert.AreEqual(0f, timeline.StageElapsed, 0.0001f);
            Assert.AreEqual(180f, timeline.TimeToNextEvent, 0.0001f);
            Assert.IsFalse(timeline.IsOvertime);

            Assert.IsNull(timeline.Consume(359.99f));
            Assert.AreEqual(StageEvent.Miniboss1, timeline.Consume(360f));
        }

        [Test]
        public void NextStageIsANoOpOnTheFinalStage()
        {
            var lastStage = new StageTimeline(1);
            lastStage.Consume(100f);
            lastStage.NextStage();
            Assert.AreEqual(0, lastStage.StageIndex);
            Assert.AreEqual(100f, lastStage.StageElapsed, 0.0001f);

            var twoStages = new StageTimeline(2);
            twoStages.Consume(100f);
            twoStages.NextStage();
            Assert.AreEqual(1, twoStages.StageIndex);
            twoStages.NextStage();
            Assert.AreEqual(1, twoStages.StageIndex, "the final stage cannot advance again");
        }

        [Test]
        public void NextStageClearsOvertime()
        {
            var timeline = new StageTimeline(2);
            for (int i = 0; i < 5; i++) timeline.Consume(600f);
            Assert.IsTrue(timeline.IsOvertime);

            timeline.NextStage();
            Assert.IsFalse(timeline.IsOvertime);
        }
    }
}
