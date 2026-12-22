using System;
using UnityEngine;

namespace RiftSurvivors.Core
{
    /// <summary>
    /// The nine handcrafted terrain sectors that make up the master map. Each sector
    /// is sculpted from deliberate landmarks (hills, mesas, bowls, ridges and wide
    /// ramps) inside a 140x140 unit square, expressed in sector-local coordinates
    /// (-70..70 on both axes). The outermost 14 units of every edge ease to height 0,
    /// so any sector joins any other sector in any rotation or mirror with an exact
    /// seam. Pads are the flat plazas where the world spawner puts landmarks, and
    /// roads are the worn trail segments drawn through the sector.
    /// </summary>
    public static class MasterMapSectors
    {
        /// <summary>Side length of one sector in world units.</summary>
        public const float SectorSize = 140f;

        /// <summary>Half a sector; local coordinates run -Half..Half.</summary>
        public const float Half = SectorSize * 0.5f;

        /// <summary>Width of the canonical seam blend along every sector edge.</summary>
        public const float SeamBlendWidth = 14f;

        /// <summary>Height of every sector border (the canonical stitch height).</summary>
        public const float EdgeHeight = 0f;

        /// <summary>A flat plaza inside a sector.</summary>
        public struct Pad
        {
            public Vector2 Local;
            public float Radius;
            public float Height;
        }

        /// <summary>A worn road centre line in sector-local space.</summary>
        public struct Road
        {
            public Vector2 A;
            public Vector2 B;
            public float HalfWidth;
        }

        /// <summary>One curated sector: its name, sculpted shape, plazas and roads.</summary>
        public sealed class Sector
        {
            public string Name;
            public Func<float, float, float> Shape;
            public Pad[] Pads;
            public Road[] Roads;
        }

        /// <summary>The nine sectors; index 0 is the centre hub.</summary>
        public static readonly Sector[] All = BuildAll();

