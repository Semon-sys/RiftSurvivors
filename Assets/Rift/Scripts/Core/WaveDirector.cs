using System;
using UnityEngine;
using Random = System.Random;

namespace RiftSurvivors.Core
{
    public enum EnemyKind
    {
        Chaser,
        Swarm,
        Brute,
        Warden,
        Golem
    }

    /// <summary>
    /// Decides what spawns and when. Pure logic with injectable RNG, tuned for the
    /// Megabonk-style ten-minute arc: a breathable opening minute (2.0s -> 1.45s,
    /// one chaser at a time, 0.80x speed), a steady mid-run ramp (runners 1:15,
    /// elites 1:45, brutes 2:15) and a frantic late swarm (0.38s at 7:00 down to a
    /// 0.14s overtime floor).
    /// </summary>
    public sealed class WaveDirector
    {
        // Kind unlocks, in seconds into the run.
        const float SwarmUnlock = 75f;   // runners
        const float EliteUnlock = 105f;  // elites start rolling here
        const float BruteUnlock = 135f;

        float _spawnTimer;
        float _nextWarden = 30f;
        float _nextBoss = 60f;
        float _stageScale = 1f;

        public float Elapsed { get; private set; }
        public int TotalSpawned { get; private set; }
        public int WardensSpawned { get; private set; }

        /// <summary>Current stage pressure index (0 = opening stage).</summary>
        public int StageIndex { get; private set; }

        /// <summary>True while the stage is in its overtime window.</summary>
        public bool IsOvertime { get; private set; }

        public int Wave => 1 + (int)(Elapsed / 25f);

        /// <summary>HP multiplier: steady early, accelerating after 180s, times the stage multiplier.</summary>
        public float HpScale => BaseHpScale(Elapsed) * _stageScale;

        /// <summary>Enemy speed multiplier: 0.80 at the start, 1.0 by 150s, hard-capped at 1.55 from 540s.</summary>
        public float SpeedScale => Mathf.Min(1.55f, BaseSpeedScale(Elapsed) * _stageScale);

        /// <summary>Seconds between spawn ticks: 2.0 at the start down to a 0.14 overtime floor, divided by the stage multiplier.</summary>
        public float SpawnInterval => BaseSpawnInterval(Elapsed) / _stageScale;

        /// <summary>Chance a spawned enemy is upgraded to an elite: 0 until 105s, then 4% ramping to 12% at 600s.</summary>
        public float EliteChance => Elapsed < EliteUnlock
            ? 0f
            : Mathf.Lerp(0.04f, 0.12f, Mathf.InverseLerp(EliteUnlock, 600f, Elapsed));

        static float BaseSpawnInterval(float t)
        {
            if (t < 60f) return Mathf.Lerp(2.0f, 1.45f, t / 60f);
            if (t < 180f) return Mathf.Lerp(1.45f, 0.85f, (t - 60f) / 120f);
            if (t < 420f) return Mathf.Lerp(0.85f, 0.38f, (t - 180f) / 240f);
            if (t < 600f) return Mathf.Lerp(0.38f, 0.18f, (t - 420f) / 180f);
            return 0.14f;
        }

        static float BaseSpeedScale(float t)
        {
            if (t <= 150f) return Mathf.Lerp(0.80f, 1.0f, t / 150f);
            return Mathf.Lerp(1.0f, 1.55f, (t - 150f) / 390f);
        }

        static float BaseHpScale(float t)
        {
            if (t <= 180f) return 1f + t / 90f;
            return 3f + (t - 180f) / 40f;
        }

        /// <summary>
        /// Applies the stage multiplier (1.0 / 1.15 / 1.3 for stages 1 / 2 / 3) to
        /// the HP, speed and spawn curves, and records the overtime flag.
        /// </summary>
        public void ApplyStagePressure(int stageIndex, bool overtime)
        {
            StageIndex = Math.Max(0, stageIndex);
            IsOvertime = overtime;
            _stageScale = 1f + 0.15f * StageIndex;
        }

        /// <summary>
        /// Enemies spawned per spawn tick; grows as the run goes on and never
        /// steps backwards: 1 in the opening minute, 2 by 3:00, 4 by 7:00 and
        /// 5 in overtime. (The 7:00 window ramps 4 -> 5 rather than restarting
        /// at 3, so the Swarm #2 beat never dips the spawn rate.)
        /// </summary>
        public int BurstSize
        {
            get
            {
                float t = Elapsed;
                if (t < 60f) return 1;
                if (t < 180f) return Mathf.RoundToInt(Mathf.Lerp(1f, 2f, (t - 60f) / 120f));
                if (t < 420f) return Mathf.RoundToInt(Mathf.Lerp(2f, 4f, (t - 180f) / 240f));
                if (t < 600f) return Mathf.RoundToInt(Mathf.Lerp(4f, 5f, (t - 420f) / 180f));
                return 5;
            }
        }

        /// <summary>Advances time and invokes <paramref name="spawn"/> for every enemy due this tick. Returns how many spawned.</summary>
        public int Tick(float dt, Random rng, Action<EnemyKind> spawn)
        {
            Elapsed += dt;
            int count = 0;
            _spawnTimer -= dt;
            while (_spawnTimer <= 0f)
            {
                _spawnTimer += SpawnInterval;
                int burst = BurstSize;
                for (int i = 0; i < burst; i++)
                {
                    spawn?.Invoke(PickKind(rng));
                    TotalSpawned++;
                    count++;
                }
            }
            return count;
        }

        /// <summary>True once per warden milestone (every 30s).</summary>
        public bool ConsumeWarden()
        {
            if (Elapsed < _nextWarden) return false;
            _nextWarden += 30f;
            WardensSpawned++;
            return true;
        }

        /// <summary>True once per boss milestone (every 60s).</summary>
        public bool ConsumeBoss()
        {
            if (Elapsed < _nextBoss) return false;
            _nextBoss += 60f;
            return true;
        }

        public EnemyKind PickKind(Random rng)
        {
            int chaser = 10;
            int swarm = Elapsed >= SwarmUnlock ? 8 : 0;
            int brute = Elapsed >= BruteUnlock ? 4 : 0;
            int total = chaser + swarm + brute;
            int roll = rng.Next(total);
            if (roll < chaser) return EnemyKind.Chaser;
            roll -= chaser;
            if (roll < swarm) return EnemyKind.Swarm;
            return EnemyKind.Brute;
        }

        public void Reset()
        {
            Elapsed = 0f;
            _spawnTimer = 0f;
            _nextWarden = 30f;
            _nextBoss = 60f;
            TotalSpawned = 0;
            WardensSpawned = 0;
            StageIndex = 0;
            IsOvertime = false;
            _stageScale = 1f;
        }
    }
}
