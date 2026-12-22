using System.Collections.Generic;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiftSurvivors.Visuals
{
    public enum BiomeId
    {
        VerdantRuins,
        CrystalCanyon,
        AshenWastes,
        Desert,
        /// <summary>Contract spelling for <see cref="VerdantRuins"/>; mapped in <see cref="TerrainBuilder.SetBiome"/>.</summary>
        Forest
    }

    /// <summary>
    /// Builds the visible 420x420 low-poly Megabonk world from the remixed
    /// <see cref="GenerativeMapBuilder"/>: one flat-shaded chunk mesh per master sector
    /// (9 chunks, 3.5-unit facets), with slope-based materials - vibrant grass/sand on
    /// walkable ground, worn dirt trails on the road network, and chunky pixel rock on
    /// steep flanks - plus world-scaled UVs that never stretch. Every chunk carries its
    /// own MeshCollider built from the exact same vertices the height sampler uses.
    /// </summary>
    public sealed class TerrainBuilder : MonoBehaviour
    {
        /// <summary>One chunk mesh per master sector (3x3).</summary>
        public const int ChunkCountTarget = 9;

        const float GroundTileSize = 9f;
        const float RockTileSize = 5f;
        const int MaxPropClusters = 360;

        enum PropKind
        {
            Pine,
            Cactus,
            Rock,
            Ruin,
            Flower,
            Crystal,
            Brush,
            DeadTree
        }

        enum TerrainLayer
        {
            Ground = 0,
            Path = 1,
            Rock = 2
        }

        public BiomeId Biome { get; private set; } = BiomeId.VerdantRuins;

        readonly List<GameObject> _chunks = new List<GameObject>();
        Material[] _terrainMaterials;
        System.Random _rng;
        Material _pineMaterial;
        Material _canopyDarkMaterial;
        Material _rockMaterial;
        Material _ruinMaterial;
        Material _flowerMaterialA;
        Material _flowerMaterialB;
        Material _brushMaterial;
        Material _cactusMaterial;
        Material _crystalMaterialA;
        Material _crystalMaterialB;
        Material _deadWoodMaterial;
        Material _mistMaterial;
        Material _shaftMaterial;

        /// <summary>Number of sector chunk meshes built for the current world.</summary>
        public int ChunkCount => _chunks.Count;

        bool _rebuilding;
        bool _subscribed;

        void SubscribeRebuilt()
        {
            if (_subscribed) return;
            TerrainField.Rebuilt += OnTerrainFieldRebuilt;
            _subscribed = true;
        }

        void UnsubscribeRebuilt()
        {
            if (!_subscribed) return;
            TerrainField.Rebuilt -= OnTerrainFieldRebuilt;
            _subscribed = false;
        }

        void OnEnable()
        {
            SubscribeRebuilt();
        }

        void OnDisable()
        {
            UnsubscribeRebuilt();
        }

        void OnDestroy()
        {
            UnsubscribeRebuilt();
        }

        void OnTerrainFieldRebuilt(int seed)
        {
            if (this == null || gameObject == null)
            {
                UnsubscribeRebuilt();
                return;
            }
            if (_rebuilding) return;
            RebuildFromField();
        }

        public static TerrainBuilder Create(Transform parent)
        {
            var go = new GameObject("World");
            go.transform.SetParent(parent, false);
            var builder = go.AddComponent<TerrainBuilder>();
            builder.SubscribeRebuilt();
            builder.Build();
            return builder;
        }

        /// <summary>Rebuilds the world dressing in a biome on the current map.</summary>
        public void SetBiome(BiomeId biome)
        {
            if (biome == BiomeId.Forest) biome = BiomeId.VerdantRuins; // contract alias
            if (biome == Biome && transform.childCount > 0) return;
            Biome = biome;
            ClearChildren();
            Build();
        }

        /// <summary>Rebuilds the chunk meshes and props after <see cref="TerrainField.Rebuild"/> changed the map.</summary>
        public void RebuildFromField()
        {
            if (_rebuilding) return;
            _rebuilding = true;
            try
            {
                ClearChildren();
                Build();
            }
            finally
            {
                _rebuilding = false;
            }
        }

        void ClearChildren()
        {
            _chunks.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject go = transform.GetChild(i).gameObject;
                MeshCollider mc = go.GetComponent<MeshCollider>();
                if (mc != null) mc.enabled = false;
                go.SetActive(false);
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
        }

        void Build()
        {
            unchecked { _rng = new System.Random(TerrainField.CurrentSeed * 486187739 + (int)Biome * 7919); }
            ResetMaterialCache();
            BuildChunks();
            ScatterProps();
            ApplyAtmosphere();
            ApplySunLight();
        }

        void ResetMaterialCache()
        {
            _terrainMaterials = null;
            _pineMaterial = null;
            _canopyDarkMaterial = null;
            _rockMaterial = null;
            _ruinMaterial = null;
            _flowerMaterialA = null;
            _flowerMaterialB = null;
            _brushMaterial = null;
            _cactusMaterial = null;
            _crystalMaterialA = null;
            _crystalMaterialB = null;
            _deadWoodMaterial = null;
            _mistMaterial = null;
            _shaftMaterial = null;
        }

        // --------------------------------------------------------------- biome

        string GroundTexture
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return "tex_sand";
                    case BiomeId.CrystalCanyon:
                    case BiomeId.AshenWastes: return "tex_basalt";
                    default: return "tex_moss_ground";
                }
            }
        }

        string AccentTexture
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return "tex_sandstone";
                    case BiomeId.CrystalCanyon: return "tex_crystal";
                    default: return "tex_dirt_path";
                }
            }
        }

        string CliffTexture
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return "tex_sandstone";
                    case BiomeId.AshenWastes: return "tex_basalt";
                    case BiomeId.CrystalCanyon: return "tex_cliff";
                    default: return "tex_cliff_earth";
                }
            }
        }

        Color GroundTint
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return new Color(1f, 0.92f, 0.72f);
                    case BiomeId.CrystalCanyon: return new Color(0.84f, 0.76f, 0.98f);
                    case BiomeId.AshenWastes: return new Color(0.90f, 0.78f, 0.72f);
                    default: return new Color(0.92f, 0.96f, 0.78f);
                }
            }
        }

        Color AccentTint
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return new Color(0.92f, 0.74f, 0.52f);
                    case BiomeId.CrystalCanyon: return new Color(0.90f, 0.70f, 0.98f);
                    default: return new Color(0.78f, 0.60f, 0.38f);
                }
            }
        }

        Color CliffTint
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return new Color(0.96f, 0.76f, 0.54f);
                    case BiomeId.CrystalCanyon: return new Color(0.86f, 0.76f, 1f);
                    case BiomeId.AshenWastes: return new Color(0.92f, 0.74f, 0.68f);
                    default: return new Color(0.76f, 0.62f, 0.46f);
                }
            }
        }

        /// <summary>Vertex colour the grass fades into as a slope turns to rock.</summary>
        Color RockVertexTint
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return new Color(0.78f, 0.62f, 0.48f);
                    case BiomeId.CrystalCanyon: return new Color(0.72f, 0.62f, 0.88f);
                    case BiomeId.AshenWastes: return new Color(0.70f, 0.58f, 0.56f);
                    default: return new Color(0.58f, 0.50f, 0.38f);
                }
            }
        }

        // ---------------------------------------------------------------- mesh

        void BuildChunks()
        {
            GenerativeMapBuilder map = TerrainField.Current;
            int verticesPerSide = GenerativeMapBuilder.VerticesPerSide;
            int quadsPerSector = GenerativeMapBuilder.QuadsPerSide / GenerativeMapBuilder.SectorsPerSide; // 40
            float step = GenerativeMapBuilder.GridStep;
            float half = map.WorldSize * 0.5f;

            _terrainMaterials = new[]
            {
                TexturedMaterial(GroundTexture, GroundTint, 0.12f, GroundTileSize),
                TexturedMaterial(AccentTexture, AccentTint, 0.10f, GroundTileSize),
                TexturedMaterial(CliffTexture, CliffTint, 0.08f, RockTileSize)
            };

            for (int sectorZ = 0; sectorZ < GenerativeMapBuilder.SectorsPerSide; sectorZ++)
            {
                for (int sectorX = 0; sectorX < GenerativeMapBuilder.SectorsPerSide; sectorX++)
                {
                    var go = new GameObject($"Sector_{sectorX}_{sectorZ}");
                    go.transform.SetParent(transform, false);
                    _chunks.Add(go);

                    Mesh mesh = BuildSectorMesh(map, sectorX * quadsPerSector, sectorZ * quadsPerSector,
                        quadsPerSector, step, half, verticesPerSide);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = _terrainMaterials;
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            }
            Physics.SyncTransforms();
        }

        /// <summary>Builds one sector's flat-shaded low-poly mesh from the shared vertex grid.</summary>
        Mesh BuildSectorMesh(GenerativeMapBuilder map, int startX, int startZ, int quads,
                             float step, float half, int verticesPerSide)
        {
            var buckets = new[]
            {
                new MeshBucket(), new MeshBucket(), new MeshBucket()
            };

            for (int j = startZ; j < startZ + quads; j++)
            {
                float z0 = -half + j * step;
                float z1 = z0 + step;
                for (int i = startX; i < startX + quads; i++)
                {
                    float x0 = -half + i * step;
                    float x1 = x0 + step;

                    float h00 = map.VertexHeight(i, j);
                    float h10 = map.VertexHeight(i + 1, j);
                    float h01 = map.VertexHeight(i, j + 1);
                    float h11 = map.VertexHeight(i + 1, j + 1);

                    var v00 = new Vector3(x0, h00, z0);
                    var v10 = new Vector3(x1, h10, z0);
                    var v01 = new Vector3(x0, h01, z1);
                    var v11 = new Vector3(x1, h11, z1);

                    // Same diagonal (00-11) as SampleHeight: tx >= tz is the 00/10/11 triangle.
                    AddTerrainTriangle(buckets, v00, v11, v10);
                    AddTerrainTriangle(buckets, v00, v01, v11);
                }
            }

            var mesh = new Mesh { name = "Sector" };
            mesh.indexFormat = IndexFormat.UInt16;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var indices = new List<int>[buckets.Length];

            for (int b = 0; b < buckets.Length; b++)
            {
                indices[b] = new List<int>();
                MeshBucket bucket = buckets[b];
                int offset = vertices.Count;
                vertices.AddRange(bucket.Vertices);
                normals.AddRange(bucket.Normals);
                uvs.AddRange(bucket.Uvs);
                colors.AddRange(bucket.Colors);
                for (int v = 0; v < bucket.Vertices.Count; v++) indices[b].Add(offset + v);
            }

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.subMeshCount = buckets.Length;
            for (int b = 0; b < buckets.Length; b++) mesh.SetTriangles(indices[b], b);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Classifies one triangle by slope and path influence, then emits it with
        /// flat-shaded normals, dominant-axis world UVs (no stretching) and slope
        /// blended vertex colours.
        /// </summary>
        void AddTerrainTriangle(MeshBucket[] buckets, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (normal.y < 0f) normal = -normal;

            float slope = Mathf.Acos(Mathf.Clamp01(normal.y)) * Mathf.Rad2Deg;
            Vector3 center = (a + b + c) / 3f;
            float path = TerrainField.Current.PathInfluence(center.x, center.z);

            TerrainLayer layer;
            if (slope >= 28f) layer = TerrainLayer.Rock;
            else if (path > 0.45f) layer = TerrainLayer.Path;
            else layer = TerrainLayer.Ground;

            float maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
            float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
            Color ground = GroundVertexColor(center, slope, path);
            Color rock = RockVertexTint;

            Color ColorAt(Vector3 p)
            {
                float lip = Mathf.Clamp01(1f - (maxY - p.y) / 1.4f);
                Color baseColor = layer == TerrainLayer.Rock ? rock : ground;
                return Color.Lerp(baseColor, ground, lip * 0.85f);
            }

            Vector2 UvAt(Vector3 p)
            {
                if (layer != TerrainLayer.Rock)
                    return new Vector2(p.x / GroundTileSize, p.z / GroundTileSize);

                float ax = Mathf.Abs(normal.x);
                float ay = Mathf.Abs(normal.y);
                float az = Mathf.Abs(normal.z);
                if (ay >= ax && ay >= az) return new Vector2(p.x / RockTileSize, p.z / RockTileSize);
                if (ax >= az) return new Vector2(p.z / RockTileSize, p.y / RockTileSize);
                return new Vector2(p.x / RockTileSize, p.y / RockTileSize);
            }

            MeshBucket bucket = buckets[(int)layer];
            bucket.Triangle(a, b, c, normal, UvAt(a), UvAt(b), UvAt(c), ColorAt(a), ColorAt(b), ColorAt(c));
            _ = minY;
        }

        /// <summary>
        /// Ground vertex colour: mottled moss patches, warming with elevation and fading
        /// toward rock on steeper faces, with a per-triangle jitter for faceted variety.
        /// </summary>
        Color GroundVertexColor(Vector3 center, float slope, float path)
        {
            float elevation = Mathf.Clamp01((center.y + 8f) / 30f);

            // Two crossed low-frequency waves give the big soft moss patches of the
            // reference look instead of one flat green.
            float patch = Mathf.Sin(center.x * 0.085f + Mathf.Sin(center.z * 0.043f) * 2.1f)
                        * Mathf.Sin(center.z * 0.071f + Mathf.Sin(center.x * 0.036f) * 1.7f);
            patch = Mathf.Clamp01(0.5f + patch * 0.5f);

            Color color;
            if (Biome == BiomeId.VerdantRuins || Biome == BiomeId.Forest)
            {
                color = Color.Lerp(new Color(0.52f, 0.58f, 0.36f), new Color(1.04f, 0.98f, 0.66f), patch);
            }
            else
            {
                // Other biomes keep their own albedo: only a gentle warm value break-up.
                color = Color.Lerp(new Color(0.88f, 0.84f, 0.78f), new Color(1.06f, 1.02f, 0.94f), patch);
            }
            color = Color.Lerp(color, new Color(1.06f, 1.00f, 0.82f), elevation * 0.4f);
            color = Color.Lerp(color, RockVertexTint, Mathf.Clamp01((slope - 16f) / 18f) * 0.85f);
            color = Color.Lerp(color, new Color(1f, 0.90f, 0.70f), Mathf.Clamp01(path) * 0.45f);

            float jitter = 0.90f + 0.10f * Hash01(Mathf.RoundToInt(center.x * 3f), Mathf.RoundToInt(center.z * 3f));
            color *= jitter;
            color.a = 1f;
            return color;
        }

        static float Hash01(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>
        /// Terrain material on the stylized shader: triplanar base map, vertex-colour
        /// moss shading, flat-shaded facets and main-light soft shadows. Falls back to
        /// URP Lit if the shader was stripped.
        /// </summary>
        Material TexturedMaterial(string textureName, Color tint, float smoothness, float tileSize)
        {
            Shader stylized = Shader.Find("Rift/Stylized Terrain");
            Material material = stylized != null ? new Material(stylized) : PrimitiveFactory.Material(tint);
            material.color = tint;

            Texture2D texture = ModelLibrary.LoadTexture(textureName);
            if (texture != null)
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Repeat;
                material.mainTexture = texture;
                material.mainTextureScale = Vector2.one;
            }

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_TextureScale")) material.SetFloat("_TextureScale", 1f / Mathf.Max(1f, tileSize));
            if (material.HasProperty("_TriplanarSharpness")) material.SetFloat("_TriplanarSharpness", 6f);
            if (material.HasProperty("_VertexColorStrength")) material.SetFloat("_VertexColorStrength", 1f);
            if (material.HasProperty("_AmbientBoost")) material.SetFloat("_AmbientBoost", 1f);
            if (material.HasProperty("_HeightFogDensity")) material.SetFloat("_HeightFogDensity",
                Biome == BiomeId.VerdantRuins || Biome == BiomeId.Forest ? 0.34f : 0f);
            if (material.HasProperty("_HeightFogColor")) material.SetColor("_HeightFogColor", new Color(0.13f, 0.20f, 0.20f));
            if (material.HasProperty("_HeightFogBase")) material.SetFloat("_HeightFogBase", 1.5f);
            if (material.HasProperty("_HeightFogFalloff")) material.SetFloat("_HeightFogFalloff", 0.11f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            material.enableInstancing = true;
            return material;
        }

        /// <summary>
        /// Foliage material on the stylized shader with wind sway. Canopies and bushes
        /// share it so the whole grove moves in one phase.
        /// </summary>
        Material FoliageMaterial(ref Material slot, Color color, float wind = 0.14f)
        {
            if (slot != null) return slot;
            Shader stylized = Shader.Find("Rift/Stylized Terrain");
            if (stylized == null)
            {
                slot = PrimitiveFactory.Material(color);
                return slot;
            }

            slot = new Material(stylized) { color = color };
            slot.SetColor("_BaseColor", color);
            slot.SetFloat("_VertexColorStrength", 0f);
            slot.SetFloat("_TextureScale", 0.35f);
            slot.SetFloat("_WindStrength", wind);
            slot.SetFloat("_WindSpeed", 1.3f);
            slot.SetFloat("_Smoothness", 0.05f);
            slot.enableInstancing = true;
            return slot;
        }

        /// <summary>Flat-shaded vertex accumulator for one terrain layer.</summary>
        sealed class MeshBucket
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Color> Colors = new List<Color>();

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal,
                                 Vector2 uvA, Vector2 uvB, Vector2 uvC,
                                 Color colorA, Color colorB, Color colorC)
            {
                Add(a, normal, uvA, colorA);
                Add(b, normal, uvB, colorB);
                Add(c, normal, uvC, colorC);
            }

            void Add(Vector3 vertex, Vector3 normal, Vector2 uv, Color color)
            {
                Vertices.Add(vertex);
                Normals.Add(normal);
                Uvs.Add(uv);
                Colors.Add(color);
            }
        }

        // --------------------------------------------------------------- props

        /// <summary>
        /// Scenery frames the world instead of littering it: border-ring groves and
        /// clusters at landmark rims, never on roads, plazas or open combat ground.
        /// </summary>
        void ScatterProps()
        {
            Transform root = Group("Props");
            GenerativeMapBuilder map = TerrainField.Current;
            float half = map.WorldSize * 0.5f;
            int placed = 0;

            for (int attempt = 0; attempt < 9000 && placed < MaxPropClusters; attempt++)
            {
                float x = NextFloat() * map.WorldSize - half;
                float z = NextFloat() * map.WorldSize - half;
                float radius = Mathf.Sqrt(x * x + z * z);

                bool borderGrove = radius > 75f;
                bool nearLandmark = false;
                foreach (PoiPlacement poi in map.Pois)
                {
                    float dx = x - poi.Position.x;
                    float dz = z - poi.Position.y;
                    float limit = poi.Radius + 8f;
                    float distanceSqr = dx * dx + dz * dz;
                    if (distanceSqr < poi.Radius * poi.Radius * 0.72f) { nearLandmark = false; break; } // plaza floor stays clear
                    if (distanceSqr < limit * limit) { nearLandmark = true; break; }
                }
                if (!borderGrove && !nearLandmark) continue;

                Vector3 normal = TerrainField.SampleNormal(x, z);
                if (normal.y < 0.72f) continue;
                if (map.PathInfluence(x, z) > 0.3f) continue;

                float height = TerrainField.SampleHeight(x, z);
                PropKind kind = PickPropKind(height);
                SpawnPropCluster(root, new Vector2(x, z), kind, 2 + _rng.Next(3));
                placed++;
            }

            // Undergrowth: small tufts hug the foot of cliffs and the border rim, where
            // the ground tips past 28 degrees but is not yet a wall.
            int undergrowth = 0;
            bool forest = Biome == BiomeId.VerdantRuins || Biome == BiomeId.Forest;
            for (int attempt = 0; attempt < 4000 && forest && undergrowth < 140; attempt++)
            {
                float x = NextFloat() * map.WorldSize - half;
                float z = NextFloat() * map.WorldSize - half;
                Vector3 normal = TerrainField.SampleNormal(x, z);
                if (normal.y < 0.55f || normal.y > 0.88f) continue;
                if (map.PathInfluence(x, z) > 0.3f) continue;
                float height = TerrainField.SampleHeight(x, z);
                SpawnBrush(root, new Vector3(x, height, z), 0.7f + NextFloat() * 0.8f);
                undergrowth++;
            }

            ScatterMist(Group("Mist"));
            ScatterLightShafts(Group("LightShafts"));
        }

        void SpawnPropCluster(Transform parent, Vector2 center, PropKind kind, int members)
        {
            for (int i = 0; i < members; i++)
            {
                float angle = NextFloat() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt(NextFloat()) * 2.4f;
                float x = center.x + Mathf.Cos(angle) * radius;
                float z = center.y + Mathf.Sin(angle) * radius;

                Vector3 normal = TerrainField.SampleNormal(x, z);
                if (normal.y < 0.68f) continue;
                if (TerrainField.Current.PathInfluence(x, z) > 0.4f) continue;

                float height = TerrainField.SampleHeight(x, z);
                SpawnProp(kind, parent, new Vector3(x, height, z));
            }
        }

        PropKind PickPropKind(float height)
        {
            float roll = NextFloat();
            switch (Biome)
            {
                case BiomeId.Desert:
                    if (height > 9f && roll < 0.5f) return PropKind.Rock;
                    return roll < 0.55f ? PropKind.Cactus
                        : roll < 0.78f ? PropKind.Rock
                        : PropKind.Ruin;
                case BiomeId.CrystalCanyon:
                    return roll < 0.42f ? PropKind.Crystal
                        : roll < 0.72f ? PropKind.Rock
                        : roll < 0.90f ? PropKind.Ruin
                        : PropKind.DeadTree;
                case BiomeId.AshenWastes:
                    return roll < 0.36f ? PropKind.DeadTree
                        : roll < 0.66f ? PropKind.Rock
                        : roll < 0.84f ? PropKind.Crystal
                        : PropKind.Ruin;
                default:
                    if (height > 12f && roll < 0.55f) return PropKind.Rock;
                    return roll < 0.55f ? PropKind.Pine
                        : roll < 0.80f ? PropKind.Rock
                        : PropKind.Ruin;
            }
        }

        void SpawnProp(PropKind kind, Transform parent, Vector3 position)
        {
            float scale = 1.05f + NextFloat() * 0.9f;
            switch (kind)
            {
                case PropKind.Pine:
                    SpawnChunkyTree(parent, position, scale);
                    break;
                case PropKind.Cactus:
                    if (ModelLibrary.Spawn("prop_cactus", parent, position, scale, new Color(0.32f, 0.66f, 0.28f)) != null) return;
                    SpawnPrimitiveCactus(parent, position, scale);
                    break;
                case PropKind.Rock:
                    if (ModelLibrary.Spawn("prop_rock", parent, position, scale * 1.2f, RockColor()) != null) return;
                    SpawnPrimitiveRock(parent, position, scale);
                    break;
                case PropKind.Ruin:
                    SpawnRuin(parent, position, scale);
                    break;
                case PropKind.Flower:
                    SpawnFlowers(parent, position);
                    break;
                case PropKind.Crystal:
                    SpawnCrystal(parent, position, scale);
                    break;
                case PropKind.Brush:
                    SpawnBrush(parent, position, scale);
                    break;
                default:
                    SpawnDeadTree(parent, position, scale);
                    break;
            }
        }

        Color RockColor()
        {
            switch (Biome)
            {
                case BiomeId.Desert: return new Color(0.92f, 0.62f, 0.36f);
                case BiomeId.CrystalCanyon: return new Color(0.58f, 0.46f, 0.82f);
                case BiomeId.AshenWastes: return new Color(0.62f, 0.46f, 0.44f);
                default: return new Color(0.52f, 0.58f, 0.62f);
            }
        }

        Material PropMaterial(ref Material slot, Color color, float emission = 0f)
        {
            if (slot == null) slot = PrimitiveFactory.Material(color, emission);
            return slot;
        }

        /// <summary>
        /// Chunky broadleaf tree in the reference style: a thick brown trunk under a
        /// cluster of big flat-shaded canopy blobs, wider than tall.
        /// </summary>
        void SpawnChunkyTree(Transform parent, Vector3 position, float scale)
        {
            var tree = new GameObject("ChunkyTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = position;
            tree.transform.rotation = Quaternion.Euler(0f, NextFloat() * 360f, 0f);

            float trunkHeight = (1.8f + NextFloat() * 0.7f) * scale;
            Material trunkMaterial = PropMaterial(ref _deadWoodMaterial, new Color(0.30f, 0.21f, 0.13f));
            const int segments = 2;
            for (int i = 0; i < segments; i++)
            {
                GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "Trunk";
                trunk.transform.SetParent(tree.transform, false);
                float segmentHeight = trunkHeight / segments;
                trunk.transform.localPosition = new Vector3(
                    (i == 1 ? 0.08f : 0f) * scale, segmentHeight * (i + 0.5f), (i == 1 ? -0.05f : 0f) * scale);
                trunk.transform.localScale = new Vector3(
                    (0.46f - i * 0.10f) * scale, segmentHeight * 0.5f, (0.46f - i * 0.10f) * scale);
                trunk.transform.localRotation = Quaternion.Euler(i == 1 ? 6f : 0f, NextFloat() * 360f, i == 1 ? -5f : 0f);
                trunk.layer = 2;
                trunk.GetComponent<MeshRenderer>().sharedMaterial = trunkMaterial;
                RemoveCollider(trunk);
            }

            Material canopy = FoliageMaterial(ref _pineMaterial, new Color(0.24f, 0.46f, 0.16f));
            Material canopyDark = FoliageMaterial(ref _canopyDarkMaterial, new Color(0.12f, 0.24f, 0.09f), 0.10f);
            int blobs = 5 + _rng.Next(3);
            for (int i = 0; i < blobs; i++)
            {
                var leaf = new GameObject("Canopy");
                leaf.transform.SetParent(tree.transform, false);
                leaf.layer = 2;
                leaf.AddComponent<MeshFilter>().sharedMesh = BlobMesh;
                leaf.AddComponent<MeshRenderer>().sharedMaterial = i % 3 == 0 ? canopyDark : canopy;

                float angle = i / (float)blobs * Mathf.PI * 2f + NextFloat() * 0.6f;
                float radius = i == 0 ? 0f : (0.55f + NextFloat() * 0.4f) * scale;
                float y = trunkHeight + (i == 0 ? 0.9f : 0.2f + NextFloat() * 0.5f) * scale;
                leaf.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                float size = (i == 0 ? 1.3f + NextFloat() * 0.5f : 0.9f + NextFloat() * 0.6f) * scale;
                leaf.transform.localScale = new Vector3(size * 1.35f, size * 0.75f, size * 1.35f);
                leaf.transform.localRotation = Quaternion.Euler(NextFloat() * 24f, NextFloat() * 360f, NextFloat() * 24f);
            }
        }

        /// <summary>Strips the collider of a decorative primitive safely in play and edit mode.</summary>
        static void RemoveCollider(GameObject go)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider == null) return;
            if (Application.isPlaying) Object.Destroy(collider);
            else Object.DestroyImmediate(collider);
        }

        void SpawnPrimitiveCactus(Transform parent, Vector3 position, float scale)
        {
            Material green = PropMaterial(ref _cactusMaterial, new Color(0.30f, 0.58f, 0.26f));
            var cactus = new GameObject("Cactus");
            cactus.transform.SetParent(parent, false);
            cactus.transform.position = position;
            cactus.transform.rotation = Quaternion.Euler(0f, NextFloat() * 360f, 0f);
            for (int i = 0; i < 3; i++)
            {
                GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                part.name = "Pad";
                part.transform.SetParent(cactus.transform, false);
                float side = i == 0 ? 0f : (i == 1 ? 1f : -1f);
                part.transform.localPosition = new Vector3(side * 0.28f * scale, (0.55f + (i == 0 ? 0.4f : 0.15f)) * scale, 0f);
                part.transform.localScale = new Vector3(0.26f * scale, (i == 0 ? 0.85f : 0.45f) * scale, 0.26f * scale);
                part.layer = 2;
                part.GetComponent<MeshRenderer>().sharedMaterial = green;
                RemoveCollider(part);
            }
        }

        // ------------------------------------------------------- chunky blob mesh

        static Mesh _blobMesh;

        /// <summary>
        /// Flat-shaded, jittered icosphere (80 facets) used for canopy clumps and rocks.
        /// One shared mesh keeps every tree cluster batched and watertight.
        /// </summary>
        static Mesh BlobMesh
        {
            get
            {
                if (_blobMesh == null) _blobMesh = BuildBlobMesh();
                return _blobMesh;
            }
        }

        static Mesh BuildBlobMesh()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var points = new[]
            {
                new Vector3(-1f, t, 0f), new Vector3(1f, t, 0f), new Vector3(-1f, -t, 0f), new Vector3(1f, -t, 0f),
                new Vector3(0f, -1f, t), new Vector3(0f, 1f, t), new Vector3(0f, -1f, -t), new Vector3(0f, 1f, -t),
                new Vector3(t, 0f, -1f), new Vector3(t, 0f, 1f), new Vector3(-t, 0f, -1f), new Vector3(-t, 0f, 1f)
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };

            var corners = new List<Vector3>();
            for (int f = 0; f < faces.Length; f += 3)
                SubdivideBlob(corners,
                    points[faces[f]].normalized, points[faces[f + 1]].normalized,
                    points[faces[f + 2]].normalized, 1);

            var vertices = new List<Vector3>(corners.Count);
            var normals = new List<Vector3>(corners.Count);
            for (int i = 0; i < corners.Count; i += 3)
            {
                Vector3 normal = Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]).normalized;
                for (int k = 0; k < 3; k++)
                {
                    vertices.Add(corners[i + k]);
                    normals.Add(normal);
                }
            }

            var indices = new int[vertices.Count];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;

            var mesh = new Mesh { name = "ChunkyBlob" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void SubdivideBlob(List<Vector3> output, Vector3 a, Vector3 b, Vector3 c, int depth)
        {
            if (depth == 0)
            {
                output.Add(a);
                output.Add(b);
                output.Add(c);
                return;
            }
            Vector3 ab = JitterBlob((a + b) * 0.5f);
            Vector3 bc = JitterBlob((b + c) * 0.5f);
            Vector3 ca = JitterBlob((c + a) * 0.5f);
            SubdivideBlob(output, a, ab, ca, depth - 1);
            SubdivideBlob(output, ab, b, bc, depth - 1);
            SubdivideBlob(output, ca, bc, c, depth - 1);
            SubdivideBlob(output, ab, bc, ca, depth - 1);
        }

        static Vector3 JitterBlob(Vector3 point)
        {
            point.Normalize();
            float hash = Hash01(
                Mathf.RoundToInt(point.x * 512f),
                Mathf.RoundToInt(point.y * 512f) * 31 + Mathf.RoundToInt(point.z * 512f));
            return point * (0.86f + 0.28f * hash);
        }

        void SpawnPrimitiveRock(Transform parent, Vector3 position, float scale)
        {
            GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.name = "Rock";
            rock.transform.SetParent(parent, false);
            rock.transform.position = position + Vector3.up * (0.25f * scale);
            rock.transform.rotation = Quaternion.Euler(NextFloat() * 18f - 9f, NextFloat() * 360f, NextFloat() * 18f - 9f);
            rock.transform.localScale = new Vector3(scale * 1.1f, scale * 0.72f, scale);
            rock.layer = 2;
            RemoveCollider(rock);
            rock.GetComponent<MeshRenderer>().sharedMaterial = PropMaterial(ref _rockMaterial, RockColor());
        }

        void SpawnRuin(Transform parent, Vector3 position, float scale)
        {
            Material stone = PropMaterial(ref _ruinMaterial, new Color(0.64f, 0.62f, 0.56f));
            int pieces = 2 + _rng.Next(3);
            var ruin = new GameObject("Ruin");
            ruin.transform.SetParent(parent, false);
            ruin.transform.position = position;
            ruin.transform.rotation = Quaternion.Euler(0f, NextFloat() * 360f, 0f);

            float y = 0f;
            for (int i = 0; i < pieces; i++)
            {
                float height = (0.5f + NextFloat() * 0.9f) * scale;
                GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                piece.name = "Pillar";
                piece.transform.SetParent(ruin.transform, false);
                piece.transform.localPosition = new Vector3(NextFloat() * 0.3f - 0.15f, y + height * 0.5f, NextFloat() * 0.3f - 0.15f);
                piece.transform.localRotation = Quaternion.Euler(NextFloat() * 20f - 10f, NextFloat() * 360f, NextFloat() * 20f - 10f);
                piece.transform.localScale = new Vector3(0.4f * scale, height * 0.5f, 0.4f * scale);
                piece.layer = 2;
                RemoveCollider(piece);
                piece.GetComponent<MeshRenderer>().sharedMaterial = stone;
                y += height * 0.8f;
            }
        }

        void SpawnFlowers(Transform parent, Vector3 position)
        {
            Material first = PropMaterial(ref _flowerMaterialA, new Color(1f, 0.28f, 0.62f), 0.6f);
            Material second = PropMaterial(ref _flowerMaterialB, new Color(1f, 0.82f, 0.22f), 0.6f);
            int count = 3 + _rng.Next(5);
            for (int i = 0; i < count; i++)
            {
                float x = position.x + NextFloat() * 1.6f - 0.8f;
                float z = position.z + NextFloat() * 1.6f - 0.8f;
                float h = TerrainField.SampleHeight(x, z);
                GameObject flower = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                flower.name = "Flower";
                flower.transform.SetParent(parent, false);
                flower.transform.position = new Vector3(x, h + 0.12f, z);
                flower.transform.localScale = Vector3.one * (0.08f + NextFloat() * 0.08f);
                RemoveCollider(flower);
                flower.GetComponent<MeshRenderer>().sharedMaterial = NextFloat() > 0.5f ? first : second;
            }
        }

        void SpawnCrystal(Transform parent, Vector3 position, float scale)
        {
            Material first = PropMaterial(ref _crystalMaterialA, new Color(0.45f, 0.92f, 1f), 2.2f);
            Material second = PropMaterial(ref _crystalMaterialB, new Color(1f, 0.32f, 0.85f), 2.2f);
            int count = 2 + _rng.Next(4);
            for (int i = 0; i < count; i++)
            {
                float x = position.x + NextFloat() * 1.4f - 0.7f;
                float z = position.z + NextFloat() * 1.4f - 0.7f;
                float h = TerrainField.SampleHeight(x, z);
                GameObject crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crystal.name = "Crystal";
                crystal.transform.SetParent(parent, false);
                crystal.transform.position = new Vector3(x, h + 0.7f * scale, z);
                crystal.transform.rotation = Quaternion.Euler(NextFloat() * 24f - 12f, NextFloat() * 360f, NextFloat() * 24f - 12f);
                crystal.transform.localScale = new Vector3(0.22f * scale, (1.2f + NextFloat() * 1.6f) * scale, 0.22f * scale);
                RemoveCollider(crystal);
                crystal.GetComponent<MeshRenderer>().sharedMaterial = NextFloat() > 0.5f ? first : second;
            }
        }

        void SpawnBrush(Transform parent, Vector3 position, float scale)
        {
            Material leaves = PropMaterial(ref _brushMaterial, new Color(0.10f, 0.44f, 0.24f));
            var brush = new GameObject("BrushCluster");
            brush.transform.SetParent(parent, false);
            brush.transform.position = position;
            brush.transform.rotation = Quaternion.Euler(0f, NextFloat() * 360f, 0f);
            for (int i = 0; i < 3; i++)
            {
                GameObject blob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                blob.name = "Leaf";
                blob.transform.SetParent(brush.transform, false);
                blob.transform.localPosition = new Vector3(NextFloat() * 0.9f - 0.45f, 0.35f + i * 0.25f, NextFloat() * 0.9f - 0.45f);
                blob.transform.localScale = new Vector3(1.1f - i * 0.2f, 0.65f, 1.1f - i * 0.2f) * scale;
                RemoveCollider(blob);
                blob.GetComponent<MeshRenderer>().sharedMaterial = leaves;
            }
        }

        void SpawnDeadTree(Transform parent, Vector3 position, float scale)
        {
            Material bark = PropMaterial(ref _deadWoodMaterial, new Color(0.38f, 0.28f, 0.22f));
            var tree = new GameObject("DeadTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = position;
            for (int i = 0; i < 3; i++)
            {
                GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                segment.name = "Bark";
                segment.transform.SetParent(tree.transform, false);
                segment.transform.localPosition = new Vector3(0f, (0.5f + i * 0.8f) * scale, 0f);
                segment.transform.localRotation = Quaternion.Euler(NextFloat() * 16f - 8f, NextFloat() * 360f, NextFloat() * 16f - 8f);
                segment.transform.localScale = new Vector3(0.4f - i * 0.1f, 0.5f * scale, 0.4f - i * 0.1f);
                segment.layer = 2;
                RemoveCollider(segment);
                segment.GetComponent<MeshRenderer>().sharedMaterial = bark;
            }
        }

        // ---------------------------------------------------------------- mist

        static Texture2D _mistTexture;

        static Texture2D MistTexture
        {
            get
            {
                if (_mistTexture != null) return _mistTexture;
                const int size = 64;
                _mistTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        float a = d * d * (3f - 2f * d);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                _mistTexture.SetPixels32(pixels);
                _mistTexture.Apply(false);
                return _mistTexture;
            }
        }

        /// <summary>
        /// Stylized god rays: crossed soft cards leaning along the sun direction in the
        /// border groves. Cheap geometry, but it reads as light spilling through the canopy.
        /// </summary>
        void ScatterLightShafts(Transform parent)
        {
            Shader shader = Shader.Find("Rift/Soft Particle");
            if (shader == null) return;
            if (_shaftMaterial == null)
            {
                _shaftMaterial = new Material(shader);
                _shaftMaterial.SetTexture("_MainTex", MistTexture);
                _shaftMaterial.SetColor("_Color", new Color(1f, 0.86f, 0.58f, 0.10f));
                _shaftMaterial.SetFloat("_FadeDistance", 6f);
            }

            GenerativeMapBuilder map = TerrainField.Current;
            float half = map.WorldSize * 0.5f;
            int placed = 0;
            for (int attempt = 0; attempt < 1500 && placed < 16; attempt++)
            {
                float x = NextFloat() * map.WorldSize - half;
                float z = NextFloat() * map.WorldSize - half;
                float radius = Mathf.Sqrt(x * x + z * z);
                if (radius < 120f) continue;                       // border groves only
                if (map.PathInfluence(x, z) > 0.3f) continue;
                float height = TerrainField.SampleHeight(x, z);

                var shaft = new GameObject("LightShaft");
                shaft.transform.SetParent(parent, false);
                shaft.transform.position = new Vector3(x, height, z);
                shaft.transform.rotation = Quaternion.Euler(0f, NextFloat() * 180f, 0f);

                float beamWidth = 3.5f + NextFloat() * 2f;
                float beamHeight = 16f + NextFloat() * 8f;
                for (int plane = 0; plane < 2; plane++)
                {
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = "Shaft";
                    quad.transform.SetParent(shaft.transform, false);
                    quad.transform.localPosition = new Vector3(0f, beamHeight * 0.45f, 0f);
                    quad.transform.localRotation = Quaternion.Euler(0f, plane * 90f, -14f);
                    quad.transform.localScale = new Vector3(beamWidth, beamHeight, 1f);
                    quad.layer = 2;
                    quad.GetComponent<MeshRenderer>().sharedMaterial = _shaftMaterial;
                    RemoveCollider(quad);
                }
                placed++;
            }
        }

        /// <summary>
        /// Soft mist cards pooling in the low ground. The shader fades each card
        /// against the scene depth, so they never clip into hills (soft particles).
        /// </summary>
        void ScatterMist(Transform parent)
        {
            Shader shader = Shader.Find("Rift/Soft Particle");
            if (shader == null) return;
            if (_mistMaterial == null)
            {
                _mistMaterial = new Material(shader);
                _mistMaterial.SetTexture("_MainTex", MistTexture);
                _mistMaterial.SetColor("_Color", new Color(0.50f, 0.60f, 0.60f, 0.30f));
                _mistMaterial.SetFloat("_FadeDistance", 4f);
            }

            GenerativeMapBuilder map = TerrainField.Current;
            float half = map.WorldSize * 0.5f;
            int placed = 0;
            for (int attempt = 0; attempt < 2000 && placed < 44; attempt++)
            {
                float x = NextFloat() * map.WorldSize - half;
                float z = NextFloat() * map.WorldSize - half;
                if (x * x + z * z < 70f * 70f) continue;          // keep the hub clear
                if (map.PathInfluence(x, z) > 0.3f) continue;
                if (TerrainField.SampleNormal(x, z).y < 0.8f) continue;
                float height = TerrainField.SampleHeight(x, z);
                if (height > 6f) continue;                        // mist pools low

                var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
                card.name = "Mist";
                card.transform.SetParent(parent, false);
                card.transform.position = new Vector3(x, height + 0.9f, z);
                card.transform.rotation = Quaternion.Euler(90f, NextFloat() * 360f, 0f);
                card.transform.localScale = new Vector3(14f + NextFloat() * 14f, 9f + NextFloat() * 9f, 1f);
                card.layer = 2;
                card.GetComponent<MeshRenderer>().sharedMaterial = _mistMaterial;
                RemoveCollider(card);
                placed++;
            }
        }

        Transform Group(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        float NextFloat()
        {
            return (float)_rng.NextDouble();
        }

        // ---------------------------------------------------------- atmosphere

        void ApplyAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientMode = AmbientMode.Trilight;

            Color fog;
            Color sky;
            Color equator;
            Color ground;
            switch (Biome)
            {
                case BiomeId.Desert:
                    fog = new Color(0.95f, 0.80f, 0.56f);
                    sky = new Color(0.98f, 0.88f, 0.68f);
                    equator = new Color(0.86f, 0.72f, 0.52f);
                    ground = new Color(0.56f, 0.44f, 0.30f);
                    break;
                case BiomeId.CrystalCanyon:
                    fog = new Color(0.62f, 0.52f, 0.84f);
                    sky = new Color(0.74f, 0.66f, 0.96f);
                    equator = new Color(0.58f, 0.50f, 0.78f);
                    ground = new Color(0.36f, 0.30f, 0.48f);
                    break;
                case BiomeId.AshenWastes:
                    fog = new Color(0.74f, 0.56f, 0.50f);
                    sky = new Color(0.86f, 0.66f, 0.58f);
                    equator = new Color(0.68f, 0.52f, 0.46f);
                    ground = new Color(0.40f, 0.32f, 0.28f);
                    break;
                default:
                    fog = new Color(0.10f, 0.16f, 0.16f);
                    sky = new Color(0.13f, 0.19f, 0.21f);
                    equator = new Color(0.11f, 0.15f, 0.14f);
                    ground = new Color(0.06f, 0.08f, 0.06f);
                    break;
            }

            // Huge map: fog starts far out so distant mesas and the boss beacon read.
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = 110f;
            RenderSettings.fogEndDistance = 400f;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            Camera mainCam = Camera.main;
            if (mainCam != null) mainCam.backgroundColor = fog;
        }

        void ApplySunLight()
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional) { sun = lights[i]; break; }
                }
            }
            if (sun == null) return;

            RenderSettings.sun = sun;
            sun.shadows = LightShadows.Soft;
            sun.color = Biome == BiomeId.Desert ? new Color(1f, 0.92f, 0.72f)
                : Biome == BiomeId.CrystalCanyon ? new Color(0.92f, 0.90f, 1f)
                : Biome == BiomeId.AshenWastes ? new Color(1f, 0.84f, 0.70f)
                : new Color(1f, 0.87f, 0.70f);
            sun.intensity = Biome == BiomeId.Desert ? 1.75f : 2.0f;
            sun.shadowStrength = 0.82f;
            sun.transform.rotation = Quaternion.Euler(
                Biome == BiomeId.Desert ? 52f : 40f,
                Biome == BiomeId.Desert ? -38f : -34f,
                0f);
        }
    }
}
