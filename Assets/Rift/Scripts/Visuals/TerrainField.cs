using RiftSurvivors.Core;
using UnityEngine;

namespace RiftSurvivors.Visuals
{
    /// <summary>
    /// The world's height function, backed by the current <see cref="GenerativeMapBuilder"/>.
    /// Shared by the terrain mesh builder and by gameplay so entities sit on the ground.
    /// Call <see cref="Rebuild"/> with a run seed to swap in a new generative map.
    /// </summary>
    public static class TerrainField
    {
        static GenerativeMapBuilder _current;

        /// <summary>Raised after <see cref="Rebuild"/> replaces the active height field.</summary>
        public static event System.Action<int> Rebuilt;

        /// <summary>The builder backing every sample; created lazily with seed 0.</summary>
        public static GenerativeMapBuilder Current
        {
            get
            {
                if (_current == null) _current = new GenerativeMapBuilder(0);
                return _current;
            }
        }

        /// <summary>Side length of the generated arena in world units.</summary>
        public static float WorldSize => Current.WorldSize;

        /// <summary>Seed of the map currently backing the field.</summary>
        public static int CurrentSeed => Current.Seed;

        /// <summary>Generates a fresh map for a run seed; every later sample uses it.</summary>
        public static void Rebuild(int seed)
        {
            _current = new GenerativeMapBuilder(seed);
            Rebuilt?.Invoke(seed);
        }

        /// <summary>Legacy alias, identical to <see cref="SampleHeight"/>; kept so existing call sites compile.</summary>
        public static float HeightAt(float x, float z) => SampleHeight(x, z);

        /// <summary>Terrain height at a world position.</summary>
        public static float SampleHeight(float x, float z) => Current.SampleHeight(x, z);

        /// <summary>Upward-facing terrain normal from central differences.</summary>
        public static Vector3 SampleNormal(float x, float z) => Current.SampleNormal(x, z);

        public static Vector3 Snap(Vector3 position)
        {
            position.y = SampleHeight(position.x, position.z);
            return position;
        }
    }
}
