using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Core
{
    /// <summary>One named point of interest: a flat plaza on the remixed master map.</summary>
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
    /// Everything that makes one run's world different: the whole-map dihedral
    /// transform, the shuffled order of the eight outer sectors and each slot's own
    /// rotation/mirror transform.
    /// </summary>
    public struct RemixConfig
    {
        public int RunSeed;
        public int WholeMapRotation;
        public bool MirrorX;
        public bool MirrorZ;
        public int[] OuterSectorPermutation;
        public int[] SectorTransforms;

        /// <summary>
        /// Per-slot rotation in 90-degree counter-clockwise quarters (0-3), decoded from
        /// <see cref="SectorTransforms"/>. Index 4 is the hub slot.
        /// </summary>
        public int[] SectorRotations
        {
            get
            {
                var rotations = new int[9];
                for (int i = 0; i < 9; i++) rotations[i] = SectorTransforms[i] & 3;
                return rotations;
            }
        }

        /// <summary>Human-readable one-liner used by the probes and the run report.</summary>
        public string Describe()
        {
            return "seed=" + RunSeed +
                   " rot=" + (WholeMapRotation * 90) + "deg" +
                   " mirrorX=" + MirrorX + " mirrorZ=" + MirrorZ +
                   " sectors=[" + string.Join(",", OuterSectorPermutation) + "]" +
                   " transforms=[" + string.Join(",", SectorTransforms) + "]";
        }
    }

    /// <summary>
    /// The master-map remix engine. One curated 3x3 master map of hand-sculpted
    /// low-poly sectors is remixed per run: the whole map is rotated/mirrored, the
    /// eight outer sectors are shuffled and each sector is rotated/mirrored in place.
    /// Because every sector edge eases to the same canonical seam height, every
    /// remix stitches with an exact seam. Heights are sampled on a 3.5-unit coarse
    /// grid (121x121 vertices) and interpolated over the same triangle diagonal the
    /// chunk mesh uses, so SampleHeight matches the rendered surface and collider.
    /// </summary>
    public sealed class GenerativeMapBuilder
    {
        /// <summary>Side length of the square arena in world units.</summary>
        public const float DefaultWorldSize = 420f;

        /// <summary>Low-poly vertex spacing.</summary>
        public const float GridStep = 3.5f;

        /// <summary>Quads per side of the whole world (120 x 3.5 = 420).</summary>
        public const int QuadsPerSide = 120;

        /// <summary>Vertices per side (121).</summary>
        public const int VerticesPerSide = 121;

        /// <summary>Sectors per side of the master grid.</summary>
        public const int SectorsPerSide = 3;

        /// <summary>Walkable rise between adjacent grid vertices (30 degrees over one 3.5-unit step).</summary>
        public const float MaxWalkRise = 0.577f * GridStep;

        /// <summary>Playable radius before the border mountain ring.</summary>
        public const float PlayableRadius = 190f;

        /// <summary>Slot order of the eight outer sectors: clockwise from the top-left.</summary>
        static readonly int[] OuterSlotOrder = { 0, 1, 2, 5, 8, 7, 6, 3 };

        /// <summary>World size in units.</summary>
        public float WorldSize;

        /// <summary>Run seed this map was remixed from.</summary>
        public int Seed;

        /// <summary>The remix applied to the master map.</summary>
        public RemixConfig Config;

        /// <summary>Flat plazas in this run's world, Spawn first.</summary>
        public IReadOnlyList<PoiPlacement> Pois;

        readonly float[] _heights = new float[VerticesPerSide * VerticesPerSide];
        readonly List<PoiPlacement> _poiList = new List<PoiPlacement>();
        readonly List<float> _poiHeights = new List<float>();
        float _half;

        public GenerativeMapBuilder(int seed)
        {
            Seed = seed;
            WorldSize = DefaultWorldSize;
            _half = WorldSize * 0.5f;
            Config = BuildRemix(seed);
            BuildHeightGrid();
            BuildPois();
            RepairConnectivity();
            Pois = _poiList.AsReadOnly();
        }

        // ------------------------------------------------------------- remix

        static RemixConfig BuildRemix(int seed)
        {
            uint state = unchecked((uint)seed * 747796405u + 2891336453u);
            int Next(int max)
            {
                unchecked { state = state * 1664525u + 1013904223u; }
                return max <= 1 ? 0 : (int)((state >> 8) % (uint)max);
            }

            var permutation = new int[8];
            for (int i = 0; i < 8; i++) permutation[i] = i + 1;
            for (int i = 7; i > 0; i--)
            {
                int j = Next(i + 1);
                (permutation[i], permutation[j]) = (permutation[j], permutation[i]);
            }

            var transforms = new int[9];
            for (int i = 0; i < 9; i++) transforms[i] = Next(8);

            return new RemixConfig
            {
                RunSeed = seed,
                WholeMapRotation = Next(4),
                MirrorX = Next(2) == 1,
                MirrorZ = Next(2) == 1,
                OuterSectorPermutation = permutation,
                SectorTransforms = transforms
            };
        }

        /// <summary>Rotates a point by a number of 90-degree counter-clockwise quarters.</summary>
        static Vector2 RotateQuarter(Vector2 point, int quarters)
        {
            quarters &= 3;
            for (int i = 0; i < quarters; i++) point = new Vector2(-point.y, point.x);
            return point;
        }

        static Vector2 RotateQuarterInverse(Vector2 point, int quarters)
        {
            return RotateQuarter(point, (4 - (quarters & 3)) & 3);
        }

        /// <summary>Master-map coordinates to world coordinates (whole-map dihedral transform).</summary>
        public Vector2 MasterToWorld(Vector2 master)
        {
            Vector2 point = RotateQuarter(master, Config.WholeMapRotation);
            if (Config.MirrorX) point.x = -point.x;
            if (Config.MirrorZ) point.y = -point.y;
            return point;
        }

        /// <summary>World coordinates back to master-map coordinates.</summary>
        public Vector2 WorldToMaster(Vector2 world)
        {
            Vector2 point = world;
            if (Config.MirrorX) point.x = -point.x;
            if (Config.MirrorZ) point.y = -point.y;
            return RotateQuarterInverse(point, Config.WholeMapRotation);
        }

        static Vector2 SourceToSlot(Vector2 source, int transform)
        {
            int rotation = transform & 3;
            Vector2 point = transform >= 4 ? new Vector2(-source.x, source.y) : source;
            return RotateQuarter(point, rotation);
        }

        static Vector2 SlotToSource(Vector2 slot, int transform)
        {
            int rotation = transform & 3;
            Vector2 point = RotateQuarterInverse(slot, rotation);
            if (transform >= 4) point.x = -point.x;
            return point;
        }

        Vector2 SlotCenter(int sx, int sz)
        {
            return new Vector2(-_half + (sx + 0.5f) * MasterMapSectors.SectorSize,
                               -_half + (sz + 0.5f) * MasterMapSectors.SectorSize);
        }

        int OuterIndex(int slot)
        {
            for (int i = 0; i < OuterSlotOrder.Length; i++)
                if (OuterSlotOrder[i] == slot) return i;
            return 0;
        }

        /// <summary>World point to slot coordinates, source sector and its transform.</summary>
        void Locate(Vector2 world, out int sx, out int sz, out float lu, out float lv,
                    out int source, out int transform)
        {
            Vector2 master = WorldToMaster(world);
            float size = MasterMapSectors.SectorSize;
            int rawX = (int)Mathf.Floor((master.x + _half) / size);
            int rawZ = (int)Mathf.Floor((master.y + _half) / size);
            sx = rawX < 0 ? 0 : rawX > 2 ? 2 : rawX;
            sz = rawZ < 0 ? 0 : rawZ > 2 ? 2 : rawZ;

            Vector2 center = SlotCenter(sx, sz);
            lu = master.x - center.x;
            lv = master.y - center.y;

            int slot = sz * 3 + sx;
            if (slot == 4)
            {
                source = 0;
            }
            else
            {
                source = Config.OuterSectorPermutation[OuterIndex(slot)];
            }
            transform = Config.SectorTransforms[slot];
        }

        /// <summary>Source-sector id and local coords for a world point.</summary>
        public int SourceSectorAt(float x, float z)
        {
            Locate(new Vector2(x, z), out _, out _, out _, out _, out int source, out _);
            return source;
        }

        // ------------------------------------------------------------ heights

        /// <summary>Scattered height of the master map before the border ring.</summary>
        float MasterHeight(float mx, float mz)
        {
            Locate(new Vector2(mx, mz), out _, out _, out float lu, out float lv,
                out int source, out int transform);

            Vector2 local = SlotToSource(new Vector2(lu, lv), transform);
            MasterMapSectors.Sector sector = MasterMapSectors.All[source];

            float h = sector.Shape(local.x, local.y);
            h *= MasterMapSectors.SeamBlend(lu, lv);
            return ApplyPads(source, local, h);
        }

        /// <summary>Final world height, including the sculpted border mountain ring.</summary>
        float EvaluateWorld(float x, float z)
        {
            Locate(new Vector2(x, z), out _, out _, out float lu, out float lv, out int source, out int transform);
            float h = MasterHeight(x, z);

            float edge = Mathf.Min(_half - Mathf.Abs(x), _half - Mathf.Abs(z));
            float ring = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge - 8f) / 24f));
            if (ring > 0f)
            {
                float n = MountainNoise(x, z);
                float rise = ring * (18f + 5f * n);
                // Stepped rim: quantise the rise into 5-unit slabs so the border reads as
                // stacked cliff terraces like the reference instead of one smooth ramp.
                float terraced = Mathf.Round(rise / 5f) * 5f;
                h += Mathf.Lerp(rise, terraced, ring * 0.7f);
            }

            // Plazas win over the border ring, so a pad at the mountain foot stays flat.
            Vector2 local = SlotToSource(new Vector2(lu, lv), transform);
            return ApplyPads(source, local, h);
        }

        /// <summary>Blends flat plaza pads over a height, in source-sector local space.</summary>
        float ApplyPads(int source, Vector2 local, float h)
        {
            MasterMapSectors.Sector sector = MasterMapSectors.All[source];
            for (int i = 0; i < sector.Pads.Length; i++)
            {
                MasterMapSectors.Pad pad = sector.Pads[i];
                float dx = local.x - pad.Local.x;
                float dz = local.y - pad.Local.y;
                float distance = Mathf.Sqrt(dx * dx + dz * dz);
                float weight = 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((distance - pad.Radius) / 6f));
                if (weight > 0f) h = Mathf.Lerp(h, pad.Height, weight);
            }
            return h;
        }

        static float MountainNoise(float x, float z)
        {
            float n = 0.5f * Mathf.Sin(x * 0.031f + z * 0.017f)
                      + 0.3f * Mathf.Sin(x * 0.011f - z * 0.043f + 1.7f)
                      + 0.2f * Mathf.Cos(x * 0.057f + z * 0.023f + 4.1f);
            return 0.5f + 0.5f * n;
        }

        void BuildHeightGrid()
        {
            for (int j = 0; j < VerticesPerSide; j++)
            {
                float z = -_half + j * GridStep;
                for (int i = 0; i < VerticesPerSide; i++)
                {
                    float x = -_half + i * GridStep;
                    _heights[j * VerticesPerSide + i] = EvaluateWorld(x, z);
                }
            }
        }

        /// <summary>
        /// Height at a world position, interpolated over the same triangle diagonal as
        /// the chunk mesh (00-11), so it matches the rendered surface exactly.
        /// </summary>
        public float SampleHeight(float x, float z)
        {
            float gx = (x + _half) / GridStep;
            float gz = (z + _half) / GridStep;
            int i = (int)Mathf.Floor(gx);
            int j = (int)Mathf.Floor(gz);
            if (i < 0) i = 0; else if (i > QuadsPerSide - 1) i = QuadsPerSide - 1;
            if (j < 0) j = 0; else if (j > QuadsPerSide - 1) j = QuadsPerSide - 1;

            float tx = Mathf.Clamp01(gx - i);
            float tz = Mathf.Clamp01(gz - j);

            int index = j * VerticesPerSide + i;
            float h00 = _heights[index];
            float h10 = _heights[index + 1];
            float h01 = _heights[index + VerticesPerSide];
            float h11 = _heights[index + VerticesPerSide + 1];

            if (tx >= tz)
                return h00 + (h10 - h00) * tx + (h11 - h10) * tz;
            return h00 + (h11 - h01) * tx + (h01 - h00) * tz;
        }

        /// <summary>Normal of the exact sampled triangle.</summary>
        public Vector3 SampleNormal(float x, float z)
        {
            float gx = (x + _half) / GridStep;
            float gz = (z + _half) / GridStep;
            int i = (int)Mathf.Floor(gx);
            int j = (int)Mathf.Floor(gz);
            if (i < 0) i = 0; else if (i > QuadsPerSide - 1) i = QuadsPerSide - 1;
            if (j < 0) j = 0; else if (j > QuadsPerSide - 1) j = QuadsPerSide - 1;

            float tx = Mathf.Clamp01(gx - i);
            float tz = Mathf.Clamp01(gz - j);
            int index = j * VerticesPerSide + i;
            float h00 = _heights[index];
            float h10 = _heights[index + 1];
            float h01 = _heights[index + VerticesPerSide];
            float h11 = _heights[index + VerticesPerSide + 1];

            float dhdx, dhdz;
            if (tx >= tz)
            {
                dhdx = h10 - h00;
                dhdz = h11 - h10;
            }
            else
            {
                dhdx = h11 - h01;
                dhdz = h01 - h00;
            }

            float sx = dhdx / GridStep;
            float sz = dhdz / GridStep;
            float inv = 1f / Mathf.Sqrt(sx * sx + 1f + sz * sz);
            return new Vector3(-sx * inv, inv, -sz * inv);
        }

        /// <summary>Height at a grid vertex.</summary>
        public float VertexHeight(int i, int j)
        {
            return _heights[j * VerticesPerSide + i];
        }

        // --------------------------------------------------------------- POIs

        void BuildPois()
        {
            var pads = new List<(Vector2 Position, float Radius, int Slot)>();
            for (int sz = 0; sz < SectorsPerSide; sz++)
            {
                for (int sx = 0; sx < SectorsPerSide; sx++)
                {
                    int slot = sz * 3 + sx;
                    int source = slot == 4 ? 0 : Config.OuterSectorPermutation[OuterIndex(slot)];
                    int transform = Config.SectorTransforms[slot];
                    Vector2 center = SlotCenter(sx, sz);
                    MasterMapSectors.Sector sector = MasterMapSectors.All[source];
                    foreach (MasterMapSectors.Pad pad in sector.Pads)
                    {
                        Vector2 slotLocal = SourceToSlot(pad.Local, transform);
                        Vector2 master = center + slotLocal;
                        Vector2 world = MasterToWorld(master);
                        pads.Add((world, pad.Radius, slot));
                    }
                }
            }

            // Spawn is always the hub's central plaza at the world origin.
            int spawnIndex = 0;
            float best = float.MaxValue;
            for (int i = 0; i < pads.Count; i++)
            {
                float d = pads[i].Position.sqrMagnitude;
                if (pads[i].Slot == 4 && d < best) { best = d; spawnIndex = i; }
            }

            var remaining = new List<int>();
            for (int i = 0; i < pads.Count; i++) if (i != spawnIndex) remaining.Add(i);

            // Boss goes to the farthest plaza so it is a real journey from spawn.
            int bossIndex = remaining[0];
            float farthest = -1f;
            foreach (int index in remaining)
            {
                float d = Vector2.Distance(pads[index].Position, pads[spawnIndex].Position);
                if (d > farthest) { farthest = d; bossIndex = index; }
            }
            remaining.Remove(bossIndex);

            Shuffle(remaining);
            int shops = Mathf.Min(5, remaining.Count);
            var shopIndices = new List<int>();
            for (int i = 0; i < shops; i++)
            {
                shopIndices.Add(remaining[i]);
            }
            for (int i = shops - 1; i >= 0; i--) remaining.RemoveAt(i);

            _poiList.Add(new PoiPlacement("Spawn", pads[spawnIndex].Position, pads[spawnIndex].Radius));
            _poiList.Add(new PoiPlacement("BossPortal", pads[bossIndex].Position, pads[bossIndex].Radius));
            for (int i = 0; i < shopIndices.Count; i++)
                _poiList.Add(new PoiPlacement("ShopCamp" + (i + 1), pads[shopIndices[i]].Position, pads[shopIndices[i]].Radius));
            for (int i = 0; i < remaining.Count; i++)
                _poiList.Add(new PoiPlacement("ShrinePad" + (i + 1), pads[remaining[i]].Position, pads[remaining[i]].Radius));

            foreach (PoiPlacement poi in _poiList) _poiHeights.Add(SampleHeight(poi.Position.x, poi.Position.y));
        }

        void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _remixRandom.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        System.Random _remixRandom
        {
            get
            {
                if (_remixRng == null) _remixRng = new System.Random(Seed * 486187739 + 12345);
                return _remixRng;
            }
        }

        System.Random _remixRng;

        /// <summary>The named plaza, or the origin when the map has no such pad.</summary>
        public PoiPlacement Poi(string name)
        {
            foreach (PoiPlacement poi in _poiList)
                if (poi.Name == name) return poi;
            return default;
        }

        // --------------------------------------------------------------- roads

        /// <summary>
        /// Worn-trail strength at a position: the flat road valleys along sector
        /// borders plus each sector's curated internal roads.
        /// </summary>
        public float PathInfluence(float x, float z)
        {
            Vector2 world = new Vector2(x, z);
            Vector2 master = WorldToMaster(world);

            float domain = MasterMapSectors.SectorSize * 0.5f; // 70
            float borderDistance = Mathf.Min(
                Mathf.Abs(Mathf.Abs(master.x) - domain),
                Mathf.Abs(Mathf.Abs(master.y) - domain));
            float border = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((borderDistance - 2f) / 4f));

            Locate(world, out _, out _, out float lu, out float lv, out int source, out int transform);
            Vector2 local = SlotToSource(new Vector2(lu, lv), transform);
            MasterMapSectors.Sector sector = MasterMapSectors.All[source];
            float best = border;
            foreach (MasterMapSectors.Road road in sector.Roads)
            {
                float distance = DistanceToSegment(new Vector2(local.x, local.y), road.A, road.B);
                float weight = 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((distance - road.HalfWidth) / 2.5f));
                if (weight > best) best = weight;
            }
            return best;
        }

        static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq <= 0.0001f) return (point - a).magnitude;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSq);
            return (point - (a + ab * t)).magnitude;
        }

        // --------------------------------------------------------- connectivity

        /// <summary>True when every POI plaza can be walked to from the spawn.</summary>
        public bool AllPoisReachable()
        {
            bool[] reachable = FloodFillFromSpawn();
            foreach (PoiPlacement poi in _poiList)
            {
                if (!reachable[VertexIndex(poi.Position.x, poi.Position.y)]) return false;
            }
            return true;
        }

        /// <summary>Fraction of the playable disc reachable on foot from the spawn.</summary>
        public float ReachableFraction()
        {
            bool[] reachable = FloodFillFromSpawn();
            int inside = 0;
            int hit = 0;
            for (int j = 0; j < VerticesPerSide; j++)
            {
                for (int i = 0; i < VerticesPerSide; i++)
                {
                    float x = -_half + i * GridStep;
                    float z = -_half + j * GridStep;
                    if (x * x + z * z > PlayableRadius * PlayableRadius) continue;
                    inside++;
                    if (reachable[j * VerticesPerSide + i]) hit++;
                }
            }
            return inside > 0 ? (float)hit / inside : 0f;
        }

        int VertexIndex(float x, float z)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt((x + _half) / GridStep), 0, VerticesPerSide - 1);
            int j = Mathf.Clamp(Mathf.RoundToInt((z + _half) / GridStep), 0, VerticesPerSide - 1);
            return j * VerticesPerSide + i;
        }

        bool[] FloodFillFromSpawn()
        {
            var reachable = new bool[VerticesPerSide * VerticesPerSide];
            var queue = new Queue<int>();
            int start = (VerticesPerSide / 2) * VerticesPerSide + VerticesPerSide / 2;
            reachable[start] = true;
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                int index = queue.Dequeue();
                int i = index % VerticesPerSide;
                int j = index / VerticesPerSide;
                float h = _heights[index];

                for (int d = 0; d < 4; d++)
                {
                    int ni = i + (d == 0 ? 1 : d == 1 ? -1 : 0);
                    int nj = j + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (ni < 0 || nj < 0 || ni >= VerticesPerSide || nj >= VerticesPerSide) continue;
                    int nIndex = nj * VerticesPerSide + ni;
                    if (reachable[nIndex]) continue;
                    if (Mathf.Abs(_heights[nIndex] - h) > MaxWalkRise) continue;
                    reachable[nIndex] = true;
                    queue.Enqueue(nIndex);
                }
            }
            return reachable;
        }

        /// <summary>
        /// Guarantees every POI is walkable from spawn: an isolated plaza gets a graded
        /// corridor to the nearest reachable vertex, and (only when the natural height
        /// gap is too steep for 30-degree walking) the plaza itself is eased to a height
        /// the corridor can reach. Deterministic and applied to the vertex grid only.
        /// </summary>
        void RepairConnectivity()
        {
            for (int attempt = 0; attempt < 14; attempt++)
            {
                bool[] reachable = FloodFillFromSpawn();
                int bad = -1;
                for (int i = 0; i < _poiList.Count; i++)
                {
                    if (!reachable[VertexIndex(_poiList[i].Position.x, _poiList[i].Position.y)]) { bad = i; break; }
                }
                if (bad < 0) return;

                PoiPlacement poi = _poiList[bad];
                float padHeight = _poiHeights[bad];

                int bestVertex = -1;
                float bestDistance = float.MaxValue;
                for (int index = 0; index < reachable.Length; index++)
                {
                    if (!reachable[index]) continue;
                    int i = index % VerticesPerSide;
                    int j = index / VerticesPerSide;
                    float x = -_half + i * GridStep;
                    float z = -_half + j * GridStep;
                    float d = (x - poi.Position.x) * (x - poi.Position.x) + (z - poi.Position.y) * (z - poi.Position.y);
                    if (d < bestDistance) { bestDistance = d; bestVertex = index; }
                }
                if (bestVertex < 0) return;

                int bx = bestVertex % VerticesPerSide;
                int bz = bestVertex / VerticesPerSide;
                float targetX = -_half + bx * GridStep;
                float targetZ = -_half + bz * GridStep;
                float targetHeight = _heights[bestVertex];

                float distance = Mathf.Sqrt(bestDistance);
                float allowed = 0.577f * Mathf.Max(1f, distance);
                if (Mathf.Abs(padHeight - targetHeight) > allowed)
                {
                    padHeight = targetHeight + Mathf.Sign(padHeight - targetHeight) * allowed;
                    _poiHeights[bad] = padHeight;
                    FlattenPad(poi, padHeight);
                }

                CarveCorridor(poi.Position, padHeight, new Vector2(targetX, targetZ), targetHeight, poi.Radius);
            }
        }

        void FlattenPad(PoiPlacement poi, float height)
        {
            int minI = Mathf.Clamp(Mathf.FloorToInt((poi.Position.x - poi.Radius - 7f + _half) / GridStep), 0, VerticesPerSide - 1);
            int maxI = Mathf.Clamp(Mathf.CeilToInt((poi.Position.x + poi.Radius + 7f + _half) / GridStep), 0, VerticesPerSide - 1);
            int minJ = Mathf.Clamp(Mathf.FloorToInt((poi.Position.y - poi.Radius - 7f + _half) / GridStep), 0, VerticesPerSide - 1);
            int maxJ = Mathf.Clamp(Mathf.CeilToInt((poi.Position.y + poi.Radius + 7f + _half) / GridStep), 0, VerticesPerSide - 1);

            for (int j = minJ; j <= maxJ; j++)
            {
                for (int i = minI; i <= maxI; i++)
                {
                    float x = -_half + i * GridStep;
                    float z = -_half + j * GridStep;
                    float d = Vector2.Distance(new Vector2(x, z), poi.Position);
                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - poi.Radius) / 7f));
                    if (w <= 0f) continue;
                    int index = j * VerticesPerSide + i;
                    _heights[index] = Mathf.Lerp(_heights[index], height, w);
                }
            }
        }

        void CarveCorridor(Vector2 from, float fromHeight, Vector2 to, float toHeight, float flatRadius)
        {
            float length = Vector2.Distance(from, to);
            if (length < 0.01f) return;
            const float corridorHalfWidth = 5f;

            int minI = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(from.x, to.x) - corridorHalfWidth + _half) / GridStep), 0, VerticesPerSide - 1);
            int maxI = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(from.x, to.x) + corridorHalfWidth + _half) / GridStep), 0, VerticesPerSide - 1);
            int minJ = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(from.y, to.y) - corridorHalfWidth + _half) / GridStep), 0, VerticesPerSide - 1);
            int maxJ = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(from.y, to.y) + corridorHalfWidth + _half) / GridStep), 0, VerticesPerSide - 1);

            for (int j = minJ; j <= maxJ; j++)
            {
                for (int i = minI; i <= maxI; i++)
                {
                    float x = -_half + i * GridStep;
                    float z = -_half + j * GridStep;
                    var point = new Vector2(x, z);

                    // Never carve through the plaza itself - it must stay flat.
                    if (Vector2.Distance(point, from) < flatRadius + 1f) continue;

                    Vector2 ab = to - from;
                    float t = Mathf.Clamp01(Vector2.Dot(point - from, ab) / ab.sqrMagnitude);
                    Vector2 closest = from + ab * t;
                    float distance = Vector2.Distance(point, closest);
                    if (distance > corridorHalfWidth) continue;

                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((distance - 2f) / (corridorHalfWidth - 2f)));
                    float along = Vector2.Distance(point, from);
                    float rampT = Mathf.Clamp01((along - flatRadius) / Mathf.Max(1f, length - flatRadius));
                    float target = Mathf.Lerp(fromHeight, toHeight, rampT);
                    int index = j * VerticesPerSide + i;
                    _heights[index] = Mathf.Lerp(_heights[index], target, w);
                }
            }
        }
    }
}
