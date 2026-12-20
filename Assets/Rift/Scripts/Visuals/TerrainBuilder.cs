using System.Collections.Generic;
using RiftSurvivors.Fx;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RiftSurvivors.Visuals
{
    /// <summary>Builds the heightfield mesh, the forest, rocks and neon crystals from code.</summary>
    public sealed class TerrainBuilder : MonoBehaviour
    {
        const int Resolution = 128;

        public static TerrainBuilder Create(Transform parent)
        {
            var go = new GameObject("World");
            go.transform.SetParent(parent, false);
            var builder = go.AddComponent<TerrainBuilder>();
            builder.Build();
            return builder;
        }

        void Build()
        {
            BuildTerrainMesh();
            ScatterForest();
            ScatterRocks();
            ScatterCrystals();
        }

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
                PrimitiveFactory.Material(new Color(0.055f, 0.10f, 0.095f)),
                PrimitiveFactory.Material(new Color(0.10f, 0.085f, 0.15f))
            };
            terrainGo.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        void ScatterForest()
        {
            var root = new GameObject("Forest").transform;
            root.SetParent(transform, false);
            var trunkMat = PrimitiveFactory.Material(new Color(0.10f, 0.07f, 0.06f));
            var leafMat = PrimitiveFactory.Material(new Color(0.10f, 0.45f, 0.16f), 0.35f);
            var leafMat2 = PrimitiveFactory.Material(new Color(0.24f, 0.65f, 0.20f), 0.55f);

            const int count = 160;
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
                Destroy(trunk.GetComponent<Collider>());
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
            var mat = PrimitiveFactory.Material(new Color(0.16f, 0.14f, 0.20f));
            for (int i = 0; i < 70; i++)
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
                Destroy(rock.GetComponent<Collider>());
                rock.GetComponent<MeshRenderer>().material = mat;
            }
        }

        void ScatterCrystals()
        {
            var root = new GameObject("Crystals").transform;
            root.SetParent(transform, false);
            var cyan = PrimitiveFactory.Material(new Color(0.15f, 0.9f, 1f), 2.2f);
            var magenta = PrimitiveFactory.Material(new Color(1f, 0.2f, 0.8f), 2.2f);
            for (int i = 0; i < 40; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(26f, 48f);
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
                crystal.GetComponent<MeshRenderer>().material = Random.value > 0.5f ? cyan : magenta;
            }
        }
    }
}
