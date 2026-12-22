using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Procedural meshes for the FX layer: no primitive GameObjects, no imported assets.
    /// Quad faces +Z, Box and Sphere are centred unit shapes, ArcStrip lies in XZ
    /// (u along the arc, v across the width) at radius 1 so the caller scales by radius.
    /// </summary>
    public static class FxMeshLibrary
    {
        static Mesh _quad;
        static Mesh _box;
        static Mesh _sphere;
        static Mesh _arcStrip;
        static readonly Dictionary<int, Mesh> ArcStrips = new Dictionary<int, Mesh>();

        /// <summary>Unit quad centred on the origin, facing +Z, UV 0..1.</summary>
        public static Mesh Quad
        {
            get
            {
                if (_quad != null) return _quad;
                var mesh = new Mesh { name = "FxQuad" };
                mesh.SetVertices(new List<Vector3>
                {
                    new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
                });
                mesh.SetUVs(0, new List<Vector2>
                {
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                });
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                _quad = mesh;
                return _quad;
            }
        }

        /// <summary>Unit cube centred on the origin, UV 0..1 per face.</summary>
        public static Mesh Box
        {
            get
            {
                if (_box != null) return _box;
                var mesh = new Mesh { name = "FxBox" };
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                Vector3[] corners =
                {
                    new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f),
                    new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f),
                    new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f),
                    new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
                };
                int[][] faces =
                {
                    new[] { 0, 1, 2, 3 }, new[] { 5, 4, 7, 6 }, new[] { 4, 0, 3, 7 },
                    new[] { 1, 5, 6, 2 }, new[] { 3, 2, 6, 7 }, new[] { 4, 5, 1, 0 },
                };
                Vector2[] faceUvs = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                foreach (int[] face in faces)
                {
                    int start = vertices.Count;
                    for (int i = 0; i < 4; i++)
                    {
                        vertices.Add(corners[face[i]]);
                        uvs.Add(faceUvs[i]);
                    }
                    triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                _box = mesh;
                return _box;
            }
        }

        /// <summary>Low-poly UV sphere (radius 0.5) with 0..1 UVs, for shells and shards.</summary>
        public static Mesh Sphere
        {
            get
            {
                if (_sphere != null) return _sphere;
                const int slices = 16;
                const int stacks = 10;
                var mesh = new Mesh { name = "FxSphere" };
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                for (int y = 0; y <= stacks; y++)
                {
                    float v = y / (float)stacks;
                    float phi = v * Mathf.PI;
                    for (int x = 0; x <= slices; x++)
                    {
                        float u = x / (float)slices;
                        float theta = u * Mathf.PI * 2f;
                        vertices.Add(new Vector3(
                            Mathf.Sin(phi) * Mathf.Cos(theta) * 0.5f,
                            Mathf.Cos(phi) * 0.5f,
                            Mathf.Sin(phi) * Mathf.Sin(theta) * 0.5f));
                        uvs.Add(new Vector2(u, v));
                    }
                }
                int row = slices + 1;
                for (int y = 0; y < stacks; y++)
                {
                    for (int x = 0; x < slices; x++)
                    {
                        int a = y * row + x;
                        int b = a + row;
                        triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
                }
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                _sphere = mesh;
                return _sphere;
            }
        }

        /// <summary>
        /// Flat arc band in the XZ plane at radius 1, width 0.16, from -85 to +85 degrees around +Z.
        /// u runs along the arc (0 tail, 1 head), v across the width.
        /// </summary>
        public static Mesh ArcStrip
        {
            get
            {
                if (_arcStrip != null) return _arcStrip;
                _arcStrip = BuildArcStrip(0.16f, 18);
                return _arcStrip;
            }
        }

        /// <summary>Arc band with a custom width ratio (width / radius). Cached per width.</summary>
        public static Mesh ArcStripWidth(float widthRatio)
        {
            int key = Mathf.Max(1, Mathf.RoundToInt(widthRatio * 1000f));
            if (ArcStrips.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            Mesh mesh = BuildArcStrip(key / 1000f, 18);
            ArcStrips[key] = mesh;
            return mesh;
        }

        static Mesh BuildArcStrip(float width, int segments)
        {
            var mesh = new Mesh { name = "FxArcStrip" };
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            const float start = -85f;
            const float end = 85f;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float angle = Mathf.Lerp(start, end, t) * Mathf.Deg2Rad;
                float sin = Mathf.Sin(angle);
                float cos = Mathf.Cos(angle);
                vertices.Add(new Vector3(sin * (1f - width * 0.5f), 0f, cos * (1f - width * 0.5f)));
                vertices.Add(new Vector3(sin * (1f + width * 0.5f), 0f, cos * (1f + width * 0.5f)));
                uvs.Add(new Vector2(t, 0f));
                uvs.Add(new Vector2(t, 1f));
                if (i < segments)
                {
                    int a = i * 2;
                    triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
