using System.Collections.Generic;
using NUnit.Framework;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay.Weapons;
using UnityEngine;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// Guards the warrior kit: the signature sword, a single-direction cleave whose
    /// reach scales with Size (Tome of Size) and never lands outside the arc, and the
    /// generic in-run tomes actually moving their stats.
    /// </summary>
    public class WarriorMechanicsTests
    {
        [Test]
        public void WarriorStartsWithTheSword()
        {
            CharacterDefinition knight = CharacterDatabase.Get("knight");
            Assert.AreEqual("blade", knight.StartingWeaponId, "the warrior's signature weapon is the sword");
            Assert.IsNotNull(WeaponDatabase.Get("blade"), "the signature weapon exists");
            foreach (CharacterDefinition character in CharacterDatabase.All)
            {
                if (!string.IsNullOrEmpty(character.StartingWeaponId))
                    Assert.IsNotNull(WeaponDatabase.Get(character.StartingWeaponId),
                        character.Id + " signature weapon exists");
            }
        }

        static List<(Vector3 center, float radius, float damage)> Swing(float size)
        {
            var calls = new List<(Vector3, float, float)>();
            var context = new WeaponFireContext
            {
                Origin = Vector3.zero,
                AimDirection = Vector3.forward,
                Damage = 10f,
                Area = 3f,
                Size = size,
                DamageArea = (center, radius, damage) => calls.Add((center, radius, damage))
            };
            new CleaveHandler().Fire(context);
            return calls;
        }

        [Test]
        public void CleaveReachScalesWithTheSizeTome()
        {
            List<(Vector3 center, float radius, float damage)> baseline = Swing(1f);
            List<(Vector3 center, float radius, float damage)> enlarged = Swing(1.5f);
            Assert.AreEqual(2, baseline.Count, "near cut + far sweep");
            Assert.AreEqual(baseline[0].radius * 1.5f, enlarged[0].radius, 0.0001f, "near lobe scales");
            Assert.AreEqual(baseline[1].radius * 1.5f, enlarged[1].radius, 0.0001f, "far lobe scales");

            // The hit never extends past the visible arc, and both cuts land in front.
            const float reach = 3f * 1.5f;
            foreach ((Vector3 center, float radius, float damage) call in enlarged)
            {
                Assert.LessOrEqual(call.center.magnitude + call.radius, reach + 0.0001f,
                    "the hit stays inside the arc the player sees");
                Assert.Greater(call.center.z, 0f, "the swing is one-directional, in front");
            }
            Assert.Greater(enlarged[0].damage, enlarged[1].damage, "the far sweep clips for less");
        }

        [Test]
        public void CleaveAimsAtTheNearestEnemyEvenBehind()
        {
            var calls = new List<(Vector3 center, float radius, float damage)>();
            var context = new WeaponFireContext
            {
                Origin = Vector3.zero,
                AimDirection = Vector3.forward,
                NearestEnemyPosition = new Vector3(0f, 0f, -8f), // behind the facing
                HasTarget = true,
                Damage = 10f,
                Area = 3f,
                Size = 1f,
                DamageArea = (center, radius, damage) => calls.Add((center, radius, damage))
            };
            new CleaveHandler().Fire(context);
            Assert.AreEqual(2, calls.Count);
            foreach ((Vector3 center, float radius, float damage) call in calls)
                Assert.Less(call.center.z, 0f, "the swing turns toward the nearest enemy");
        }

        [Test]
        public void GenericTomesEachMoveTheirStat()
        {
            var stats = new PlayerStats();
            int hp = stats.MaxHp;
            TomeDatabase.Get("vigor").Apply(stats, 2);
            Assert.AreEqual(hp + 2, stats.MaxHp, "vigor");

            stats = new PlayerStats();
            TomeDatabase.Get("armor").Apply(stats, 2);
            Assert.AreEqual(2, stats.Armor, "armor");

            stats = new PlayerStats();
            float magnet = stats.Magnet;
            TomeDatabase.Get("magnetism").Apply(stats, 2);
            Assert.Greater(stats.Magnet, magnet, "magnetism");

            stats = new PlayerStats();
            float projectileSpeed = stats.ProjectileSpeed;
            TomeDatabase.Get("velocity").Apply(stats, 2);
            Assert.Greater(stats.ProjectileSpeed, projectileSpeed, "velocity");

            stats = new PlayerStats();
            TomeDatabase.Get("lifesteal").Apply(stats, 2);
            Assert.Greater(stats.Lifesteal, 0f, "lifesteal");

            stats = new PlayerStats();
            TomeDatabase.Get("thorns").Apply(stats, 2);
            Assert.AreEqual(2, stats.Thorns, "thorns");

            stats = new PlayerStats();
            float dash = stats.DashCooldown;
            TomeDatabase.Get("wind").Apply(stats, 2);
            Assert.Less(stats.DashCooldown, dash, "wind");

            stats = new PlayerStats { RegenInterval = 10f };
            TomeDatabase.Get("regeneration").Apply(stats, 2);
            Assert.Less(stats.RegenInterval, 10f, "regeneration");
        }
    }
}