        /// <summary>Canonical seam multiplier: 0 on an edge, 1 once 14 units inside.</summary>
        public static float SeamBlend(float u, float v)
        {
            float d = Mathf.Min(Mathf.Min(u + Half, Half - u), Mathf.Min(v + Half, Half - v));
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / SeamBlendWidth));
        }

        /// <summary>Sculpted sector height before seam blending and plaza flattening.</summary>
        public static float SectorHeight(int sector, float u, float v)
        {
            return All[sector].Shape(u, v);
        }

        // ------------------------------------------------------------ helpers

        static float Dist(float u, float v, float x, float y)
        {
            float du = u - x;
            float dv = v - y;
            return Mathf.Sqrt(du * du + dv * dv);
        }

        /// <summary>Smooth step that also works with edge0 > edge1 (inverted).</summary>
        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Rounded mound: full height inside 25% of the radius, zero at the radius.</summary>
        static float Mound(float u, float v, float cx, float cy, float radius, float height)
        {
            return height * Smooth(radius, radius * 0.25f, Dist(u, v, cx, cy));
        }

        /// <summary>Round basin: negative height, deepest in the middle.</summary>
        static float Basin(float u, float v, float cx, float cy, float radius, float depth)
        {
            return -depth * Smooth(radius, radius * 0.15f, Dist(u, v, cx, cy));
        }

        /// <summary>Straight ridge band along a direction, fading out at both ends.</summary>
        static float Ridge(float u, float v, float angle, float from, float to, float halfWidth, float height)
        {
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            float along = u * cos + v * sin;
            float across = -u * sin + v * cos;
            float t = Mathf.InverseLerp(from, to, along);
            if (t <= 0f || t >= 1f) return 0f;
            float ends = Smooth(0f, 0.18f, t) * Smooth(1f, 0.82f, t);
            return height * ends * Smooth(halfWidth, halfWidth * 0.2f, Mathf.Abs(across));
        }

        /// <summary>A descending chute floor along +v to -v, cut into the terrain.</summary>
        static float Chute(float u, float v, float cx, float halfWidth, float topY, float bottomY)
        {
            float across = Smooth(halfWidth, halfWidth * 0.35f, Mathf.Abs(u - cx));
            if (across <= 0f) return float.MaxValue;
            float t = Mathf.Clamp01((55f - v) / 90f);
            return Mathf.Lerp(topY, bottomY, t) + (1f - across) * 10f;
        }

        static Pad Plaza(float u, float v, float radius)
        {
            return new Pad { Local = new Vector2(u, v), Radius = radius };
        }

        static Road Trail(float ax, float ay, float bx, float by, float halfWidth)
        {
            return new Road
            {
                A = new Vector2(ax, ay),
                B = new Vector2(bx, by),
                HalfWidth = halfWidth
            };
        }

        // ------------------------------------------------------------ sectors

        static Sector[] BuildAll()
        {
            var sectors = new Sector[9];

            // 0 - Sunlit Crossroads: amphitheatre hub with four curved ridge ramps.
            sectors[0] = new Sector
            {
                Name = "Sunlit Crossroads",
                Shape = (u, v) =>
                {
                    float r = Mathf.Sqrt(u * u + v * v);
                    float h = 6.0f * Smooth(16f, 68f, r);
                    h += 3.0f * Ridge(u, v, 0f, 6f, 68f, 13f, 1f);
                    h += 3.0f * Ridge(u, v, Mathf.PI * 0.5f, 6f, 68f, 13f, 1f);
                    h += 2.0f * Ridge(u, v, Mathf.PI * 0.25f, 4f, 52f, 9f, 1f);
                    h += 2.0f * Ridge(u, v, Mathf.PI * 0.75f, 4f, 52f, 9f, 1f);
                    return h;
                },
                Pads = new[] { Plaza(0f, 0f, 16f), Plaza(0f, 46f, 10f) },
                Roads = new[]
                {
                    Trail(0f, 0f, 68f, 0f, 6f),
                    Trail(0f, 0f, 0f, 68f, 6f),
                    Trail(0f, 0f, -68f, 0f, 6f),
                    Trail(0f, 0f, 0f, -68f, 6f)
                }
            };

            // 1 - Twin Slide Valley: two parallel chutes merging into a broad basin.
            sectors[1] = new Sector
            {
                Name = "Twin Slide Valley",
                Shape = (u, v) =>
                {
                    float h = 2.4f + 1.1f * Mathf.Sin(u * 0.05f) * Mathf.Cos(v * 0.045f);
                    h = Mathf.Min(h, Chute(u, v, -22f, 11f, 13f, 2f));
                    h = Mathf.Min(h, Chute(u, v, 22f, 11f, 13f, 2f));
                    h += Basin(u, v, 0f, -34f, 40f, 4.5f);
                    h += Mound(u, v, 0f, 48f, 26f, 5.5f);
                    return h;
                },
                Pads = new[] { Plaza(0f, -40f, 12f), Plaza(0f, 36f, 10f) },
                Roads = new[] { Trail(0f, -68f, 0f, -40f, 5f), Trail(0f, 40f, 0f, 68f, 5f) }
            };

            // 2 - High Mesa Citadel: +10 plateau with switchback approaches.
            sectors[2] = new Sector
            {
                Name = "High Mesa Citadel",
                Shape = (u, v) =>
                {
                    float h = 2f;
                    h += 15.5f * Smooth(1f, 0.52f, Dist(u, v, 0f, 0f) / 46f);
                    // Two sweeping switchback ramps spiralling up the flank.
                    float a1 = Mathf.Atan2(v, u);
                    float spiral = 30f + 18f * Mathf.Sin(a1 * 1.5f + 0.6f) + 22f * Mathf.Cos(a1 * 2f);
                    h += 5.0f * Smooth(11f, 4f, Mathf.Abs(Dist(u, v, 0f, 0f) - spiral));
                    return h;
                },
                Pads = new[] { Plaza(0f, 0f, 14f), Plaza(0f, 56f, 10f) },
                Roads = new[] { Trail(0f, 68f, 0f, 30f, 5f) }
            };

            // 3 - Rolling Meadow Hills: soft wide hills for long bunnyhop chains.
            sectors[3] = new Sector
            {
                Name = "Rolling Meadow Hills",
                Shape = (u, v) =>
                {
                    float h = 2f;
                    h += Mound(u, v, -26f, 22f, 42f, 6.8f);
                    h += Mound(u, v, 30f, -8f, 38f, 5.6f);
                    h += Mound(u, v, -6f, -38f, 34f, 4.2f);
                    h += 1.4f * Mathf.Sin(u * 0.08f) * Mathf.Sin(v * 0.07f);
                    return h;
                },
                Pads = new[] { Plaza(26f, 26f, 10f), Plaza(-30f, -22f, 10f) },
                Roads = new[] { Trail(-30f, -22f, 26f, 26f, 5f) }
            };

            // 4 - Sunken Arena Bowl: smooth crater you can slide into and hop out of.
            sectors[4] = new Sector
            {
                Name = "Sunken Arena Bowl",
                Shape = (u, v) =>
                {
                    float h = 4.0f + Basin(u, v, 0f, 0f, 58f, 12.5f);
                    h += Mound(u, v, 0f, 0f, 20f, 1.2f);
                    return h;
                },
                Pads = new[] { Plaza(0f, 0f, 14f), Plaza(0f, 54f, 9f) },
                Roads = new[] { Trail(0f, 68f, 0f, 30f, 5f) }
            };

            // 5 - Ridgeback Spine: long central ridge you can surf lengthwise.
            sectors[5] = new Sector
            {
                Name = "Ridgeback Spine",
                Shape = (u, v) =>
                {
                    float h = 2.2f;
                    h += 11.5f * Smooth(30f, 8f, Mathf.Abs(u)) * Smooth(66f, 36f, Mathf.Abs(v));
                    h += 2.2f * Mathf.Sin(v * 0.06f) * Smooth(30f, 6f, Mathf.Abs(u));
                    return h;
                },
                Pads = new[] { Plaza(-34f, 0f, 10f), Plaza(34f, 0f, 10f) },
                Roads = new[] { Trail(-68f, 0f, 68f, 0f, 5f) }
            };

            // 6 - Three-Tier Overlook: broad shelves at +4, +8, +12 with natural ramps.
            sectors[6] = new Sector
            {
                Name = "Three-Tier Overlook",
                Shape = (u, v) =>
                {
                    float h = 2.5f;
                    h += 6f * Smooth(30f, 4f, v);
                    h += 5.5f * Smooth(6f, -22f, v);
                    h += 5f * Smooth(-24f, -52f, v);
                    h += 1.2f * Mathf.Sin(u * 0.05f);
                    return h;
                },
                Pads = new[] { Plaza(0f, 48f, 10f), Plaza(0f, 0f, 10f), Plaza(0f, -50f, 10f) },
                Roads = new[] { Trail(0f, -68f, 0f, 68f, 5f) }
            };

            // 7 - Winding Pass: twin rocky flanks around a fast canyon highway.
            sectors[7] = new Sector
            {
                Name = "Winding Pass",
                Shape = (u, v) =>
                {
                    float h = 2f;
                    h += Mound(u, v, 0f, 42f, 38f, 8.5f);
                    h += Mound(u, v, 0f, -42f, 38f, 8.5f);
                    float road = Smooth(15f, 5f, Mathf.Abs(v + 6f * Mathf.Sin(u * 0.04f)));
                    h *= 1f - road * 0.92f;
                    h += 0.5f;
                    return h;
                },
                Pads = new[] { Plaza(0f, 0f, 12f), Plaza(38f, 34f, 9f) },
                Roads = new[] { Trail(-68f, 0f, 68f, 0f, 8f), Trail(38f, 34f, 38f, 68f, 5f) }
            };

            // 8 - Sanctuary Plateau: broad +7 terrace with a generous flat apron.
            sectors[8] = new Sector
            {
                Name = "Sanctuary Plateau",
                Shape = (u, v) =>
                {
                    float h = 1.8f;
                    h += 11f * Smooth(1f, 0.42f, Dist(u, v, 0f, 0f) / 58f);
                    h += Mound(u, v, 0f, 0f, 26f, 0.8f);
                    return h;
                },
                Pads = new[] { Plaza(0f, 0f, 16f), Plaza(42f, -36f, 10f) },
                Roads = new[] { Trail(0f, 68f, 0f, 20f, 5f), Trail(0f, 0f, 42f, -36f, 5f) }
            };

            // Plazas are flat: resolve each pad's height from its sector once, up front.
            foreach (Sector sector in sectors)
            {
                for (int i = 0; i < sector.Pads.Length; i++)
                {
                    Pad pad = sector.Pads[i];
                    pad.Height = sector.Shape(pad.Local.x, pad.Local.y);
                    sector.Pads[i] = pad;
                }
            }

            return sectors;
        }
    }
}
