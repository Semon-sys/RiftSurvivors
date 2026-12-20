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

        public float Elapsed { get; private set; }
        public int TotalSpawned { get; private set; }
        public int WardensSpawned { get; private set; }

        public int Wave => 1 + (int)(Elapsed / 25f);
        public float HpScale => 1f + Elapsed / 35f;
        public float SpeedScale => Mathf.Min(1.65f, 1f + Elapsed / 240f);
        public float SpawnInterval => Math.Max(0.14f, 0.85f - Elapsed * 0.012f);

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
        }
    }
}
