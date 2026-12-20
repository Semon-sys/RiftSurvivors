using UnityEngine;

namespace RiftSurvivors.Visuals
{
    /// <summary>
    /// The world's height function. Deterministic Perlin-based terrain: flat playable
    /// center, rolling hills, then mountains further out. Shared by the mesh builder
    /// and by gameplay so entities sit on the ground.
    /// </summary>
    public static class TerrainField
    {
        public const float WorldSize = 110f;

        public static float HeightAt(float x, float z)
        {
            float radial = Mathf.Sqrt(x * x + z * z);
            float hills = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 30f, radial));
            float mountain = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 50f, radial));

            float n1 = Mathf.PerlinNoise(x * 0.06f + 13.1f, z * 0.06f + 7.7f);
            float n2 = Mathf.PerlinNoise(x * 0.15f + 41.3f, z * 0.15f + 23.9f);
            float ridge = Mathf.PerlinNoise(x * 0.02f + 91.7f, z * 0.02f + 57.3f);

            float h = (n1 - 0.5f) * 2f * (2.5f * hills + 6f * mountain);
            h += (n2 - 0.5f) * 2f * (0.3f * hills + 1.5f * mountain);
            h += ridge * mountain * 10f;
            h += mountain * mountain * 8f;
            return h;
        }

        public static Vector3 Snap(Vector3 position)
        {
            position.y = HeightAt(position.x, position.z);
            return position;
        }
    }
}
