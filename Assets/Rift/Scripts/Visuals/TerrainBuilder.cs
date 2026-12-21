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
    /// Builds the visible world from the current <see cref="GenerativeMapBuilder"/>:
    /// a vertex-coloured, textured heightfield mesh with carved POI trails, bright
    /// stylized daylight and Poisson-disc clustered props snapped to the terrain.
    /// Rebuilds per biome and per run seed.
    /// </summary>
    public sealed class TerrainBuilder : MonoBehaviour
    {
        const int Resolution = 160;
        const float TextureTileSize = 7f;
        const int PropClusterCount = 110;

        struct TrailSegment
        {
            public Vector2 A;
            public Vector2 B;
        }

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

        public BiomeId Biome { get; private set; } = BiomeId.VerdantRuins;

        readonly List<TrailSegment> _trails = new List<TrailSegment>();
        System.Random _rng;
        Material _pineMaterial;
        Material _rockMaterial;
        Material _ruinMaterial;
        Material _flowerMaterialA;
        Material _flowerMaterialB;
        Material _brushMaterial;
        Material _cactusMaterial;
        Material _crystalMaterialA;
        Material _crystalMaterialB;
        Material _deadWoodMaterial;

        public static TerrainBuilder Create(Transform parent)
        {
            var go = new GameObject("World");
            go.transform.SetParent(parent, false);
            var builder = go.AddComponent<TerrainBuilder>();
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

        /// <summary>Rebuilds the mesh and props after <see cref="TerrainField.Rebuild"/> changed the map.</summary>
        public void RebuildFromField()
        {
            ClearChildren();
            Build();
        }

        void ClearChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject go = transform.GetChild(i).gameObject;
                go.SetActive(false);
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
        }

        void Build()
        {
            unchecked { _rng = new System.Random(TerrainField.CurrentSeed * 486187739 + (int)Biome * 7919); }
            ResetMaterialCache();
            BuildTrails();
            BuildTerrainMesh();
            ScatterProps();
            ApplyAtmosphere();
            ApplySunLight();
        }

        /// <summary>Materials are tinted per biome, so a rebuild starts from fresh instances.</summary>
        void ResetMaterialCache()
        {
            _pineMaterial = null;
            _rockMaterial = null;
            _ruinMaterial = null;
            _flowerMaterialA = null;
            _flowerMaterialB = null;
            _brushMaterial = null;
            _cactusMaterial = null;
            _crystalMaterialA = null;
            _crystalMaterialB = null;
            _deadWoodMaterial = null;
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
                    default: return "tex_grass";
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

        Color GroundTint
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return new Color(1f, 0.93f, 0.72f);
                    case BiomeId.CrystalCanyon: return new Color(0.72f, 0.62f, 0.92f);
                    case BiomeId.AshenWastes: return new Color(0.82f, 0.68f, 0.62f);
                    default: return new Color(0.80f, 1f, 0.78f);
                }
            }
        }

        Color AccentTint
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return new Color(1f, 0.72f, 0.48f);
                    case BiomeId.CrystalCanyon: return new Color(0.92f, 0.55f, 1f);
                    default: return new Color(0.95f, 0.70f, 0.42f);
                }
            }
        }

        Color CliffTint
        {
            get
            {
                switch (Biome)
                {
                    case BiomeId.Desert: return new Color(0.98f, 0.78f, 0.55f);
                    case BiomeId.CrystalCanyon: return new Color(0.70f, 0.58f, 0.95f);
                    case BiomeId.AshenWastes: return new Color(0.78f, 0.58f, 0.55f);
                    default: return new Color(0.62f, 0.72f, 0.72f);
                }
            }
        }

        // --------------------------------------------------------------- trails

        void BuildTrails()
        {
            _trails.Clear();
            IReadOnlyList<PoiPlacement> pois = TerrainField.Current.Pois;
            PoiPlacement spawn = FindPoi(pois, "Spawn");
            PoiPlacement boss = FindPoi(pois, "BossPortal");
            PoiPlacement drake = FindPoi(pois, "DrakePit");
            PoiPlacement rift = FindPoi(pois, "RiftPit");
            PoiPlacement camp1 = FindPoi(pois, "JungleCamp1");
            PoiPlacement camp2 = FindPoi(pois, "JungleCamp2");

            var charges = new List<PoiPlacement>();
            for (int i = 0; i < pois.Count; i++)
                if (pois[i].Name.StartsWith("ChargeShrine")) charges.Add(pois[i]);

            for (int i = 0; i < charges.Count; i++) AddTrail(spawn.Position, charges[i].Position);
            if (charges.Count > 0) AddTrail(charges[0].Position, camp1.Position);
            if (charges.Count > 1) AddTrail(charges[1].Position, camp2.Position);
            if (charges.Count > 2) AddTrail(charges[2].Position, camp1.Position);
            if (charges.Count > 3) AddTrail(charges[3].Position, camp2.Position);
            AddTrail(camp1.Position, drake.Position);
            AddTrail(camp2.Position, rift.Position);
            AddTrail(drake.Position, boss.Position);
            AddTrail(rift.Position, boss.Position);
        }

        void AddTrail(Vector2 a, Vector2 b)
        {
            _trails.Add(new TrailSegment { A = a, B = b });
        }

        static PoiPlacement FindPoi(IReadOnlyList<PoiPlacement> pois, string name)
        {
            for (int i = 0; i < pois.Count; i++)
                if (pois[i].Name == name) return pois[i];
            return default;
        }

        float TrailInfluence(float x, float z)
        {
            var point = new Vector2(x, z);
            float best = 0f;
            for (int i = 0; i < _trails.Count; i++)
            {
                float distance = DistanceToSegment(point, _trails[i].A, _trails[i].B);
                float weight = 1f - Mathf.SmoothStep(2.2f, 3.8f, distance);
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

        // ---------------------------------------------------------------- mesh

        void BuildTerrainMesh()
        {
            int res = Resolution;
            float size = TerrainField.WorldSize;
            float step = size / (res - 1);
            float half = size * 0.5f;
            int count = res * res;

            var positions = new Vector3[count];
            var trail = new float[count];

            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    int i = z * res + x;
                    float wx = -half + x * step;
                    float wz = -half + z * step;
                    positions[i] = new Vector3(wx, TerrainField.SampleHeight(wx, wz), wz);
                    trail[i] = TrailInfluence(wx, wz);
                }
            }

            // Flat shading needs one vertex per triangle corner, so the render mesh is
            // expanded while the collider keeps the compact indexed grid.
            var vertices = new List<Vector3>(count * 6);
            var normals = new List<Vector3>(count * 6);
            var uvs = new List<Vector2>(count * 6);
            var colors = new List<Color>(count * 6);
            var groundTris = new List<int>(count * 6);
            var groundAltTris = new List<int>(count * 6);
            var pathTris = new List<int>(count * 6);
            var cliffTris = new List<int>(count * 6);

            void AddTriangle(Vector3 a, Vector3 b, Vector3 c, float pathInfluence)
            {
                Vector3 faceNormal = Vector3.Cross(b - a, c - a).normalized;
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                normals.Add(faceNormal); normals.Add(faceNormal); normals.Add(faceNormal);
                uvs.Add(new Vector2(a.x / TextureTileSize, a.z / TextureTileSize));
                uvs.Add(new Vector2(b.x / TextureTileSize, b.z / TextureTileSize));
                uvs.Add(new Vector2(c.x / TextureTileSize, c.z / TextureTileSize));

                float averageHeight = (a.y + b.y + c.y) / 3f;
                Color color = FaceColor(faceNormal, averageHeight, pathInfluence, (a + b + c) / 3f);
                colors.Add(color); colors.Add(color); colors.Add(color);

                int band = Mathf.FloorToInt(averageHeight / GenerativeMapBuilder.TerraceStep);
                List<int> target = pathInfluence > 0.28f ? pathTris
                    : (1f - faceNormal.y > 0.30f || averageHeight > 16f) ? cliffTris
                    : (band & 1) == 0 ? groundTris
                    : groundAltTris;
                target.Add(start); target.Add(start + 1); target.Add(start + 2);
            }

            var colliderIndices = new int[(res - 1) * (res - 1) * 6];
            int colliderIndex = 0;
            for (int z = 0; z < res - 1; z++)
            {
                for (int x = 0; x < res - 1; x++)
                {
                    int i0 = z * res + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + res;
                    int i3 = i2 + 1;

                    colliderIndices[colliderIndex++] = i0;
                    colliderIndices[colliderIndex++] = i2;
                    colliderIndices[colliderIndex++] = i1;
                    colliderIndices[colliderIndex++] = i1;
                    colliderIndices[colliderIndex++] = i2;
                    colliderIndices[colliderIndex++] = i3;

                    AddTriangle(positions[i0], positions[i2], positions[i1],
                        (trail[i0] + trail[i2] + trail[i1]) / 3f);
                    AddTriangle(positions[i1], positions[i2], positions[i3],
                        (trail[i1] + trail[i2] + trail[i3]) / 3f);
                }
            }

            var mesh = new Mesh { name = "Terrain" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.subMeshCount = 4;
            mesh.SetTriangles(groundTris, 0);
            mesh.SetTriangles(groundAltTris, 1);
            mesh.SetTriangles(pathTris, 2);
            mesh.SetTriangles(cliffTris, 3);
            mesh.RecalculateBounds();

            var terrainGo = new GameObject("Terrain");
            terrainGo.transform.SetParent(transform, false);
            terrainGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = terrainGo.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[]
            {
                TexturedMaterial(GroundTexture, GroundTint, 0.12f),
                TexturedMaterial(GroundTexture, GroundTint * 0.82f, 0.12f),
                TexturedMaterial(AccentTexture, AccentTint, 0.10f),
                TexturedMaterial("tex_cliff", CliffTint, 0.08f)
            };

            var colliderMesh = new Mesh { name = "TerrainCollider" };
            colliderMesh.indexFormat = IndexFormat.UInt32;
            colliderMesh.vertices = positions;
            colliderMesh.SetTriangles(colliderIndices, 0);
            colliderMesh.RecalculateBounds();
            terrainGo.AddComponent<MeshCollider>().sharedMesh = colliderMesh;
        }

        /// <summary>
        /// Per-face colour: biome tint by slope and elevation, an alternating shade on
        /// every height step, and a shadow term on steep faces for the blocky look.
        /// </summary>
        Color FaceColor(Vector3 normal, float height, float pathInfluence, Vector3 center)
        {
            float slope = 1f - normal.y;
            float elevation = Mathf.InverseLerp(2f, 18f, height);

            Color color = Color.Lerp(GroundTint, CliffTint, Mathf.SmoothStep(0f, 1f, slope * 2.4f));
            color = Color.Lerp(color, AccentTint, elevation * 0.4f);
            color = Color.Lerp(color, AccentTint * 0.9f, Mathf.Clamp01(pathInfluence));

            // Alternate the shade on every 1.25-unit terrace level: with chunky steps the
            // bands are wide, so a strong contrast makes the stacked blocks read instantly.
            int band = Mathf.FloorToInt(height / GenerativeMapBuilder.TerraceStep);
            color *= (band & 1) == 0 ? 1.14f : 0.70f;

            // Steep faces fall into shadow while flat tops stay bright.
            color *= Mathf.Lerp(1f, 0.60f, Mathf.Clamp01(slope * 1.9f));

            // Sheer step faces (slide chutes) go darker than broad walkable ramps.
            float slide = Mathf.Clamp01(-TerrainField.Current.StepRampBias(center.x, center.z))
                          * Mathf.Clamp01(slope * 2.2f);
            color = Color.Lerp(color, CliffTint * 0.70f, slide);

            float grain = 0.92f + 0.08f * Mathf.PerlinNoise(center.x * 0.11f + 7.3f, center.z * 0.11f + 3.1f);
            color *= grain;
            color.a = 1f;
            return color;
        }

        Material TexturedMaterial(string textureName, Color tint, float smoothness)
        {
            Material material = PrimitiveFactory.Material(tint);
            Texture2D texture = ModelLibrary.LoadTexture(textureName);
            if (texture != null)
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Repeat;
                material.mainTexture = texture;
                material.mainTextureScale = Vector2.one;
            }
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            return material;
        }

        // --------------------------------------------------------------- props

        void ScatterProps()
        {
            Transform root = Group("Props");
            float maxRadius = TerrainField.WorldSize * 0.46f;
            List<Vector2> centers = PoissonDisc(PropClusterCount, 7.5f, maxRadius);
            for (int i = 0; i < centers.Count; i++)
            {
                Vector2 center = centers[i];
                if (InClearing(center.x, center.y, 2f)) continue;
                if (TrailInfluence(center.x, center.y) > 0.2f) continue;
                Vector3 normal = TerrainField.SampleNormal(center.x, center.y);
                if (normal.y < 0.55f) continue;

                float height = TerrainField.SampleHeight(center.x, center.y);
                PropKind kind = PickPropKind(height);
                ScatterCluster(root, center, kind);
            }
        }

        List<Vector2> PoissonDisc(int targetCount, float minDistance, float maxRadius)
        {
            var points = new List<Vector2>();
            float minSq = minDistance * minDistance;
            int attempts = targetCount * 60;
            while (points.Count < targetCount && attempts-- > 0)
            {
                float angle = NextFloat() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt(NextFloat()) * maxRadius;
                var candidate = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);

                bool accepted = true;
                for (int i = 0; i < points.Count; i++)
                {
                    if ((points[i] - candidate).sqrMagnitude < minSq) { accepted = false; break; }
                }
                if (accepted) points.Add(candidate);
            }
            return points;
        }

        PropKind PickPropKind(float height)
        {
            float roll = NextFloat();
            switch (Biome)
            {
                case BiomeId.Desert:
                    if (height > 9f && roll < 0.5f) return PropKind.Rock;
                    return roll < 0.42f ? PropKind.Cactus
                        : roll < 0.62f ? PropKind.Rock
                        : roll < 0.78f ? PropKind.Ruin
                        : roll < 0.92f ? PropKind.Flower
                        : PropKind.Crystal;
                case BiomeId.CrystalCanyon:
                    return roll < 0.32f ? PropKind.Crystal
                        : roll < 0.58f ? PropKind.Rock
                        : roll < 0.74f ? PropKind.Ruin
                        : roll < 0.88f ? PropKind.Flower
                        : PropKind.DeadTree;
                case BiomeId.AshenWastes:
                    return roll < 0.26f ? PropKind.DeadTree
                        : roll < 0.52f ? PropKind.Rock
                        : roll < 0.68f ? PropKind.Crystal
                        : roll < 0.84f ? PropKind.Ruin
                        : PropKind.Flower;
                default:
                    if (height > 12f && roll < 0.55f) return PropKind.Rock;
                    return roll < 0.40f ? PropKind.Pine
                        : roll < 0.55f ? PropKind.Rock
                        : roll < 0.70f ? PropKind.Flower
                        : roll < 0.84f ? PropKind.Ruin
                        : PropKind.Brush;
            }
        }

        void ScatterCluster(Transform parent, Vector2 center, PropKind kind)
        {
            int members = 3 + _rng.Next(6);
            for (int i = 0; i < members; i++)
            {
                float angle = NextFloat() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt(NextFloat()) * 2.7f;
                float x = center.x + Mathf.Cos(angle) * radius;
                float z = center.y + Mathf.Sin(angle) * radius;
                if (InClearing(x, z, 0.8f)) continue;
                if (TrailInfluence(x, z) > 0.35f) continue;

                float height = TerrainField.SampleHeight(x, z);
                var position = new Vector3(x, height, z);
                SpawnProp(kind, parent, position);
            }
        }

        bool InClearing(float x, float z, float margin)
        {
            IReadOnlyList<PoiPlacement> pois = TerrainField.Current.Pois;
            for (int i = 0; i < pois.Count; i++)
            {
                PoiPlacement poi = pois[i];
                float dx = x - poi.Position.x;
                float dz = z - poi.Position.y;
                float radius = poi.Radius + margin;
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }

        void SpawnProp(PropKind kind, Transform parent, Vector3 position)
        {
            float scale = 0.75f + NextFloat() * 0.7f;
            float yaw = NextFloat() * 360f;
            switch (kind)
            {
                case PropKind.Pine:
                    if (ModelLibrary.Spawn("prop_pine_tree", parent, position, scale, new Color(0.24f, 0.62f, 0.32f)) != null) return;
                    SpawnPrimitivePine(parent, position, scale);
                    break;
                case PropKind.Cactus:
                    if (ModelLibrary.Spawn("prop_cactus", parent, position, scale, new Color(0.32f, 0.66f, 0.28f)) != null) return;
                    SpawnPrimitivePine(parent, position, scale * 0.6f);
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

        void SpawnPrimitivePine(Transform parent, Vector3 position, float scale)
        {
            var tree = new GameObject(Biome == BiomeId.Desert ? "Cactus" : "Pine");
            tree.transform.SetParent(parent, false);
            tree.transform.position = position;
            tree.transform.rotation = Quaternion.Euler(0f, NextFloat() * 360f, 0f);

            Material trunkMaterial = PropMaterial(ref _cactusMaterial, new Color(0.35f, 0.24f, 0.14f));
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.1f * scale, 0f);
            trunk.transform.localScale = new Vector3(0.22f * scale, 1.1f * scale, 0.22f * scale);
            trunk.layer = 2;
            trunk.GetComponent<MeshRenderer>().sharedMaterial = trunkMaterial;

            Material leafMaterial = PropMaterial(ref _pineMaterial, new Color(0.18f, 0.66f, 0.30f));
            for (int tier = 0; tier < 3; tier++)
            {
                GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                crown.name = "Crown";
                crown.transform.SetParent(tree.transform, false);
                crown.transform.localPosition = new Vector3(0f, (1.9f + tier * 0.7f) * scale, 0f);
                crown.transform.localScale = new Vector3((1.5f - tier * 0.34f) * scale, 1.1f * scale, (1.5f - tier * 0.34f) * scale);
                Destroy(crown.GetComponent<Collider>());
                crown.GetComponent<MeshRenderer>().sharedMaterial = leafMaterial;
            }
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
                Destroy(flower.GetComponent<Collider>());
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
                Destroy(crystal.GetComponent<Collider>());
                crystal.GetComponent<MeshRenderer>().sharedMaterial = NextFloat() > 0.5f ? first : second;
            }
        }

        void SpawnBrush(Transform parent, Vector3 position, float scale)
        {
            Material leaves = PropMaterial(ref _brushMaterial, new Color(0.10f, 0.44f, 0.24f));
            var brush = new GameObject("StealthBrushCluster");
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
                Destroy(blob.GetComponent<Collider>());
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
                segment.GetComponent<MeshRenderer>().sharedMaterial = bark;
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
            RenderSettings.ambientMode = AmbientMode.Flat;

            Color fog;
            Color ambient;
            float start;
            float end;
            switch (Biome)
            {
                case BiomeId.Desert:
                    fog = new Color(0.92f, 0.72f, 0.42f);
                    ambient = new Color(0.72f, 0.58f, 0.40f);
                    start = 48f;
                    end = 150f;
                    break;
                case BiomeId.CrystalCanyon:
                    fog = new Color(0.42f, 0.30f, 0.62f);
                    ambient = new Color(0.42f, 0.34f, 0.60f);
                    start = 52f;
                    end = 160f;
                    break;
                case BiomeId.AshenWastes:
                    fog = new Color(0.52f, 0.34f, 0.30f);
                    ambient = new Color(0.50f, 0.36f, 0.34f);
                    start = 50f;
                    end = 155f;
                    break;
                default:
                    fog = new Color(0.62f, 0.80f, 0.68f);
                    ambient = new Color(0.55f, 0.66f, 0.58f);
                    start = 55f;
                    end = 170f;
                    break;
            }

            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = end;
            RenderSettings.ambientLight = ambient;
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
            sun.color = Biome == BiomeId.Desert ? new Color(1f, 0.88f, 0.62f)
                : Biome == BiomeId.CrystalCanyon ? new Color(0.88f, 0.86f, 1f)
                : Biome == BiomeId.AshenWastes ? new Color(1f, 0.76f, 0.60f)
                : new Color(1f, 0.96f, 0.82f);
            sun.intensity = 1.35f;
            sun.shadowStrength = 0.82f;
            sun.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
        }
    }
}
