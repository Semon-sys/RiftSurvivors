using System.Collections.Generic;
using RiftSurvivors.Core;
using RiftSurvivors.Visuals;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Deterministically places a stage's worth of interactables. Positions come from
    /// the current <see cref="GenerativeMapBuilder"/>'s POI clearings (spawn, boss
    /// portal, drake pit, rift pit, jungle camps, charge shrine pads) instead of a
    /// blind rectangle sample; smaller props orbit those anchors. Every object is
    /// snapped onto <see cref="TerrainField"/> by its own Create method, and all
    /// randomness comes from <c>System.Random(seed)</c>.
    /// </summary>
    public static class WorldSpawner
    {
        public const float MinSpacing = 2.2f;
        public const float CenterClearRadius = 5f;

        public const int GreedShrines = 2;
        public const int BossCurseAltars = 1;
        public const int ItemStatues = 1;
        public const int DuplicatorStations = 2;
        public const int PaidChests = 20;
        public const int GoldChests = 2;
        public const int PotClusters = 18;
        public const int PowerupSlots = 8;

        /// <summary>Spawns every interactable for one stage and returns their root object.</summary>
        public static GameObject SpawnAll(Transform parent, Rect arena, int seed)
        {
            var root = new GameObject("WorldInteractables");
            if (parent != null) root.transform.SetParent(parent, false);

            // A run seed regenerates the whole map; the visible terrain follows it.
            TerrainField.Rebuild(seed);
            TerrainBuilder terrain = UnityEngine.Object.FindAnyObjectByType<TerrainBuilder>();
            if (terrain != null) terrain.RebuildFromField();

            var rng = new System.Random(seed);
            var placed = new List<Vector3>();
            IReadOnlyList<PoiPlacement> pois = TerrainField.Current.Pois;
            var chargePads = new List<PoiPlacement>();
            for (int i = 0; i < pois.Count; i++)
                if (pois[i].Name.StartsWith("ShrinePad")) chargePads.Add(pois[i]);

            // -- charge shrines: one per carved pad, the rest orbiting the pad ring.
            int chargeShrines = rng.Next(8, 11);
            for (int i = 0; i < chargeShrines; i++)
            {
                bool golden = rng.NextDouble() < ChargeShrine.GoldenChance;
                Vector3 point;
                if (i < chargePads.Count)
                {
                    point = Ground(chargePads[i].Position);
                    placed.Add(point);
                }
                else if (chargePads.Count > 0)
                {
                    PoiPlacement pad = chargePads[i % chargePads.Count];
                    point = AroundPoi(rng, pad, pad.Radius + 1.5f, pad.Radius + 4.5f, placed, MinSpacing);
                }
                else
                {
                    point = NextPoint(rng, arena, placed);
                }
                ChargeShrine.Create(point, root.transform, golden);
            }

            for (int i = 0; i < GreedShrines; i++)
            {
                PoiPlacement anchor = pois[(i * 5 + 2) % pois.Count];
                GreedShrine.Create(AroundPoi(rng, anchor, 4f, 7f, placed, MinSpacing), root.transform);
            }

            for (int i = 0; i < BossCurseAltars; i++)
                BossCurseAltar.Create(AroundPoi(rng, Poi(pois, "BossPortal"), 5f, 8f, placed, MinSpacing), root.transform);

            for (int i = 0; i < ItemStatues; i++)
                ItemStatue.Create(AroundPoi(rng, Poi(pois, "Spawn"), 13f, 16f, placed, MinSpacing), root.transform);

            for (int i = 0; i < DuplicatorStations; i++)
            {
                PoiPlacement anchor = pois[(i * 7 + 3) % pois.Count];
                DuplicatorStation.Create(AroundPoi(rng, anchor, 3f, 5f, placed, MinSpacing), root.transform);
            }

            for (int i = 0; i < PaidChests; i++)
            {
                PoiPlacement anchor = pois[i % pois.Count];
                Vector3 point = AroundPoi(rng, anchor, anchor.Radius + 1f, anchor.Radius + 4.5f, placed, MinSpacing, true);
                int cost = 8 + rng.Next(8);
                Chest.Create(point, root.transform, false, cost);
            }

            for (int i = 0; i < GoldChests; i++)
            {
                string anchor = i == 0 ? "BossPortal" : "ShrinePad1";
                Chest.Create(AroundPoi(rng, Poi(pois, anchor), 2.5f, 4f, placed, MinSpacing, true), root.transform, true);
            }

            // Pots come in tidy clusters of two or three rather than a scatter of
            // singles: a tight ring keeps them reading as one prop, not ground debris.
            for (int cluster = 0; cluster < PotClusters; cluster++)
            {
                PoiPlacement anchor = pois[(cluster * 3 + 1) % pois.Count];
                Vector3 center = AroundPoi(rng, anchor, anchor.Radius + 0.8f, anchor.Radius + 3.5f, placed, MinSpacing, true);
                int members = 2 + rng.Next(2);
                float startAngle = (float)rng.NextDouble() * Mathf.PI * 2f;
                for (int i = 0; i < members; i++)
                {
                    float angle = startAngle + i * (Mathf.PI * 2f / members);
                    var offset = new Vector3(Mathf.Cos(angle) * 0.55f, 0f, Mathf.Sin(angle) * 0.55f);
                    bool silver = rng.NextDouble() < 0.1;
                    BreakablePot.Create(center + offset, root.transform, silver);
                }
            }

            Vector3 bossPoint = Ground(Poi(pois, "BossPortal").Position);
            placed.Add(bossPoint);
            BossPortal.Create(bossPoint, root.transform);

            PowerupType[] powerups = ShuffledPowerups(rng);
            for (int i = 0; i < PowerupSlots; i++)
            {
                PoiPlacement anchor = pois[(i * 2 + 1) % pois.Count];
                Vector3 point = AroundPoi(rng, anchor, anchor.Radius + 1f, anchor.Radius + 4f, placed, MinSpacing, true);
                PowerupPickup.Create(point, root.transform, powerups[i % powerups.Length]);
            }

            // Cycle 4 objectives (stealth brush, rift pit, jungle camps, elemental
            // drakes) are fully retired: their classes stay for compatibility, but
            // nothing places them in a run any more.

            // In-run gold vendors stand at each shop camp plaza plus one by spawn.
            Vector3 spawnCenter = Ground(Poi(pois, "Spawn").Position);
            ShopNpc.Create(spawnCenter + new Vector3(7f, 0f, 5f), root.transform, ShopNpc.GoldShopId);
            for (int i = 0; i < 5; i++)
            {
                PoiPlacement camp = Poi(pois, "ShopCamp" + (i + 1));
                string id = i == 0 ? ShopNpc.ItemShopId : ShopNpc.GoldShopId;
                ShopNpc.Create(Ground(camp.Position), root.transform, id);
            }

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

        /// <summary>The named POI, or the origin when the map has no such clearing.</summary>
        static PoiPlacement Poi(IReadOnlyList<PoiPlacement> pois, string name)
        {
            for (int i = 0; i < pois.Count; i++)
                if (pois[i].Name == name) return pois[i];
            return default;
        }

        static Vector3 Ground(Vector2 position)
        {
            return new Vector3(position.x, 0f, position.y);
        }

        /// <summary>
        /// Samples a ring around a POI clearing, keeping its distance from everything
        /// already placed, and falls back to the most isolated candidate. Candidates on
        /// steep ground are skipped so nothing floats or sinks, and path corridors are
        /// avoided for props that should not block the running lanes.
        /// </summary>
        static Vector3 AroundPoi(System.Random rng, PoiPlacement poi, float minRadius, float maxRadius,
                                 List<Vector3> placed, float minSpacing, bool avoidPaths = false)
        {
            Vector3 center = Ground(poi.Position);
            Vector3 best = center;
            float bestDistance = -1f;
            minSpacing = Mathf.Max(0f, minSpacing);

            for (int attempt = 0; attempt < 28; attempt++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Lerp(minRadius, maxRadius, (float)rng.NextDouble());
                var point = new Vector3(center.x + Mathf.Cos(angle) * radius, 0f, center.z + Mathf.Sin(angle) * radius);

                if (new Vector2(point.x, point.z).sqrMagnitude < CenterClearRadius * CenterClearRadius) continue;
                if (TerrainField.SampleNormal(point.x, point.z).y < 0.80f) continue;
                if (avoidPaths && TerrainField.Current.PathInfluence(point.x, point.z) > 0.25f) continue;

                float nearest = NearestSqr(point, placed);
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

        static float NearestSqr(Vector3 point, List<Vector3> placed)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < placed.Count; i++)
            {
                float distance = (placed[i] - point).sqrMagnitude;
                if (distance < nearest) nearest = distance;
            }
            return nearest;
        }

        /// <summary>
        /// Rejection-samples a point that keeps its distance from the arena
        /// centre and from everything already placed, falling back to the most
        /// isolated candidate when the arena is crowded. Only used when the
        /// generative map has no POI to anchor an object to.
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

                float nearest = NearestSqr(point, placed);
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
