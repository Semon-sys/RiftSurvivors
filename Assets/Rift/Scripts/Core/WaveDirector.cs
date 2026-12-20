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

    /// <summary>Decides what spawns and when. Pure logic with injectable RNG.</summary>
    public sealed class WaveDirector
    {
        float _spawnTimer;
        float _nextWarden = 30f;
        float _nextBoss = 60f;
        float _stageScale = 1f;
        float _spawnScale = 1f;

        public float Elapsed { get; private set; }
        public int TotalSpawned { get; private set; }
        public int WardensSpawned { get; private set; }

        /// <summary>Current stage pressure index (0 = opening stage).</summary>
        public int StageIndex { get; private set; }

        /// <summary>True while the stage is in its overtime window.</summary>
        public bool IsOvertime { get; private set; }

        public int Wave => 1 + (int)(Elapsed / 25f);
        public float HpScale => (1f + Elapsed / 35f) * _stageScale;
        public float SpeedScale => Mathf.Min(1.65f, 1f + Elapsed / 240f) * _stageScale;
        public float SpawnInterval => Math.Max(0.14f, 0.85f - Elapsed * 0.012f) / _spawnScale;

        /// <summary>
        /// Applies late-stage pressure on top of the time curves: +15% HP and
        /// speed per stage index and +50% spawn rate during overtime. Calling it
        /// with (0, false) restores the original formulas exactly.
        /// </summary>
        public void ApplyStagePressure(int stageIndex, bool overtime)
        {
            StageIndex = Math.Max(0, stageIndex);
            IsOvertime = overtime;
            _stageScale = 1f + 0.15f * StageIndex;
            _spawnScale = overtime ? 1.5f : 1f;
        }

        /// <summary>Enemies spawned per spawn tick; grows as the run goes on.</summary>
        public int BurstSize => 1 + (int)(Elapsed / 75f);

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
            int swarm = Elapsed >= 8f ? 8 : 0;
            int brute = Elapsed >= 30f ? 4 : 0;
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
            _spawnScale = 1f;
        }
    }
}
