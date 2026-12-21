using NUnit.Framework;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Movement and camera feel constants. PlayerController keeps its air-control
    /// numbers private (AirSpeedMultiplier = 1.6, so the airborne cap is
    /// MoveSpeed * 1.6), so the cap is documented here against the public
    /// PlayerStats defaults it multiplies and the camera bounds it feeds.
    /// </summary>
    public class MovementAndCameraTests
    {
        [Test]
        public void PlayerStatsDefaultsMatchTheTuningSheet()
        {
            var stats = new PlayerStats();
            Assert.AreEqual(1.5f, stats.Damage, 0.0001f);
            Assert.AreEqual(2.2f, stats.FireRate, 0.0001f);
            Assert.AreEqual(6.5f, stats.MoveSpeed, 0.0001f);
            Assert.AreEqual(22f, stats.ProjectileSpeed, 0.0001f);
            Assert.AreEqual(1, stats.Projectiles);
            Assert.AreEqual(0, stats.Pierce);
            Assert.AreEqual(3.5f, stats.Magnet, 0.0001f);
            Assert.AreEqual(0.05f, stats.CritChance, 0.0001f);
            Assert.AreEqual(5, stats.MaxHp);
            Assert.AreEqual(2.4f, stats.DashCooldown, 0.0001f);
            Assert.AreEqual(1f, stats.XpGain, 0.0001f);
            Assert.AreEqual(1f, stats.ProjectileSize, 0.0001f);
            Assert.AreEqual(1f, stats.SilverGain, 0.0001f);
            Assert.AreEqual(0, stats.Armor);
            Assert.AreEqual(0f, stats.Lifesteal, 0.0001f);
            Assert.AreEqual(0f, stats.Thorns, 0.0001f);
            Assert.IsFalse(stats.Homing);
        }

        [Test]
        public void ShotIntervalTracksFireRate()
        {
            var stats = new PlayerStats();
            Assert.AreEqual(1f / 2.2f, stats.ShotInterval, 0.0001f);
            stats.Apply("firerate");
            Assert.AreEqual(1f / (2.2f * 1.22f), stats.ShotInterval, 0.0001f);
        }

        [Test]
        public void MovementUpgradesScaleFromDefaults()
        {
            var stats = new PlayerStats();
            Assert.IsTrue(stats.Apply("speed"));
            Assert.AreEqual(6.5f * 1.12f, stats.MoveSpeed, 0.0001f);

            Assert.IsTrue(stats.Apply("dash"));
            Assert.AreEqual(2.4f * 0.75f, stats.DashCooldown, 0.0001f);
            Assert.IsTrue(stats.Apply("dash"));
            Assert.AreEqual(2.4f * 0.75f * 0.75f, stats.DashCooldown, 0.0001f);

            Assert.IsFalse(stats.Apply("not_an_upgrade"));
        }

        [Test]
        public void CloneDoesNotShareStateWithTheOriginal()
        {
            var stats = new PlayerStats();
            PlayerStats clone = stats.Clone();
            clone.Damage = 99f;
            clone.MaxHp = 99;

            Assert.AreEqual(1.5f, stats.Damage, 0.0001f);
            Assert.AreEqual(5, stats.MaxHp);
        }

        [Test]
        public void ThirdPersonCameraZoomBoundsAreSixToEighteen()
        {
            var go = new GameObject("CameraBounds");
            try
            {
                var camera = go.AddComponent<ThirdPersonCamera>();
                Assert.AreEqual(6f, camera.MinDistance, 0.0001f);
                Assert.AreEqual(18f, camera.MaxDistance, 0.0001f);
                Assert.AreEqual(10f, camera.Distance, 0.0001f, "the default zoom sits between the bounds");
                Assert.Greater(camera.MaxDistance, camera.MinDistance);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ThirdPersonCameraLookAndFollowDefaultsAreSane()
        {
            var go = new GameObject("CameraDefaults");
            try
            {
                var camera = go.AddComponent<ThirdPersonCamera>();
                Assert.AreEqual(-25f, camera.MinPitch, 0.0001f);
                Assert.AreEqual(80f, camera.MaxPitch, 0.0001f);
                Assert.AreEqual(0.14f, camera.Sensitivity, 0.0001f);
                Assert.AreEqual(0.01f, camera.ZoomStep, 0.0001f);
                Assert.AreEqual(14f, camera.Smooth, 0.0001f);
                Assert.AreEqual(1.2f, camera.PivotHeight, 0.0001f);
                Assert.AreEqual(5f, camera.FovKick, 0.0001f);
                Assert.IsNull(camera.Target, "EditMode construction must not require a player");
                Assert.Less(camera.MinPitch, camera.MaxPitch);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
