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
    /// clearings. The finished heightfield is kept on a fixed lattice whose resolution
    /// is exactly the terrain mesh's, and every lattice edge is projected to a bounded
    /// grade, so all terraces, trail ramps and slide chutes are walkable and the
    /// rendered mesh matches <see cref="SampleHeight"/> exactly. Wide trail corridors
    /// connect the POIs and marked downhill slide chutes cut long descents through the
    /// terraces. All randomness comes from integer hashes derived from <see cref="Seed"/>,
    /// so the same seed always rebuilds the exact same topography, corridor network and
    /// POI layout - and different seeds give different ones.
    /// </summary>
    public sealed class GenerativeMapBuilder
    {
        /// <summary>Side length of the square arena; the contract range is 160-180 units.</summary>
        public const float DefaultWorldSize = 168f;

        /// <summary>
        /// Height of one chunky terrace step in world units - inside the 1.8-2.25
        /// contract band. Every plateau top is flat, every step face is a climbable
        /// bank, and POI clearings snap to this same grid so their pads sit level with
        /// a terrace.
        /// </summary>
        public const float TerraceStep = 2.0f;

        /// <summary>Steepest grade a connecting trail ramp is allowed to climb (about 18 degrees).</summary>
        public const float MaxPathGrade = 0.32f;

        /// <summary>Half-width of the flat core of a connecting trail ramp (7.5 units wide).</summary>
        public const float PathCore = 3.75f;

        /// <summary>Soft shoulder beyond <see cref="PathCore"/> that blends into the terraces.</summary>
        public const float PathBlend = 2.5f;

        /// <summary>Half-width of a slide chute floor (4.0 units wide).</summary>
        public const float ChuteCore = 2.0f;

        /// <summary>Soft shoulder of a slide chute.</summary>
        public const float ChuteBlend = 2.5f;

        /// <summary>
        /// Steepest grade any walkable surface may have: tan(30 degrees). Step faces,
        /// trail ramps, chute floors and POI rims all stay at or below this.
        /// </summary>
        public const float MaxClimbGrade = 0.5774f;

        /// <summary>
        /// Grade the lattice projection enforces. Slightly below <see cref="MaxClimbGrade"/>
        /// because a triangle can be steeper along its diagonal than any of its edges.
        /// </summary>
        public const float ProjectedGrade = 0.40f;

        /// <summary>
        /// Vertices per side of the height lattice. <see cref="TerrainBuilder"/> must
        /// build its mesh at this same resolution, which is what makes the rendered
        /// mesh, its collider and <see cref="SampleHeight"/> agree exactly.
        /// </summary>
        public const int HeightResolution = 256;

        /// <summary>Smallest ramp share of a terrace cell, so gentle ground keeps a visible plateau.</summary>
        const float MinRampShare = 0.35f;

        /// <summary>Grade the raw noise field is bounded to before it is terraced.</summary>
        const float RawGradeLimit = 0.34f;

        /// <summary>Sweeps spent bounding the raw field; it is mild, so only a few are needed.</summary>
        const int RawProjectionSweeps = 8;

        const int ProjectionSweeps = 16;

        /// <summary>Movement below this is treated as settled when deciding to stop projecting.</summary>
        const float ProjectionTolerance = 0.002f;

        /// <summary>Fraction of the half-size inside which the lattice is slope-projected.</summary>
        const float ProjectionRadiusScale = 0.75f;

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
        readonly float[] _ownScratch = new float[64];
        readonly float[] _lattice = new float[HeightResolution * HeightResolution];
        float[] _coneLow;
        float[] _coneHigh;
        float _half;
        float _step;
        uint _poiState;

        public GenerativeMapBuilder(int seed)
        {
            Seed = seed;
            WorldSize = DefaultWorldSize;
            _half = WorldSize * 0.5f;
            _step = WorldSize / (HeightResolution - 1);
            InitNoise(seed);

            // 1) base field: noise -> grade bound -> blocky terraces
            BuildBaseLattice();

            // 2) named clearings and the trail/chute network that connects them
            BuildPois();
            BuildPaths();
            BuildConeBounds();

            // 3) bake the corridors in, smooth their banks, then flatten the pads last
            CarvePathsIntoLattice();
            ProjectLattice(ProjectedGrade, ProjectionSweeps, false, true);
            BlendPoiClearingsIntoLattice();
            ProjectLattice(ProjectedGrade, ProjectionSweeps, true, true);

            Pois = _poiList.AsReadOnly();
            Paths = _pathList.AsReadOnly();
        }

        // ------------------------------------------------------------ sampling

        /// <summary>
        /// Terrain height at a world position. Interpolated over the same lattice
        /// triangles as the rendered mesh and its collider, so all three agree.
        /// </summary>
        public float SampleHeight(float x, float z)
        {
            return SampleGrid(_lattice, x, z);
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

        // ------------------------------------------------------------ lattice

        /// <summary>
        /// Triangle-interpolated height from a lattice, using the exact triangulation of
        /// the terrain mesh (quad split along the anti-diagonal). Positions outside the
        /// arena clamp to the border cell, matching the mesh sampler.
        /// </summary>
        float SampleGrid(float[] field, float x, float z)
        {
            float fx = (x + _half) / _step;
            float fz = (z + _half) / _step;
            if (fx < 0f) fx = 0f; else if (fx > HeightResolution - 1.001f) fx = HeightResolution - 1.001f;
            if (fz < 0f) fz = 0f; else if (fz > HeightResolution - 1.001f) fz = HeightResolution - 1.001f;
            int ix = (int)fx;
            int iz = (int)fz;
            float tx = fx - ix;
            float tz = fz - iz;

            int i00 = iz * HeightResolution + ix;
            int i10 = i00 + 1;
            int i01 = i00 + HeightResolution;
            int i11 = i01 + 1;
            float h00 = field[i00];
            float h10 = field[i10];
            float h01 = field[i01];
            float h11 = field[i11];

            if (tx + tz <= 1f)
                return h00 + (h10 - h00) * tx + (h01 - h00) * tz;
            return h11 + (h01 - h11) * (1f - tx) + (h10 - h11) * (1f - tz);
        }

        void BuildBaseLattice()
        {
            int n = HeightResolution;
            for (int j = 0; j < n; j++)
            {
                float z = -_half + j * _step;
                for (int i = 0; i < n; i++)
                {
                    float x = -_half + i * _step;
                    _lattice[j * n + i] = RawHeight(x, z);
                }
            }

            // Bound the raw grade first: the terrace ramp share adapts to the local
            // gradient, so a bounded field means every step face stays climbable.
            ProjectLattice(RawGradeLimit, RawProjectionSweeps, false, false);
            QuantizeLattice(_lattice);
        }

        /// <summary>
        /// Snaps the relaxed field onto the blocky terrace grid. The ramp share of each
        /// cell adapts to the local grade so the resulting step face never exceeds
        /// <see cref="MaxClimbGrade"/>; the ramp bias still slides the ramp within the
        /// cell for visual variety. The ramp is linear, so the mesh matches it exactly.
        /// </summary>
        void QuantizeLattice(float[] field)
        {
            int n = HeightResolution;
            var source = new float[field.Length];
            Array.Copy(field, source, field.Length);
            for (int j = 0; j < n; j++)
            {
                float z = -_half + j * _step;
                for (int i = 0; i < n; i++)
                {
                    float x = -_half + i * _step;
                    int index = j * n + i;
                    int left = j * n + (i > 0 ? i - 1 : i);
                    int right = j * n + (i < n - 1 ? i + 1 : i);
                    int down = (j > 0 ? j - 1 : j) * n + i;
                    int up = (j < n - 1 ? j + 1 : j) * n + i;
                    float spanX = (i > 0 && i < n - 1) ? 2f * _step : _step;
                    float spanZ = (j > 0 && j < n - 1) ? 2f * _step : _step;
                    float gx = (source[right] - source[left]) / spanX;
                    float gz = (source[up] - source[down]) / spanZ;
                    float grade = Sqrt(gx * gx + gz * gz);

                    float ramp = grade / MaxClimbGrade;
                    if (ramp < MinRampShare) ramp = MinRampShare;
                    if (ramp > 1f) ramp = 1f;

                    float bias = RampBias(x, z);
                    float offset = (1f - ramp) * (0.5f + bias * 0.18f);
                    if (offset < 0f) offset = 0f;
                    float maxOffset = 1f - ramp;
                    if (offset > maxOffset) offset = maxOffset;

                    float k = source[index] / TerraceStep;
                    float stepIndex = Floor(k);
                    float fraction = k - stepIndex;
                    float t = Clamp01((fraction - offset) / ramp);
                    field[index] = (stepIndex + t) * TerraceStep;
                }
            }
        }

        /// <summary>
        /// Projects the lattice onto a grade bound: every pair of neighbouring cells
        /// (orthogonal and diagonal) is clamped so the height difference can never
        /// exceed the allowed grade times their distance. When <paramref name="useCones"/>
        /// is set, heights are additionally kept inside every POI's grade cone, and
        /// <paramref name="protectPois"/> leaves the flat pad cores untouched.
        /// </summary>
        void ProjectLattice(float grade, int sweeps, bool protectPois, bool useCones)
        {
            int n = HeightResolution;
            float straight = grade * _step;
            float diagonal = straight * 1.41421356f;
            float radius = _half * ProjectionRadiusScale;
            float radiusSq = radius * radius;

            for (int sweep = 0; sweep < sweeps; sweep++)
            {
                bool changed = false;

                for (int j = 0; j < n; j++)
                {
                    float z = -_half + j * _step;
                    for (int i = 0; i < n; i++)
                    {
                        float x = -_half + i * _step;
                        if (x * x + z * z > radiusSq) continue;
                        int index = j * n + i;
                        if (protectPois && InsidePoiCore(x, z)) continue;
                        float value = _lattice[index];
                        if (i > 0) value = ClampPair(value, _lattice[index - 1], straight, ref changed);
                        if (j > 0) value = ClampPair(value, _lattice[index - n], straight, ref changed);
                        if (i > 0 && j > 0) value = ClampPair(value, _lattice[index - n - 1], diagonal, ref changed);
                        if (i < n - 1 && j > 0) value = ClampPair(value, _lattice[index - n + 1], diagonal, ref changed);
                        if (useCones)
                        {
                            float cone = value < _coneLow[index] ? _coneLow[index] : value > _coneHigh[index] ? _coneHigh[index] : value;
                            if (Math.Abs(cone - value) > ProjectionTolerance) changed = true;
                            value = cone;
                        }
                        _lattice[index] = value;
                    }
                }

                for (int j = n - 1; j >= 0; j--)
                {
                    float z = -_half + j * _step;
                    for (int i = n - 1; i >= 0; i--)
                    {
                        float x = -_half + i * _step;
                        if (x * x + z * z > radiusSq) continue;
                        int index = j * n + i;
                        if (protectPois && InsidePoiCore(x, z)) continue;
                        float value = _lattice[index];
                        if (i < n - 1) value = ClampPair(value, _lattice[index + 1], straight, ref changed);
                        if (j < n - 1) value = ClampPair(value, _lattice[index + n], straight, ref changed);
                        if (i < n - 1 && j < n - 1) value = ClampPair(value, _lattice[index + n + 1], diagonal, ref changed);
                        if (i > 0 && j < n - 1) value = ClampPair(value, _lattice[index + n - 1], diagonal, ref changed);
                        if (useCones)
                        {
                            float cone = value < _coneLow[index] ? _coneLow[index] : value > _coneHigh[index] ? _coneHigh[index] : value;
                            if (Math.Abs(cone - value) > ProjectionTolerance) changed = true;
                            value = cone;
                        }
                        _lattice[index] = value;
                    }
                }

                if (!changed) break;
            }
        }

        /// <summary>
        /// Precomputes, per lattice cell, the height interval allowed by every POI's
        /// grade cone: outside a pad's flat core the ground may never be further than a
        /// walkable grade times the distance from the rim. Pads are mutually consistent
        /// (see <see cref="RelaxPoiHeights"/>), so the cones intersect and clamping into
        /// them converges instead of oscillating. The bounds are static once the pads
        /// are final, so the projection sweeps only pay for a min/max.
        /// </summary>
        void BuildConeBounds()
        {
            int n = HeightResolution;
            _coneLow = new float[n * n];
            _coneHigh = new float[n * n];
            for (int j = 0; j < n; j++)
            {
                float z = -_half + j * _step;
                for (int i = 0; i < n; i++)
                {
                    float x = -_half + i * _step;
                    float low = float.NegativeInfinity;
                    float high = float.PositiveInfinity;
                    for (int p = 0; p < _poiList.Count; p++)
                    {
                        float dx = x - _poiList[p].Position.x;
                        float dz = z - _poiList[p].Position.y;
                        float distance = Sqrt(dx * dx + dz * dz) - _poiList[p].Radius;
                        if (distance < 0f) continue; // inside the flat pad
                        float reach = ProjectedGrade * distance;
                        float pad = _poiHeights[p];
                        if (pad - reach > low) low = pad - reach;
                        if (pad + reach < high) high = pad + reach;
                    }
                    int index = j * n + i;
                    _coneLow[index] = low;
                    _coneHigh[index] = high;
                }
            }
        }

        static float ClampPair(float value, float neighbour, float maxDelta, ref bool changed)
        {
            float delta = value - neighbour;
            if (delta > maxDelta)
            {
                float clamped = neighbour + maxDelta;
                if (value - clamped > ProjectionTolerance) changed = true;
                return clamped;
            }
            if (delta < -maxDelta)
            {
                float clamped = neighbour - maxDelta;
                if (clamped - value > ProjectionTolerance) changed = true;
                return clamped;
            }
            return value;
        }

        bool InsidePoiCore(float x, float z)
        {
            for (int i = 0; i < _poiList.Count; i++)
            {
                float dx = x - _poiList[i].Position.x;
                float dz = z - _poiList[i].Position.y;
                float radius = _poiList[i].Radius;
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }

        /// <summary>
        /// Blends the terrace height toward the weighted corridor floor of every path
        /// covering this position. Overlapping corridors average their floors, so a
        /// trail crossing a chute stays continuous instead of stepping.
        /// </summary>
        void CarvePathsIntoLattice()
        {
            if (_pathList.Count == 0) return;

            int n = HeightResolution;
            for (int j = 0; j < n; j++)
            {
                float z = -_half + j * _step;
                for (int i = 0; i < n; i++)
                {
                    float x = -_half + i * _step;
                    var point = new Vector2(x, z);
                    float sumWeight = 0f;
                    float sumHeight = 0f;
                    float maxWeight = 0f;

                    for (int p = 0; p < _pathList.Count; p++)
                    {
                        MapPath path = _pathList[p];
                        float distance = DistanceToSegment(point, path.A, path.B, out float t);
                        float weight = PathWeight(distance, path);
                        if (weight <= 0f) continue;

                        float floor = Lerp(path.HeightA, path.HeightB, t);
                        sumWeight += weight;
                        sumHeight += weight * floor;
                        if (weight > maxWeight) maxWeight = weight;
                    }

                    if (maxWeight <= 0f) continue;
                    int index = j * n + i;
                    _lattice[index] = Lerp(_lattice[index], sumHeight / sumWeight, maxWeight);
                }
            }
        }

        void BlendPoiClearingsIntoLattice()
        {
            if (_poiList.Count == 0) return;

            // How strongly each pad owns this point: 1 inside its core, fading to 0
            // just beyond the rim. A pad's blend is suppressed inside another pad's
            // core, so every clearing stays perfectly flat even where blend rings overlap.
            float[] own = _ownScratch;
            int n = HeightResolution;
            for (int j = 0; j < n; j++)
            {
                float z = -_half + j * _step;
                for (int i = 0; i < n; i++)
                {
                    float x = -_half + i * _step;
                    float maxOwn = 0f;
                    for (int p = 0; p < _poiList.Count; p++)
                    {
                        PoiPlacement poi = _poiList[p];
                        float dx = x - poi.Position.x;
                        float dz = z - poi.Position.y;
                        float distance = Sqrt(dx * dx + dz * dz);
                        own[p] = 1f - SmoothStep(poi.Radius, poi.Radius + 2f, distance);
                        if (own[p] > maxOwn) maxOwn = own[p];
                    }

                    int index = j * n + i;
                    float h = _lattice[index];
                    for (int p = 0; p < _poiList.Count; p++)
                    {
                        PoiPlacement poi = _poiList[p];
                        float dx = x - poi.Position.x;
                        float dz = z - poi.Position.y;
                        float distance = Sqrt(dx * dx + dz * dz);
                        float outer = poi.Radius + _poiBlends[p];
                        if (distance >= outer) continue;

                        float suppress = 0f;
                        for (int q = 0; q < _poiList.Count; q++)
                            if (q != p && own[q] > suppress) suppress = own[q];

                        float weight = (1f - SmoothStep(poi.Radius, outer, distance)) * (1f - suppress);
                        if (weight <= 0f) continue;
                        h = Lerp(h, _poiHeights[p], weight);
                    }
                    _lattice[index] = h;
                }
            }
        }

        // ------------------------------------------------------------ heightmap

        /// <summary>Raw procedural height before terrace quantization and carving.</summary>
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

            // Outer cliff rim with a canyon trench just inside it. Kept low enough
            // that the arena reads as an open playground with a skyline, not a pit.
            h += SmoothStep(0.58f, 0.78f, rn) * 10f;
            h += SmoothStep(0.80f, 0.96f, rn) * 20f;
            h -= 4f * Bell(rn, 0.665f, 0.07f);

            // Keep the spawn pad level with the rest of the arena centre.
            return h * SmoothStep(3f, 20f, r);
        }

        /// <summary>
        /// Where a step face should read as a broad bank (+) or a tight riser (-).
        /// Low-frequency patches alternate, twelve radial sectors carve long ramps and
        /// chutes down the bowl, and the outer rim is pushed back toward sheer cliffs.
        /// The grade projection is what keeps every face climbable regardless.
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
        /// there are broad walkable inclines; negative means tighter risers.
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
            const float margin = 3f;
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

        /// <summary>Average of the built terrain around the clearing, so the flat pad meets its surroundings.</summary>
        float NaturalHeight(float x, float z, float radius)
        {
            float sum = SampleHeight(x, z);
            float rr = radius * 1.6f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * (float)Math.PI * 0.25f;
                sum += SampleHeight(x + Cos(a) * rr, z + Sin(a) * rr);
            }
            return sum / 9f;
        }

        int PoiIndex(string name)
        {
            for (int i = 0; i < _poiList.Count; i++)
                if (_poiList[i].Name == name) return i;
            return -1;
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

            // Trail heights are walkable along the edges, but two clearings that are
            // near each other without an edge can still demand an impossible wall
            // between their pads - settle every pair before the corridors are laid.
            for (int pass = 0; pass < 4; pass++)
            {
                RelaxTrailHeights();
                RelaxPoiHeights();
            }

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
        /// Relaxes every pad pair - not only trail edges - until no two clearings sit
        /// further apart in height than a walkable grade across the gap between their
        /// rims. Two pads with a big height gap and no trail between them are exactly
        /// the trap the final grade projection cannot fix: the ground between them
        /// would have to be both high and low at once.
        /// </summary>
        void RelaxPoiHeights()
        {
            for (int iteration = 0; iteration < 32; iteration++)
            {
                bool changed = false;
                for (int a = 0; a < _poiList.Count; a++)
                {
                    for (int b = a + 1; b < _poiList.Count; b++)
                    {
                        float dx = _poiList[a].Position.x - _poiList[b].Position.x;
                        float dz = _poiList[a].Position.y - _poiList[b].Position.y;
                        float gap = Sqrt(dx * dx + dz * dz) - _poiList[a].Radius - _poiList[b].Radius;
                        float limit = ProjectedGrade * (gap > 0f ? gap : 0f);
                        int indexA = (int)Math.Round(_poiHeights[a] / TerraceStep);
                        int indexB = (int)Math.Round(_poiHeights[b] / TerraceStep);
                        int allowedSteps = (int)Math.Floor(limit / TerraceStep);
                        int excessSteps = Math.Abs(indexA - indexB) - allowedSteps;
                        if (excessSteps <= 0) continue;

                        // Whole terrace steps only: the pad grid is quantized, so a
                        // sub-step correction would just round back to where it was.
                        int high = indexA >= indexB ? a : b;
                        int low = indexA >= indexB ? b : a;
                        int highIndex = Math.Max(indexA, indexB);
                        int lowIndex = Math.Min(indexA, indexB);
                        int highMove = (excessSteps + 1) / 2;
                        int lowMove = excessSteps / 2;
                        if (high == 0) { lowMove = excessSteps; highMove = 0; }
                        else if (low == 0) { highMove = excessSteps; lowMove = 0; }
                        _poiHeights[high] = (highIndex - highMove) * TerraceStep;
                        _poiHeights[low] = (lowIndex + lowMove) * TerraceStep;
                        changed = true;
                    }
                }
                if (!changed) break;
            }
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

                float heightA = SampleHeight(a.x, a.y);
                float heightB = SampleHeight(b.x, b.y);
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
