using RiftSurvivors.Visuals;
using NUnit.Framework;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    public class TerrainFieldTests
    {
        [Test]
        public void CenterIsFlat()
        {
            Assert.AreEqual(0f, TerrainField.HeightAt(0f, 0f), 0.001f);
            Assert.AreEqual(0f, TerrainField.HeightAt(2f, -3f), 0.001f);
        }

        [Test]
        public void MountainsRiseTowardsTheEdge()
        {
            float inner = 0f;
            float outer = 0f;
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                inner += TerrainField.HeightAt(Mathf.Cos(a) * 10f, Mathf.Sin(a) * 10f);
                outer += TerrainField.HeightAt(Mathf.Cos(a) * 45f, Mathf.Sin(a) * 45f);
            }
            inner /= 16f;
            outer /= 16f;
            Assert.Greater(outer, inner + 4f, "mountains should dominate near the edge");
            Assert.Greater(outer, 5f);
        }

        [Test]
        public void IsDeterministic()
        {
            for (int i = 0; i < 20; i++)
            {
                float x = i * 3.7f - 30f;
                float z = i * -2.3f + 11f;
                Assert.AreEqual(TerrainField.HeightAt(x, z), TerrainField.HeightAt(x, z), 0.000001f);
            }
        }

        [Test]
        public void IsFiniteEverywhere()
        {
            for (int x = -55; x <= 55; x += 5)
                for (int z = -55; z <= 55; z += 5)
                    Assert.IsFalse(float.IsNaN(TerrainField.HeightAt(x, z)) || float.IsInfinity(TerrainField.HeightAt(x, z)));
        }

        [Test]
        public void SnapKeepsXZAndSetsY()
        {
            var p = TerrainField.Snap(new Vector3(10f, 99f, -7f));
            Assert.AreEqual(10f, p.x);
            Assert.AreEqual(-7f, p.z);
            Assert.AreEqual(TerrainField.HeightAt(10f, -7f), p.y, 0.0001f);
        }
    }
}
