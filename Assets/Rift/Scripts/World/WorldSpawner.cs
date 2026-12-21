using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Deterministically scatters a stage's worth of interactables inside an
    /// arena rectangle (Rect.x/z are the world X/Z bounds). Every object is
    /// snapped onto <see cref="RiftSurvivors.Visuals.TerrainField"/> by its own
    /// Create method, and all randomness comes from <c>System.Random(seed)</c>.
    /// </summary>
    public static class WorldSpawner
    {
        public const float MinSpacing = 2.2f;
        public const float CenterClearRadius = 5f;

        public const int GreedShrines = 2;
        public const int BossCurseAltars = 1;
        public const int ItemStatues = 1;
        public const int DuplicatorStations = 2;
        public const int PaidChests = 30;
        public const int GoldChests = 2;
        public const int Pots = 20;
        public const int PowerupSlots = 8;

        // Cycle 4 world objectives, placed after the classic props so earlier
        // placements (and their RNG draws) stay identical for a given seed.
        public const int JungleCamps = 2;
        public const int ElementalDrakes = 1;
        public const int StealthBrushes = 4;
        public const int RiftPits = 1;

        public const float JungleCampSpacing = 6f;
        public const float DrakeSpacing = 8f;
        public const float StealthBrushSpacing = 3f;
        public const float RiftPitSpacing = 10f;

        /// <summary>Spawns every interactable for one stage and returns their root object.</summary>
        public static GameObject SpawnAll(Transform parent, Rect arena, int seed)
        {
            var root = new GameObject("WorldInteractables");
            if (parent != null) root.transform.SetParent(parent, false);

            var rng = new System.Random(seed);
            var placed = new List<Vector3>();

            int chargeShrines = rng.Next(12, 16);
            for (int i = 0; i < chargeShrines; i++)
            {
                bool golden = rng.NextDouble() < ChargeShrine.GoldenChance;
                ChargeShrine.Create(NextPoint(rng, arena, placed), root.transform, golden);
            }

            for (int i = 0; i < GreedShrines; i++)
                GreedShrine.Create(NextPoint(rng, arena, placed), root.transform);

            for (int i = 0; i < BossCurseAltars; i++)
                BossCurseAltar.Create(NextPoint(rng, arena, placed), root.transform);

            for (int i = 0; i < ItemStatues; i++)
                ItemStatue.Create(NextPoint(rng, arena, placed), root.transform);

            for (int i = 0; i < DuplicatorStations; i++)
                DuplicatorStation.Create(NextPoint(rng, arena, placed), root.transform);

            for (int i = 0; i < PaidChests; i++)
            {
                Vector3 point = NextPoint(rng, arena, placed);
                int cost = 8 + rng.Next(8);
                Chest.Create(point, root.transform, false, cost);
            }

            for (int i = 0; i < GoldChests; i++)
                Chest.Create(NextPoint(rng, arena, placed), root.transform, true);

            for (int i = 0; i < Pots; i++)
            {
                Vector3 point = NextPoint(rng, arena, placed);
                bool silver = rng.NextDouble() < 0.1;
                BreakablePot.Create(point, root.transform, silver);
            }

            BossPortal.Create(NextPoint(rng, arena, placed), root.transform);

            PowerupType[] powerups = ShuffledPowerups(rng);
            for (int i = 0; i < PowerupSlots; i++)
                PowerupPickup.Create(NextPoint(rng, arena, placed), root.transform, powerups[i % powerups.Length]);

            // Cycle 4 objectives: bigger footprints get wider spacing checks.
            for (int i = 0; i < JungleCamps; i++)
                JungleCamp.Create(NextPoint(rng, arena, placed, JungleCampSpacing), root.transform);

            for (int i = 0; i < ElementalDrakes; i++)
                ElementalDrake.Create(NextPoint(rng, arena, placed, DrakeSpacing), root.transform, (DrakeType)rng.Next(4));

            for (int i = 0; i < StealthBrushes; i++)
                StealthBrush.Create(NextPoint(rng, arena, placed, StealthBrushSpacing), root.transform);

            for (int i = 0; i < RiftPits; i++)
                RiftPit.Create(NextPoint(rng, arena, placed, RiftPitSpacing), root.transform);

            // Weather lives with the run world so it is torn down between runs.
            Sandstorm.Create(root.transform);

            return root;
        }

        static PowerupType[] ShuffledPowerups(System.Random rng)
        {
            var types = (PowerupType[])System.Enum.GetValues(typeof(PowerupType));
            for (int i = types.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (types[i], types[j]) = (types[j], types[i]);
            }
            return types;
        }

        /// <summary>
        /// Rejection-samples a point that keeps its distance from the arena
        /// centre and from everything already placed, falling back to the most
        /// isolated candidate when the arena is crowded.
        /// </summary>
        static Vector3 NextPoint(System.Random rng, Rect arena, List<Vector3> placed)
        {
            return NextPoint(rng, arena, placed, MinSpacing);
        }

        /// <summary>Same rejection sampling with a per-object minimum spacing.</summary>
        static Vector3 NextPoint(System.Random rng, Rect arena, List<Vector3> placed, float minSpacing)
        {
            minSpacing = Mathf.Max(0f, minSpacing);
            Vector3 center = new Vector3(arena.center.x, 0f, arena.center.y);
            Vector3 best = center;
            float bestDistance = -1f;

            for (int attempt = 0; attempt < 32; attempt++)
            {
                var point = new Vector3(
                    Mathf.Lerp(arena.xMin, arena.xMax, (float)rng.NextDouble()),
                    0f,
                    Mathf.Lerp(arena.yMin, arena.yMax, (float)rng.NextDouble()));

                if ((point - center).sqrMagnitude < CenterClearRadius * CenterClearRadius) continue;

                float nearest = float.MaxValue;
                for (int i = 0; i < placed.Count; i++)
                {
                    float distance = (placed[i] - point).sqrMagnitude;
                    if (distance < nearest) nearest = distance;
                }

                if (nearest >= minSpacing * minSpacing)
                {
                    placed.Add(point);
                    return point;
                }

                if (nearest > bestDistance)
                {
                    bestDistance = nearest;
                    best = point;
                }
            }

            placed.Add(best);
            return best;
        }
    }
}
