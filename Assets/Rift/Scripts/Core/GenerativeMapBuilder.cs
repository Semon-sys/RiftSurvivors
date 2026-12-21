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
    /// A carved corridor on the map: either a wide walkable trail ramp between two
    /// POI clearings or a marked downhill slide chute. <see cref="HeightA"/> and
    /// <see cref="HeightB"/> are the corridor floor heights at the two ends.
    /// </summary>
    public struct MapPath
    {
        public Vector2 A;
        public Vector2 B;
        public float Core;
        public float Blend;
        public bool IsSlideChute;
        public float HeightA;
        public float HeightB;

        public MapPath(Vector2 a, Vector2 b, float core, float blend, bool slide, float heightA, float heightB)
        {
            A = a;
            B = b;
            Core = core;
            Blend = blend;
            IsSlideChute = slide;
            HeightA = heightA;
            HeightB = heightB;
        }

        public float Length => Vector2.Distance(A, B);

        /// <summary>Full footprint half-width of the corridor.</summary>
        public float Outer => Core + Blend;
    }

    /// <summary>
    /// Deterministic per-seed arena generator. Multi-octave domain-warped Perlin noise
    /// is terraced into plateaus, shaped into a low rideable interior and a tall cliff
    /// rim, then quantized into chunky blocky steps and flattened into named POI
    /// clearings. Wide trail corridors are carved between the POIs so every objective
    /// is reachable on foot, and marked downhill slide chutes cut long descents through
    /// the terraces. All randomness comes from integer hashes derived from
    /// <see cref="Seed"/>, so the same seed always rebuilds the exact same topography,
    /// corridor network and POI layout - and different seeds give different ones.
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
        public const float TerraceStep = 2.25f;

        /// <summary>Steepest grade a connecting trail ramp is allowed to climb (about 18 degrees).</summary>
        public const float MaxPathGrade = 0.32f;

        /// <summary>Half-width of the flat core of a connecting trail ramp (6.4 units wide).</summary>
        public const float PathCore = 3.2f;

        /// <summary>Soft shoulder beyond <see cref="PathCore"/> that blends into the terraces.</summary>
        public const float PathBlend = 3.0f;

        /// <summary>Half-width of a slide chute floor (4.8 units wide).</summary>
        public const float ChuteCore = 2.4f;

        /// <summary>Soft shoulder of a slide chute.</summary>
        public const float ChuteBlend = 4.0f;

        /// <summary>World units covered by the generated arena (X and Z).</summary>
        public float WorldSize;

        /// <summary>Seed this map was built from.</summary>
        public int Seed;

        /// <summary>Flat clearings carved into the map, in creation order (Spawn first).</summary>
        public IReadOnlyList<PoiPlacement> Pois;

        /// <summary>Trail ramps and slide chutes carved into the map, in creation order.</summary>
        public IReadOnlyList<MapPath> Paths;

        readonly int[] _perm = new int[512];
        readonly List<PoiPlacement> _poiList = new List<PoiPlacement>();
        readonly List<float> _poiHeights = new List<float>();
        readonly List<float> _poiBlends = new List<float>();
        readonly List<MapPath> _pathList = new List<MapPath>();
        readonly List<int[]> _trailEdges = new List<int[]>();
        float _half;
        uint _poiState;

        public GenerativeMapBuilder(int seed)
        {
            Seed = seed;
            WorldSize = DefaultWorldSize;
            _half = WorldSize * 0.5f;
            InitNoise(seed);
            BuildPois();
            BuildPaths();
            Pois = _poiList.AsReadOnly();
            Paths = _pathList.AsReadOnly();
        }

        // ------------------------------------------------------------ sampling

        /// <summary>Terrain height at a world position, including blocky steps, carved paths and POI clearings.</summary>
        public float SampleHeight(float x, float z)
        {
            float h = ShapedHeight(x, z);
            h = CarvePaths(x, z, h);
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

        /// <summary>Strength of the walkable trail-ramp carving at a position, 0 outside the corridor, 1 on its floor.</summary>
        public float PathInfluence(float x, float z)
        {
            var point = new Vector2(x, z);
            float best = 0f;
            for (int i = 0; i < _pathList.Count; i++)
            {
                MapPath path = _pathList[i];
                if (path.IsSlideChute) continue;
                float weight = PathWeight(point, path);
                if (weight > best) best = weight;
            }
            return best;
        }

        /// <summary>Strength of a downhill slide-chute carving at a position, 0 outside, 1 on its floor.</summary>
        public float SlideChuteInfluence(float x, float z)
        {
            var point = new Vector2(x, z);
            float best = 0f;
            for (int i = 0; i < _pathList.Count; i++)
            {
                MapPath path = _pathList[i];
                if (!path.IsSlideChute) continue;
                float weight = PathWeight(point, path);
                if (weight > best) best = weight;
            }
            return best;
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

            const float maxSlope = 0.45f;
            if (slope <= maxSlope) return h;

            float average = (hx1 + hx0 + hz1 + hz0) * 0.25f;
            float excess = Clamp01((slope - maxSlope) / maxSlope);
            return Lerp(h, average, excess);
        }

        /// <summary>Continuous terrain shaped and quantized into terraces, before paths and POIs.</summary>
        float ShapedHeight(float x, float z)
        {
            float h = RawHeight(x, z);
            h = ClampInteriorSlope(x, z, h);
            return QuantizeToSteps(x, z, h);
        }

        // ---------------------------------------------------------- blocky steps

        /// <summary>
        /// Snaps a continuous height onto the blocky terrace grid: the height is split
        /// into <see cref="TerraceStep"/> tall cells, each cell keeping a wide flat
        /// plateau and a straight inclined ramp into the next step. The ramp is linear
        /// so the rendered mesh (linear triangles) matches this function almost exactly
        /// - feet and props never float. The ramp share is driven by <see cref="RampBias"/>,
        /// so neighbouring steps alternate between broad stairs and sheer faces.
        /// </summary>
        float QuantizeToSteps(float x, float z, float h)
        {
            float k = h / TerraceStep;
            float i = Floor(k);
            float f = k - i;

            float ramp = Lerp(0.30f, 0.72f, Clamp01(RampBias(x, z) * 0.5f + 0.5f));
            float start = (1f - ramp) * 0.5f;
            float t = Clamp01((f - start) / ramp);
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
            float baseAngle = (baseAngleDegrees + Jitter(jitterDegrees)) * (float)Math.PI / 180f;
            float angle = baseAngle;
            float x = Cos(angle) * ringRadius;
            float z = Sin(angle) * ringRadius;

            // Nudge around the ring until this clearing does not overlap an earlier
            // one, so two pads never fight over the same ground.
            const float margin = 1.5f;
            for (int attempt = 0; attempt < 24 && OverlapsPoi(x, z, radius + margin); attempt++)
            {
                int ring = attempt / 2 + 1;
                float direction = attempt % 2 == 0 ? 1f : -1f;
                angle = baseAngle + direction * ring * ((float)Math.PI / 12f);
                x = Cos(angle) * ringRadius;
                z = Sin(angle) * ringRadius;
            }

            float height = forcedHeight;
            if (float.IsNaN(height)) height = NaturalHeight(x, z, radius);
            height = SnapToStep(height);

            _poiList.Add(new PoiPlacement(name, new Vector2(x, z), radius));
            _poiHeights.Add(height);
            _poiBlends.Add(radius + 7f);
        }

        bool OverlapsPoi(float x, float z, float radius)
        {
            for (int i = 0; i < _poiList.Count; i++)
            {
                float dx = x - _poiList[i].Position.x;
                float dz = z - _poiList[i].Position.y;
                float min = radius + _poiList[i].Radius;
                if (dx * dx + dz * dz < min * min) return true;
            }
            return false;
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

        int PoiIndex(string name)
        {
            for (int i = 0; i < _poiList.Count; i++)
                if (_poiList[i].Name == name) return i;
            return -1;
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

        // --------------------------------------------------------------- paths

        /// <summary>
        /// Carves the trail network and the slide chutes. Trails are added first and
        /// their POI pad heights are relaxed until every edge is at most
        /// <see cref="MaxPathGrade"/>; chutes are then chosen from radial candidates
        /// with a real multi-terrace drop and clear space around the POI pads.
        /// </summary>
        void BuildPaths()
        {
            AddTrail("Spawn", "ChargeShrine1");
            AddTrail("Spawn", "ChargeShrine2");
            AddTrail("Spawn", "ChargeShrine3");
            AddTrail("Spawn", "ChargeShrine4");
            AddTrail("ChargeShrine1", "JungleCamp1");
            AddTrail("ChargeShrine2", "JungleCamp2");
            AddTrail("ChargeShrine3", "JungleCamp1");
            AddTrail("ChargeShrine4", "JungleCamp2");
            AddTrail("JungleCamp1", "DrakePit");
            AddTrail("JungleCamp2", "RiftPit");
            AddTrail("DrakePit", "BossPortal");
            AddTrail("RiftPit", "BossPortal");

            RelaxTrailHeights();

            for (int i = 0; i < _trailEdges.Count; i++)
            {
                int a = _trailEdges[i][0];
                int b = _trailEdges[i][1];
                _pathList.Add(new MapPath(_poiList[a].Position, _poiList[b].Position,
                    PathCore, PathBlend, false, _poiHeights[a], _poiHeights[b]));
            }

            BuildSlideChutes();
        }

        void AddTrail(string from, string to)
        {
            int a = PoiIndex(from);
            int b = PoiIndex(to);
            if (a < 0 || b < 0 || a == b) return;
            _trailEdges.Add(new[] { a, b });
        }

        /// <summary>
        /// Lowers pad heights until every trail edge is at most <see cref="MaxPathGrade"/>.
        /// The spawn pad stays pinned at its fixed height, so the network relaxes downhill
        /// from it; pads stay snapped to the terrace grid.
        /// </summary>
        void RelaxTrailHeights()
        {
            for (int iteration = 0; iteration < 16; iteration++)
            {
                bool changed = false;
                for (int i = 0; i < _trailEdges.Count; i++)
                {
                    int a = _trailEdges[i][0];
                    int b = _trailEdges[i][1];
                    float distance = Vector2.Distance(_poiList[a].Position, _poiList[b].Position);
                    float limit = MaxPathGrade * distance;
                    float delta = _poiHeights[b] - _poiHeights[a];
                    if (Math.Abs(delta) <= limit) continue;

                    int high = delta > 0f ? b : a;
                    if (high == 0) continue; // spawn is pinned
                    float excess = Math.Abs(delta) - limit;
                    _poiHeights[high] = SnapToStep(_poiHeights[high] - excess);
                    changed = true;
                }
                if (!changed) break;
            }
        }

        /// <summary>
        /// Picks three to five long radial descents that clear the POI pads and drop
        /// at least two terrace levels, then carves each as a marked slide chute.
        /// </summary>
        void BuildSlideChutes()
        {
            const int candidates = 72;
            const int minimum = 3;
            const int wanted = 4;
            const float outerRadiusScale = 0.31f;
            const float innerRadiusScale = 0.16f;
            const float spiral = 0.30f; // radians of inward twist, so chutes curve slightly

            float outerRadius = WorldSize * outerRadiusScale;
            float innerRadius = WorldSize * innerRadiusScale;
            float angleOffset = (Seed & 1023) / 1024f * (float)Math.PI * 2f;

            var scored = new List<ChuteCandidate>();
            for (int i = 0; i < candidates; i++)
            {
                float angle = angleOffset + (i + 0.5f) * ((float)Math.PI * 2f / candidates);
                var a = new Vector2(Cos(angle) * outerRadius, Sin(angle) * outerRadius);
                var b = new Vector2(Cos(angle + spiral) * innerRadius, Sin(angle + spiral) * innerRadius);

                float clearance = PoiClearance(a, b);
                if (clearance < 1.5f) continue;

                float heightA = ShapedHeight(a.x, a.y);
                float heightB = ShapedHeight(b.x, b.y);
                float drop = heightA - heightB;
                if (drop < TerraceStep * 2f) continue;

                float length = Vector2.Distance(a, b);
                float grade = drop / Math.Max(1f, length);
                if (grade < 0.18f) continue;

                float score = drop + clearance * 0.8f - Math.Abs(grade - 0.42f) * 6f;
                scored.Add(new ChuteCandidate
                {
                    Angle = angle, Score = score, A = a, B = b,
                    HeightA = heightA, HeightB = heightB
                });
            }

            scored.Sort((left, right) => right.Score.CompareTo(left.Score));

            var chosenAngles = new List<float>();
            AddChutes(scored, chosenAngles, wanted, (float)Math.PI * 0.45f);
            if (chosenAngles.Count < minimum)
                AddChutes(scored, chosenAngles, minimum, (float)Math.PI * 0.28f);
        }

        void AddChutes(List<ChuteCandidate> scored, List<float> chosenAngles, int target, float separation)
        {
            for (int i = 0; i < scored.Count && chosenAngles.Count < target; i++)
            {
                bool separated = true;
                for (int j = 0; j < chosenAngles.Count; j++)
                {
                    if (Math.Abs(AngleDelta(chosenAngles[j], scored[i].Angle)) < separation)
                    {
                        separated = false;
                        break;
                    }
                }
                if (!separated) continue;

                ChuteCandidate candidate = scored[i];
                chosenAngles.Add(candidate.Angle);

                // Every chute must span at least two terrace levels so the descent is
                // unmistakable; otherwise keep the natural terrain heights.
                float heightA = candidate.HeightA;
                float heightB = candidate.HeightB;
                if (heightA - heightB < TerraceStep * 2f) heightB = heightA - TerraceStep * 2f;

                _pathList.Add(new MapPath(candidate.A, candidate.B,
                    ChuteCore, ChuteBlend, true, heightA, heightB));
            }
        }

        struct ChuteCandidate
        {
            public float Angle;
            public float Score;
            public Vector2 A;
            public Vector2 B;
            public float HeightA;
            public float HeightB;
        }

        /// <summary>Smallest gap between a segment and any POI clearing edge; negative means it crosses one.</summary>
        float PoiClearance(Vector2 a, Vector2 b)
        {
            float best = float.MaxValue;
            for (int i = 0; i < _poiList.Count; i++)
            {
                PoiPlacement poi = _poiList[i];
                float distance = DistanceToSegment(poi.Position, a, b, out _);
                best = Math.Min(best, distance - poi.Radius);
            }
            return best;
        }

        static float AngleDelta(float a, float b)
        {
            float delta = (b - a) % ((float)Math.PI * 2f);
            if (delta > Math.PI) delta -= (float)Math.PI * 2f;
            if (delta < -Math.PI) delta += (float)Math.PI * 2f;
            return delta;
        }

        /// <summary>
        /// Blends the terrace height toward the weighted corridor floor of every path
        /// covering this position. Overlapping corridors average their floors, so a
        /// trail crossing a chute stays continuous instead of stepping.
        /// </summary>
        float CarvePaths(float x, float z, float h)
        {
            if (_pathList.Count == 0) return h;

            var point = new Vector2(x, z);
            float sumWeight = 0f;
            float sumHeight = 0f;
            float maxWeight = 0f;

            for (int i = 0; i < _pathList.Count; i++)
            {
                MapPath path = _pathList[i];
                float distance = DistanceToSegment(point, path.A, path.B, out float t);
                float weight = PathWeight(distance, path);
                if (weight <= 0f) continue;

                float floor = Lerp(path.HeightA, path.HeightB, t);
                sumWeight += weight;
                sumHeight += weight * floor;
                if (weight > maxWeight) maxWeight = weight;
            }

            if (maxWeight <= 0f) return h;
            return Lerp(h, sumHeight / sumWeight, maxWeight);
        }

        static float PathWeight(Vector2 point, MapPath path)
        {
            return PathWeight(DistanceToSegment(point, path.A, path.B, out _), path);
        }

        static float PathWeight(float distance, MapPath path)
        {
            float outer = path.Outer;
            if (distance >= outer) return 0f;
            return 1f - SmoothStep(path.Core, outer, distance);
        }

        static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq <= 0.0001f)
            {
                t = 0f;
                return (point - a).magnitude;
            }
            t = Clamp01(Vector2.Dot(point - a, ab) / lengthSq);
            return (point - (a + ab * t)).magnitude;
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
