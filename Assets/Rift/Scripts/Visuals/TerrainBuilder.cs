using System.Collections.Generic;
using RiftSurvivors.Fx;
using UnityEngine;
using Random = UnityEngine.Random;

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

    /// <summary>Builds the heightfield mesh, the forest, rocks and neon crystals from code. Rebuilds per biome.</summary>
    public sealed class TerrainBuilder : MonoBehaviour
    {
        const int Resolution = 128;

        public BiomeId Biome { get; private set; } = BiomeId.VerdantRuins;

        public static TerrainBuilder Create(Transform parent)
        {
            var go = new GameObject("World");
            go.transform.SetParent(parent, false);
            var builder = go.AddComponent<TerrainBuilder>();
            builder.Build();
            return builder;
        }

        /// <summary>Rebuilds the world dressing in a biome (same heightfield).</summary>
        public void SetBiome(BiomeId biome)
        {
            if (biome == BiomeId.Forest) biome = BiomeId.VerdantRuins; // contract alias
            if (biome == Biome && transform.childCount > 0) return;
            Biome = biome;
            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);
            Build();
        }

        void Build()
        {
            BuildTerrainMesh();
            ScatterForest();
            ScatterRocks();
            ScatterCrystals();
            if (Biome == BiomeId.Desert) ScatterCacti();
            WorldDetail.Scatter(transform);
            ApplyAtmosphere();
        }

        Color GroundColor => Biome switch
        {
            BiomeId.CrystalCanyon => new Color(0.09f, 0.05f, 0.11f),
            BiomeId.AshenWastes => new Color(0.10f, 0.05f, 0.05f),
            BiomeId.Desert => new Color(0.62f, 0.46f, 0.20f),   // golden sand
            _ => new Color(0.055f, 0.10f, 0.095f)
        };

        Color RockColor => Biome switch
        {
            BiomeId.CrystalCanyon => new Color(0.16f, 0.06f, 0.14f),
            BiomeId.AshenWastes => new Color(0.12f, 0.10f, 0.10f),
            BiomeId.Desert => new Color(0.55f, 0.32f, 0.15f),    // sandstone
            _ => new Color(0.10f, 0.085f, 0.15f)
        };

        void BuildTerrainMesh()
        {
            int res = Resolution;
            float size = TerrainField.WorldSize;
            float step = size / (res - 1);
            float half = size * 0.5f;

            var vertices = new Vector3[res * res];
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float wx = -half + x * step;
                    float wz = -half + z * step;
                    vertices[z * res + x] = new Vector3(wx, TerrainField.HeightAt(wx, wz), wz);
                }
            }

            var groundTris = new List<int>();
            var rockTris = new List<int>();
            for (int z = 0; z < res - 1; z++)
            {
                for (int x = 0; x < res - 1; x++)
                {
                    int i0 = z * res + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + res;
                    int i3 = i2 + 1;
                    float avg = (vertices[i0].y + vertices[i1].y + vertices[i2].y + vertices[i3].y) * 0.25f;
                    List<int> target = avg > 3.5f ? rockTris : groundTris;
                    target.Add(i0); target.Add(i2); target.Add(i1);
                    target.Add(i1); target.Add(i2); target.Add(i3);
                }
            }

            var mesh = new Mesh { name = "Terrain" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(groundTris, 0);
            mesh.SetTriangles(rockTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var terrainGo = new GameObject("Terrain");
            terrainGo.transform.SetParent(transform, false);
            terrainGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = terrainGo.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[]
            {
                PrimitiveFactory.Material(GroundColor),
                PrimitiveFactory.Material(RockColor)
            };
            terrainGo.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        void ScatterForest()
        {
            var root = new GameObject("Forest").transform;
            root.SetParent(transform, false);

            Color trunkColor;
            Color leafColor;
            Color topColor;
            int count;
            switch (Biome)
            {
                case BiomeId.CrystalCanyon:
                    trunkColor = new Color(0.08f, 0.05f, 0.10f);
                    leafColor = new Color(0.30f, 0.12f, 0.45f);
                    topColor = new Color(0.55f, 0.25f, 0.75f);
                    count = 70;
                    break;
                case BiomeId.AshenWastes:
                    trunkColor = new Color(0.05f, 0.04f, 0.04f);
                    leafColor = new Color(0.35f, 0.10f, 0.08f);
                    topColor = new Color(0.60f, 0.20f, 0.12f);
                    count = 40;
                    break;
                case BiomeId.Desert:
                    trunkColor = new Color(0.32f, 0.21f, 0.10f);
                    leafColor = new Color(0.32f, 0.38f, 0.12f);
                    topColor = new Color(0.52f, 0.50f, 0.18f);
                    count = 28; // sparse desert scrub
                    break;
                default:
                    trunkColor = new Color(0.10f, 0.07f, 0.06f);
                    leafColor = new Color(0.10f, 0.45f, 0.16f);
                    topColor = new Color(0.24f, 0.65f, 0.20f);
                    count = 160;
                    break;
            }

            var trunkMat = PrimitiveFactory.Material(trunkColor);
            var leafMat = PrimitiveFactory.Material(leafColor, 0.35f);
            var leafMat2 = PrimitiveFactory.Material(topColor, 0.55f);

            for (int i = 0; i < count; i++)
            {
                float x = Random.Range(-52f, 52f);
                float z = Random.Range(-52f, 52f);
                float radial = Mathf.Sqrt(x * x + z * z);
                if (radial < 9f) continue;
                float h = TerrainField.HeightAt(x, z);
                if (h > 7f) continue;

                float scale = Random.Range(0.7f, 1.5f);
                var tree = new GameObject("Tree");
                tree.transform.SetParent(root, false);
                tree.transform.position = new Vector3(x, h, z);
                tree.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "Trunk";
                trunk.transform.SetParent(tree.transform, false);
                trunk.transform.localPosition = new Vector3(0f, 1.4f * scale, 0f);
                trunk.transform.localScale = new Vector3(0.28f * scale, 1.4f * scale, 0.28f * scale);
                trunk.layer = 2; // Ignore Raycast: still solid, but never blocks the camera
                trunk.GetComponent<MeshRenderer>().material = trunkMat;

                GameObject leaves = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                leaves.name = "Leaves";
                leaves.transform.SetParent(tree.transform, false);
                leaves.transform.localPosition = new Vector3(0f, 3.1f * scale, 0f);
                leaves.transform.localScale = new Vector3(1.9f, 2.2f, 1.9f) * scale;
                Destroy(leaves.GetComponent<Collider>());
                leaves.GetComponent<MeshRenderer>().material = leafMat;

                GameObject top = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                top.name = "Top";
                top.transform.SetParent(tree.transform, false);
                top.transform.localPosition = new Vector3(0f, 4.4f * scale, 0f);
                top.transform.localScale = Vector3.one * 1.2f * scale;
                Destroy(top.GetComponent<Collider>());
                top.GetComponent<MeshRenderer>().material = leafMat2;
            }
        }

        void ScatterRocks()
        {
            var root = new GameObject("Rocks").transform;
            root.SetParent(transform, false);
            Color rockColor = Biome switch
            {
                BiomeId.Desert => new Color(0.58f, 0.34f, 0.16f), // sandstone boulders
                BiomeId.CrystalCanyon => new Color(0.22f, 0.10f, 0.30f),
                BiomeId.AshenWastes => new Color(0.18f, 0.12f, 0.12f),
                _ => new Color(0.16f, 0.14f, 0.20f)
            };
            var mat = PrimitiveFactory.Material(rockColor);
            int count = Biome == BiomeId.AshenWastes ? 90 : Biome == BiomeId.Desert ? 55 : 70;
            for (int i = 0; i < count; i++)
            {
                float x = Random.Range(-52f, 52f);
                float z = Random.Range(-52f, 52f);
                if (Mathf.Sqrt(x * x + z * z) < 12f) continue;
                float h = TerrainField.HeightAt(x, z);
                GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rock.name = "Rock";
                rock.transform.SetParent(root, false);
                rock.transform.position = new Vector3(x, h + 0.2f, z);
                rock.transform.rotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f));
                float s = Random.Range(0.6f, 2.2f);
                rock.transform.localScale = new Vector3(s * Random.Range(0.7f, 1.4f), s * Random.Range(0.5f, 1f), s * Random.Range(0.7f, 1.4f));
                rock.layer = 2; // Ignore Raycast: still solid, but never blocks the camera
                rock.GetComponent<MeshRenderer>().material = mat;
            }
        }

        void ScatterCrystals()
        {
            var root = new GameObject("Crystals").transform;
            root.SetParent(transform, false);

            Color first;
            Color second;
            int count;
            switch (Biome)
            {
                case BiomeId.CrystalCanyon:
                    first = new Color(1f, 0.2f, 0.8f);
                    second = new Color(1f, 0.7f, 0.15f);
                    count = 95;
                    break;
                case BiomeId.AshenWastes:
                    first = new Color(1f, 0.25f, 0.2f);
                    second = new Color(1f, 0.55f, 0.1f);
                    count = 60;
                    break;
                case BiomeId.Desert:
                    first = new Color(1f, 0.62f, 0.12f);
                    second = new Color(0.20f, 0.85f, 0.95f);
                    count = 22;
                    break;
                default:
                    first = new Color(0.15f, 0.9f, 1f);
                    second = new Color(1f, 0.2f, 0.8f);
                    count = 40;
                    break;
            }

            var matA = PrimitiveFactory.Material(first, 2.2f);
            var matB = PrimitiveFactory.Material(second, 2.2f);
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(24f, 48f);
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float h = TerrainField.HeightAt(x, z);
                GameObject crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crystal.name = "Crystal";
                crystal.transform.SetParent(root, false);
                crystal.transform.position = new Vector3(x, h + 1.2f, z);
                crystal.transform.rotation = Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(0f, 360f), Random.Range(-18f, 18f));
                crystal.transform.localScale = new Vector3(Random.Range(0.25f, 0.6f), Random.Range(2f, 5f), Random.Range(0.25f, 0.6f));
                Destroy(crystal.GetComponent<Collider>());
                crystal.GetComponent<MeshRenderer>().material = Random.value > 0.5f ? matA : matB;
            }
        }

        /// <summary>Desert-only cactus field: the generated prop_cactus model when present, primitives otherwise.</summary>
        void ScatterCacti()
        {
            var root = new GameObject("Cacti").transform;
            root.SetParent(transform, false);
            var fallbackMat = PrimitiveFactory.Material(new Color(0.22f, 0.44f, 0.18f));
            var tint = new Color(0.28f, 0.50f, 0.20f);

            for (int i = 0; i < 90; i++)
            {
                float x = Random.Range(-52f, 52f);
                float z = Random.Range(-52f, 52f);
                if (Mathf.Sqrt(x * x + z * z) < 9f) continue;
                float h = TerrainField.HeightAt(x, z);
                if (h > 7f) continue;

                float scale = Random.Range(0.7f, 1.7f);
                GameObject cactus = ModelLibrary.Spawn("prop_cactus", root, new Vector3(x, h, z), scale, tint);
                if (cactus != null)
                {
                    cactus.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    continue;
                }
                SpawnPrimitiveCactus(root, new Vector3(x, h, z), scale, fallbackMat);
            }
        }

        void SpawnPrimitiveCactus(Transform parent, Vector3 position, float scale, Material material)
        {
            var cactus = new GameObject("Cactus");
            cactus.transform.SetParent(parent, false);
            cactus.transform.position = position;
            cactus.transform.localScale = Vector3.one * scale;

            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(cactus.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            trunk.transform.localScale = new Vector3(0.3f, 0.6f, 0.3f);
            Destroy(trunk.GetComponent<Collider>());
            trunk.GetComponent<MeshRenderer>().sharedMaterial = material;

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                arm.name = "Arm";
                arm.transform.SetParent(cactus.transform, false);
                arm.transform.localPosition = new Vector3(0.25f * side, 0.55f, 0f);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, -30f * side);
                arm.transform.localScale = new Vector3(0.16f, 0.28f, 0.16f);
                Destroy(arm.GetComponent<Collider>());
                arm.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        /// <summary>Warm desert fog/ambient, or the bootstrap defaults for every other biome.</summary>
        void ApplyAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            if (Biome == BiomeId.Desert)
            {
                RenderSettings.fogColor = new Color(0.64f, 0.47f, 0.24f);
                RenderSettings.fogStartDistance = 18f;
                RenderSettings.fogEndDistance = 72f;
                RenderSettings.ambientLight = new Color(0.55f, 0.45f, 0.30f);
            }
            else
            {
                RenderSettings.fogColor = Palette.Bg;
                RenderSettings.fogStartDistance = 32f;
                RenderSettings.fogEndDistance = 95f;
                RenderSettings.ambientLight = new Color(0.30f, 0.34f, 0.48f);
            }
        }
    }
}
