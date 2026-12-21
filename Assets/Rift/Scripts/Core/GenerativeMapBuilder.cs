using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Core
{
    /// <summary>
    /// One named point of interest carved into the generative map: a flat circular
    /// clearing with a smooth ramp back into the surrounding heightfield.
    /// </summary>
    public struct PoiPlacement
    {
        public string Name;
        public Vector2 Position;
        public float Radius;

        public PoiPlacement(string name, Vector2 position, float radius)
        {
            Name = name;
            Position = position;
            Radius = radius;
        }
    }

    /// <summary>
    /// Deterministic per-seed arena generator. Multi-octave domain-warped Perlin noise
    /// is terraced into plateaus, shaped into a low rideable interior and a tall cliff
    /// rim, then quantized into chunky blocky steps and flattened into named POI
    /// clearings. Step faces alternate between broad walkable ramps and sheer slide
    /// chutes, so the map reads like stacked Megabonk blocks. All randomness comes from
    /// integer hashes derived from <see cref="Seed"/>, so the same seed always rebuilds
    /// the exact same topography and POI layout - and different seeds give different ones.
    /// </summary>
    public sealed class GenerativeMapBuilder
    {
        /// <summary>Side length of the square arena; the contract range is 160-180 units.</summary>
        public const float DefaultWorldSize = 168f;

        /// <summary>
        /// Height of one chunky terrace step in world units. Megabonk-scale blocks:
        /// every plateau top is flat, every step face is a visible vertical slice, and
        /// POI clearings snap to this same grid so their pads sit level with a terrace.
        /// </summary>
        public const float TerraceStep = 1.25f;

        /// <summary>World units covered by the generated arena (X and Z).</summary>
        public float WorldSize;

        /// <summary>Seed this map was built from.</summary>
        public int Seed;

        /// <summary>Flat clearings carved into the map, in creation order (Spawn first).</summary>
        public IReadOnlyList<PoiPlacement> Pois;

        readonly int[] _perm = new int[512];
        readonly List<PoiPlacement> _poiList = new List<PoiPlacement>();
        readonly List<float> _poiHeights = new List<float>();
        readonly List<float> _poiBlends = new List<float>();
        float _half;
        uint _poiState;

        public GenerativeMapBuilder(int seed)
        {
            Seed = seed;
            WorldSize = DefaultWorldSize;
            _half = WorldSize * 0.5f;
            InitNoise(seed);
            BuildPois();
            Pois = _poiList.AsReadOnly();
        }

        // ------------------------------------------------------------ sampling

        /// <summary>Terrain height at a world position, including blocky steps and POI clearings.</summary>
        public float SampleHeight(float x, float z)
        {
            float h = RawHeight(x, z);
            h = ClampInteriorSlope(x, z, h);
            h = QuantizeToSteps(x, z, h);
            h = BlendPoiClearings(x, z, h);
            return h;
        }

        /// <summary>Upward-facing terrain normal from central differences.</summary>
        public Vector3 SampleNormal(float x, float z)
        {
            const float e = 0.5f;
            float dx = (SampleHeight(x + e, z) - SampleHeight(x - e, z)) / (2f * e);
            float dz = (SampleHeight(x, z + e) - SampleHeight(x, z - e)) / (2f * e);
            float inv = 1f / Sqrt(dx * dx + 1f + dz * dz);
            return new Vector3(-dx * inv, inv, -dz * inv);
        }

        // ------------------------------------------------------------ heightmap

        /// <summary>Raw procedural height before POI carving and gradient clamping.</summary>
        float RawHeight(float x, float z)
        {
            float r = Sqrt(x * x + z * z);
            float rn = r / _half;

            // Domain warp breaks the Perlin grid alignment and gives organic ridges.
            float wx = x + 15f * Noise(x * 0.0075f + 31.7f, z * 0.0075f + 11.3f);
            float wz = z + 15f * Noise(x * 0.0075f + 67.1f, z * 0.0075f + 91.7f);

            float h = 8.5f * Fbm(wx * 0.0052f + 4.3f, wz * 0.0052f - 2.1f);
            h += 3.6f * Fbm(wx * 0.0155f - 7.7f, wz * 0.0155f + 5.9f);
            h += 1.2f * Fbm(wx * 0.046f + 13.1f, wz * 0.046f + 21.3f);

            // Terraced plateaus with soft steps so every ledge is a walkable ramp.
            h = Lerp(h, Terrace(h, 2.6f), 0.38f);

            // Radial bowl: low centre arena rising toward the edge.
            h += SmoothStep(0.12f, 0.58f, rn) * 8.5f;

            // Outer cliff rim with a canyon trench just inside it.
            h += SmoothStep(0.58f, 0.78f, rn) * 16f;
            h += SmoothStep(0.80f, 0.96f, rn) * 30f;
            h -= 6f * Bell(rn, 0.665f, 0.07f);

            // Keep the spawn pad level with the rest of the arena centre.
            return h * SmoothStep(3f, 20f, r);
        }

        /// <summary>
        /// Slope guard: inside the playable arena, raw gradients steeper than
        /// <c>maxSlope</c> are relaxed toward their neighbourhood average.
        /// </summary>
        float ClampInteriorSlope(float x, float z, float h)
        {
            float r = Sqrt(x * x + z * z);
            if (r > _half * 0.60f) return h;

            const float e = 3f;
            float hx1 = RawHeight(x + e, z);
            float hx0 = RawHeight(x - e, z);
            float hz1 = RawHeight(x, z + e);
            float hz0 = RawHeight(x, z - e);
            float gx = (hx1 - hx0) * (0.5f / e);
            float gz = (hz1 - hz0) * (0.5f / e);
            float slope = Sqrt(gx * gx + gz * gz);

            const float maxSlope = 0.5f;
            if (slope <= maxSlope) return h;

            float average = (hx1 + hx0 + hz1 + hz0) * 0.25f;
            float excess = Clamp01((slope - maxSlope) / maxSlope);
            return Lerp(h, average, excess);
        }

        // ---------------------------------------------------------- blocky steps

        /// <summary>
        /// Snaps a continuous height onto the blocky terrace grid: the height is split
        /// into <see cref="TerraceStep"/> tall cells, each cell keeping a wide flat plateau
        /// top and a short inclined ramp into the next step. At 1.25 units per step the
        /// plateau covers most of each cell, so the map reads as stacked slabs with
        /// clearly visible step faces. The ramp width is driven by <see cref="RampBias"/>,
        /// so neighbouring steps alternate between broad stairs and sheer faces you slide down.
        /// </summary>
        float QuantizeToSteps(float x, float z, float h)
        {
            float k = h / TerraceStep;
            float i = Floor(k);
            float f = k - i;

            float ramp = Lerp(0.28f, 0.80f, Clamp01(RampBias(x, z) * 0.5f + 0.5f));
            float start = (1f - ramp) * 0.5f;
            float t = SmoothStep(start, start + ramp, f);
            return (i + t) * TerraceStep;
        }

        /// <summary>
        /// Where a step face should be a ramp (+) or a slide (-). Low-frequency patches
        /// alternate, twelve radial sectors carve long ramps and chutes down the bowl,
        /// and the outer rim is pushed back toward sheer cliffs.
        /// </summary>
        float RampBias(float x, float z)
        {
            float patch = Noise(x * 0.031f + 47.2f, z * 0.031f - 11.8f);
            float angle = Atan2(z, x);
            float sector = Cos(angle * 12f + Noise(x * 0.018f + 5.5f, z * 0.018f + 9.1f) * 2.4f);

            float rn = Sqrt(x * x + z * z) / _half;
            float interior = 1f - SmoothStep(0.55f, 0.78f, rn);
            float rim = SmoothStep(0.72f, 0.86f, rn);
            float bias = patch * 0.65f + sector * 0.55f * interior - rim * 0.45f;
            return bias < -1f ? -1f : bias > 1f ? 1f : bias;
        }

        /// <summary>Rounds a height onto the nearest terrace level, so POI pads are flat and grid-aligned.</summary>
        static float SnapToStep(float h)
        {
            return Floor(h / TerraceStep + 0.5f) * TerraceStep;
        }

        /// <summary>
        /// Ramp (+) / slide (-) bias at a world position. Positive means the step faces
        /// there are broad walkable inclines; negative means sheer chutes you slide down.
        /// </summary>
        public float StepRampBias(float x, float z)
        {
            return RampBias(x, z);
        }

        // ---------------------------------------------------------------- POIs

        void BuildPois()
        {
            unchecked { _poiState = (uint)Seed * 2891336453u + 0x9E3779B9u; }

            AddPoi("Spawn", 0f, 0f, 0f, 10f, 0f);
            AddPoi("BossPortal", 42f, Next01() * 360f, 0f, 9f, float.NaN);
            AddPoi("DrakePit", 33f, 110f, 14f, 7f, float.NaN);
            AddPoi("RiftPit", 33f, 290f, 14f, 7f, float.NaN);
            AddPoi("JungleCamp1", 28f, 20f, 12f, 6f, float.NaN);
            AddPoi("JungleCamp2", 28f, 200f, 12f, 6f, float.NaN);
            for (int i = 0; i < 4; i++)
                AddPoi("ChargeShrine" + (i + 1), 19f, 45f + i * 90f, 9f, 3.5f, float.NaN);
        }

        void AddPoi(string name, float ringRadius, float baseAngleDegrees, float jitterDegrees,
                    float radius, float forcedHeight)
        {
            float angle = (baseAngleDegrees + Jitter(jitterDegrees)) * (float)Math.PI / 180f;
            float x = Cos(angle) * ringRadius;
            float z = Sin(angle) * ringRadius;

            float height = forcedHeight;
            if (float.IsNaN(height)) height = NaturalHeight(x, z, radius);
            height = SnapToStep(height);

            _poiList.Add(new PoiPlacement(name, new Vector2(x, z), radius));
            _poiHeights.Add(height);
            _poiBlends.Add(radius + 7f);
        }

        /// <summary>Average raw height over the clearing so the flat pad meets its surroundings.</summary>
        float NaturalHeight(float x, float z, float radius)
        {
            float sum = RawHeight(x, z);
            float rr = radius * 1.6f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * (float)Math.PI * 0.25f;
                sum += RawHeight(x + Cos(a) * rr, z + Sin(a) * rr);
            }
            return sum / 9f;
        }

        float BlendPoiClearings(float x, float z, float h)
        {
            for (int i = 0; i < _poiList.Count; i++)
            {
                PoiPlacement poi = _poiList[i];
                float dx = x - poi.Position.x;
                float dz = z - poi.Position.y;
                float distance = Sqrt(dx * dx + dz * dz);
                float outer = poi.Radius + _poiBlends[i];
                if (distance >= outer) continue;

                float weight = 1f - SmoothStep(poi.Radius, outer, distance);
                h = Lerp(h, _poiHeights[i], weight);
            }
            return h;
        }

        // --------------------------------------------------------------- noise

        void InitNoise(int seed)
        {
            int[] source = new int[256];
            for (int i = 0; i < 256; i++) source[i] = i;

            unchecked
            {
                uint state = (uint)seed * 747796405u + 2891336453u;
                for (int i = 255; i > 0; i--)
                {
                    state = state * 1664525u + 1013904223u;
                    int j = (int)(state % (uint)(i + 1));
                    int tmp = source[i];
                    source[i] = source[j];
                    source[j] = tmp;
                }
            }

            for (int i = 0; i < 512; i++) _perm[i] = source[i & 255];
        }

        float Next01()
        {
            unchecked { _poiState = _poiState * 1664525u + 1013904223u; }
            return (_poiState >> 8) * (1f / 16777216f);
        }

        float Jitter(float amount)
        {
            return (Next01() * 2f - 1f) * amount;
        }

        float Noise(float x, float y)
        {
            int xi = (int)Floor(x) & 255;
            int yi = (int)Floor(y) & 255;
            float xf = x - Floor(x);
            float yf = y - Floor(y);
            float u = Fade(xf);
            float v = Fade(yf);

            int aa = _perm[_perm[xi] + yi];
            int ab = _perm[_perm[xi] + yi + 1];
            int ba = _perm[_perm[xi + 1] + yi];
            int bb = _perm[_perm[xi + 1] + yi + 1];

            float x1 = Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1f, yf), u);
            float x2 = Lerp(Grad(ab, xf, yf - 1f), Grad(bb, xf - 1f, yf - 1f), u);
            return Lerp(x1, x2, v) * 1.4f;
        }

        float Fbm(float x, float y)
        {
            float sum = 0f;
            float amplitude = 1f;
            float frequency = 1f;
            float normalizer = 0f;
            for (int octave = 0; octave < 4; octave++)
            {
                sum += Noise(x * frequency, y * frequency) * amplitude;
                normalizer += amplitude;
                amplitude *= 0.5f;
                frequency *= 2.03f;
            }
            return sum / normalizer;
        }

        static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        static float Grad(int hash, float x, float y)
        {
            switch (hash & 7)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }

        // --------------------------------------------------------------- maths

        static float Terrace(float h, float step)
        {
            float k = h / step;
            float i = Floor(k);
            float f = k - i;
            f = f * f * (3f - 2f * f);
            return (i + f) * step;
        }

        static float Bell(float t, float center, float width)
        {
            float d = Clamp01(1f - Math.Abs(t - center) / width);
            return d * d * (3f - 2f * d);
        }

        static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * Clamp01(t);
        }

        static float Clamp01(float value)
        {
            return value < 0f ? 0f : value > 1f ? 1f : value;
        }

        static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float Floor(float value)
        {
            return (float)Math.Floor(value);
        }

        static float Sqrt(float value)
        {
            return (float)Math.Sqrt(value);
        }

        static float Cos(float radians)
        {
            return (float)Math.Cos(radians);
        }

        static float Sin(float radians)
        {
            return (float)Math.Sin(radians);
        }

        static float Atan2(float y, float x)
        {
            return (float)Math.Atan2(y, x);
        }
    }
}
