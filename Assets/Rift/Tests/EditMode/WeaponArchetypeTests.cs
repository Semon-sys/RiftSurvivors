using System;
using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Gameplay;
using NUnit.Framework;

namespace RiftSurvivors.Tests
{
    /// <summary>Weapon data parity: every entry has a firing identity and levels scale sensibly.</summary>
    public class WeaponArchetypeTests
    {
        static readonly string[] NewWeaponIds =
        {
            "hunter_bow", "boomerang_bone", "storm_staff", "flame_staff",
            "frost_aura", "orbit_hammers", "aegis_shield", "whirlwind", "void_orb"
        };

        [Test]
        public void EveryWeaponHasAUniqueIdAndADefinedBehavior()
        {
            Assert.AreEqual(15, WeaponDatabase.All.Count);
            var ids = new HashSet<string>();
            foreach (WeaponDefinition weapon in WeaponDatabase.All)
            {
                Assert.IsTrue(ids.Add(weapon.Id), "duplicate weapon " + weapon.Id);
                Assert.IsTrue(Enum.IsDefined(typeof(WeaponBehavior), weapon.Behavior),
                    weapon.Id + " has undefined behavior " + weapon.Behavior);
                Assert.AreEqual(8, weapon.MaxLevel);
            }
        }

        [Test]
        public void TheNineNewWeaponsAreNotAllTheSameBehavior()
        {
            var behaviors = new HashSet<WeaponBehavior>();
            foreach (string id in NewWeaponIds)
            {
                WeaponDefinition weapon = WeaponDatabase.Get(id);
                Assert.IsNotNull(weapon, "missing new weapon " + id);
                behaviors.Add(weapon.Behavior);
            }
            Assert.Greater(behaviors.Count, 1, "new weapons must play differently");
        }

        [Test]
        public void DamageScalesUpWithLevelForEveryWeapon()
        {
            foreach (WeaponDefinition weapon in WeaponDatabase.All)
            {
                Assert.AreEqual(weapon.BaseDamage, weapon.DamageAt(1), 0.0001f, weapon.Id);
                Assert.Greater(weapon.DamageAt(2), weapon.DamageAt(1), weapon.Id);
                Assert.Greater(weapon.DamageAt(8), weapon.DamageAt(7), weapon.Id);
                Assert.AreEqual(weapon.BaseDamage * 2.75f, weapon.DamageAt(8), 0.0001f, weapon.Id);
            }
        }

        [Test]
        public void CooldownScalesDownWithLevelForEveryWeapon()
        {
            foreach (WeaponDefinition weapon in WeaponDatabase.All)
            {
                Assert.AreEqual(weapon.BaseCooldown, weapon.CooldownAt(1), 0.0001f, weapon.Id);
                Assert.Less(weapon.CooldownAt(2), weapon.CooldownAt(1), weapon.Id);
                Assert.Less(weapon.CooldownAt(8), weapon.CooldownAt(7), weapon.Id);
                Assert.AreEqual(weapon.BaseCooldown * (float)Math.Pow(0.95, 7), weapon.CooldownAt(8),
                    0.0001f, weapon.Id);
            }
        }

        [Test]
        public void LevelsBelowOneClampToLevelOne()
        {
            foreach (WeaponDefinition weapon in WeaponDatabase.All)
            {
                Assert.AreEqual(weapon.DamageAt(1), weapon.DamageAt(0), 0.0001f, weapon.Id);
                Assert.AreEqual(weapon.DamageAt(1), weapon.DamageAt(-5), 0.0001f, weapon.Id);
                Assert.AreEqual(weapon.CooldownAt(1), weapon.CooldownAt(0), 0.0001f, weapon.Id);
            }
        }

        [Test]
        public void MaxLevelWeaponsAreNamedEvolved()
        {
            foreach (WeaponDefinition weapon in WeaponDatabase.All)
            {
                Assert.AreEqual(weapon.Name, weapon.NameAt(weapon.MaxLevel - 1), weapon.Id);
                StringAssert.StartsWith("EVOLVED ", weapon.NameAt(weapon.MaxLevel));
            }
        }

        [Test]
        public void BehaviorDefaultsAreSeededFromTheBehavior()
        {
            Assert.AreEqual(2, WeaponDatabase.Get("orbit_hammers").OrbitCount);
            Assert.AreEqual(2.5f, WeaponDatabase.Get("void_orb").PullStrength, 0.0001f);
            Assert.AreEqual(2, WeaponDatabase.Get("hunter_bow").PierceCount);
            Assert.AreEqual(3, WeaponDatabase.Get("storm_staff").ChainCount);
            Assert.AreEqual(1, WeaponDatabase.Get("boomerang_bone").BounceCount);
        }

        [Test]
        public void DefaultBehaviorMapsEveryArchetype()
        {
            foreach (WeaponArchetype archetype in Enum.GetValues(typeof(WeaponArchetype)))
                Assert.IsTrue(Enum.IsDefined(typeof(WeaponBehavior), WeaponDefinition.DefaultBehavior(archetype)),
                    "archetype " + archetype + " maps to an undefined behavior");
        }
    }
}
