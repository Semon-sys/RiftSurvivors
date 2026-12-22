using System.Collections.Generic;
using NUnit.Framework;
using RiftSurvivors.Core;
using RiftSurvivors.Visuals;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Master-map remix coverage: exact sector seams across many remixes, whole-map
    /// accessibility and climbability, per-seed remix variety, exact height sampling
    /// against the rendered chunk colliders, and no Minecraft-style vertical cliffs
    /// on the walkable road network.
    /// </summary>
    public class MasterMapRemixTests
    {
        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            _root = null;
            TerrainField.Rebuild(0);
        }

        static readonly int[] Seeds = { 0, 3, 707, 4242, 12345, 31337, 8, 55, 9001, 777 };

        [Test]
        public void AllNineSectorSeamsStitchCleanly()
        {
            foreach (int seed in Seeds)
            {
                var builder = new GenerativeMapBuilder(seed);
                float half = builder.WorldSize * 0.5f;
                float domain = half / 3f; // 70: the interior sector borders
                float maxSeam = 0f;

                for (int line = 0; line < 4; line++)
                {
                    bool vertical = line >= 2;
                    float fixedCoord = line % 2 == 0 ? -domain : domain;
                    for (float t = -half + 5f; t <= half - 5f; t += 2.5f)
                    {
                        float a = vertical
                            ? builder.SampleHeight(fixedCoord - 0.01f, t)
                            : builder.SampleHeight(t, fixedCoord - 0.01f);
                        float b = vertical
                            ? builder.SampleHeight(fixedCoord + 0.01f, t)
                            : builder.SampleHeight(t, fixedCoord + 0.01f);
                        maxSeam = Mathf.Max(maxSeam, Mathf.Abs(a - b));
                    }
                }

                Assert.Less(maxSeam, 0.05f, "seed " + seed + " seam delta " + maxSeam);
            }
        }

        [Test]
        public void WholeRemixedMapIsAccessibleAndClimbable()
        {
            // The flood fill only crosses edges rising at most 30 degrees.
            Assert.AreEqual(30f, Mathf.Atan(GenerativeMapBuilder.MaxWalkRise / GenerativeMapBuilder.GridStep) * Mathf.Rad2Deg, 0.05f,
                "the walkable rise is the 30-degree slope limit");

            foreach (int seed in Seeds)
            {
                var builder = new GenerativeMapBuilder(seed);
                Assert.IsTrue(builder.AllPoisReachable(), "seed " + seed + ": every plaza is walkable from spawn");
                Assert.GreaterOrEqual(builder.ReachableFraction(), 0.95f, "seed " + seed + ": almost the whole map is walkable");
            }
        }

        [Test]
        public void DifferentSeedsProduceDistinctRemixes()
        {
            var first = new GenerativeMapBuilder(12345);
            var second = new GenerativeMapBuilder(67890);

            Assert.AreNotEqual(first.Config.Describe(), second.Config.Describe(),
                "two runs must remix the master map differently");
            Assert.AreNotEqual(first.Poi("BossPortal").Position, second.Poi("BossPortal").Position,
                "the boss plaza moves between runs");

            var repeat = new GenerativeMapBuilder(12345);
            Assert.AreEqual(first.Config.Describe(), repeat.Config.Describe(), "the same seed remixes identically");
            Assert.AreEqual(first.Poi("Spawn").Position, repeat.Poi("Spawn").Position);
            Assert.AreEqual(first.Poi("BossPortal").Position, repeat.Poi("BossPortal").Position);
        }

        [Test]
        public void SampleHeightMatchesExactMeshSurface()
        {
            TerrainField.Rebuild(707);
            _root = new GameObject("MasterMapMeshTest");
            TerrainBuilder terrain = TerrainBuilder.Create(_root.transform);
            Assert.AreEqual(9, terrain.ChunkCount, "one chunk mesh per sector");

            MeshCollider[] colliders = _root.GetComponentsInChildren<MeshCollider>();
            Assert.AreEqual(9, colliders.Length);

            var random = new System.Random(707);
            int checkedPoints = 0;
            float maxError = 0f;
            foreach (MeshCollider collider in colliders)
            {
                Bounds bounds = collider.bounds;
                for (int s = 0; s < 24; s++)
                {
                    float x = Mathf.Lerp(bounds.min.x + 1f, bounds.max.x - 1f, (float)random.NextDouble());
                    float z = Mathf.Lerp(bounds.min.z + 1f, bounds.max.z - 1f, (float)random.NextDouble());
                    var ray = new Ray(new Vector3(x, 300f, z), Vector3.down);
                    Assert.IsTrue(collider.Raycast(ray, out RaycastHit hit, 700f), "chunk must cover " + x + "," + z);
                    maxError = Mathf.Max(maxError, Mathf.Abs(hit.point.y - TerrainField.SampleHeight(x, z)));
                    checkedPoints++;
                }
            }

            Assert.GreaterOrEqual(checkedPoints, 200);
            Assert.Less(maxError, 0.05f, "SampleHeight must match the rendered mesh (max " + maxError + ")");
        }

        [Test]
        public void ZeroMinecraftVoxelCliffsOnWalkPaths()
        {
            foreach (int seed in Seeds)
            {
                var builder = new GenerativeMapBuilder(seed);
                float half = builder.WorldSize * 0.5f;
                float domain = half / 3f;

                // Every sector border is a road valley: walk it and require no vertical
                // step and no slope above the climbable limit.
                for (int line = 0; line < 4; line++)
                {
                    bool vertical = line >= 2;
                    float fixedCoord = line % 2 == 0 ? -domain : domain;
                    float previous = float.NaN;
                    // Skip the outer 45 units where the border mountain ring legitimately
                    // climbs over the road line.
                    for (float t = -half + 45f; t <= half - 45f; t += GenerativeMapBuilder.GridStep)
                    {
                        float h = vertical ? builder.SampleHeight(fixedCoord, t) : builder.SampleHeight(t, fixedCoord);
                        if (!float.IsNaN(previous))
                        {
                            float rise = Mathf.Abs(h - previous);
                            Assert.LessOrEqual(rise, GenerativeMapBuilder.MaxWalkRise + 0.05f,
                                "seed " + seed + " road has a voxel-style step of " + rise);
                        }
                        previous = h;
                    }
                }
            }
        }
    }
}
