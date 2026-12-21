using System.Collections.Generic;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.Content
{
    public enum WeaponArchetype
    {
        Bolt,
        Cleave,
        Orbit,
        Nova,
        Burst,
        Aura
    }

    /// <summary>Static weapon data. Levels scale damage up and cooldown down; level 8 evolves.</summary>
    public sealed class WeaponDefinition
    {
        public WeaponDefinition(string id, string name, WeaponArchetype archetype, Color color,
            float baseDamage, float baseCooldown, string description)
            : this(id, name, archetype, color, baseDamage, baseCooldown, description, RarityTier.Common)
        {
        }

        public WeaponDefinition(string id, string name, WeaponArchetype archetype, Color color,
            float baseDamage, float baseCooldown, string description, RarityTier rarity)
            : this(id, name, archetype, color, baseDamage, baseCooldown, description, rarity,
                DefaultBehavior(archetype))
        {
        }

        public WeaponDefinition(string id, string name, WeaponArchetype archetype, Color color,
            float baseDamage, float baseCooldown, string description, WeaponBehavior behavior)
            : this(id, name, archetype, color, baseDamage, baseCooldown, description, RarityTier.Common, behavior)
        {
        }

        public WeaponDefinition(string id, string name, WeaponArchetype archetype, Color color,
            float baseDamage, float baseCooldown, string description, RarityTier rarity, WeaponBehavior behavior)
        {
            Id = id;
            Name = name;
            Archetype = archetype;
            Color = color;
            BaseDamage = baseDamage;
            BaseCooldown = baseCooldown;
            Description = description;
            Rarity = rarity;
            Behavior = behavior;
            ApplyBehaviorDefaults();
        }

        public string Id { get; }
        public string Name { get; }
        public WeaponArchetype Archetype { get; }
        public Color Color { get; }
        public float BaseDamage { get; }
        public float BaseCooldown { get; }
        public string Description { get; }
        public RarityTier Rarity { get; }
        /// <summary>Firing identity used by WeaponRunner.BehaviorOf and the director's fire switch.</summary>
        public WeaponBehavior Behavior { get; }
        public int MaxLevel => 8;

        // Per-behavior tuning, seeded from Behavior in the constructor and tweakable afterwards.
        public int BounceCount { get; set; }
        public int PierceCount { get; set; }
        public int ChainCount { get; set; }
        public int OrbitCount { get; set; }
        public float BehaviorRadius { get; set; }
        public float PullStrength { get; set; }

        /// <summary>Archetype-to-behavior compatibility mapping for definitions without an explicit behavior.</summary>
        public static WeaponBehavior DefaultBehavior(WeaponArchetype archetype) => archetype switch
        {
            WeaponArchetype.Cleave => WeaponBehavior.Cleave,
            WeaponArchetype.Bolt => WeaponBehavior.Bolt,
            WeaponArchetype.Orbit => WeaponBehavior.Orbit,
            WeaponArchetype.Nova => WeaponBehavior.Nova,
            WeaponArchetype.Burst => WeaponBehavior.Fireball,
            _ => WeaponBehavior.FrostRing // Aura
        };

        void ApplyBehaviorDefaults()
        {
            BehaviorRadius = 2.5f;
            switch (Behavior)
            {
                case WeaponBehavior.Cleave: BehaviorRadius = 2.8f; break;
                case WeaponBehavior.Nova: BehaviorRadius = 3f; break;
                case WeaponBehavior.Orbit: OrbitCount = 2; BehaviorRadius = 2f; break;
                case WeaponBehavior.Hammer: OrbitCount = 2; BehaviorRadius = 2.6f; break;
                case WeaponBehavior.Boomerang: BounceCount = 1; break;
                case WeaponBehavior.Chain: ChainCount = 3; break;
                case WeaponBehavior.Pierce: PierceCount = 2; break;
                case WeaponBehavior.FrostRing: BehaviorRadius = 3.4f; break;
                case WeaponBehavior.Whirlwind: BehaviorRadius = 2.6f; break;
                case WeaponBehavior.VoidPull: BehaviorRadius = 4f; PullStrength = 2.5f; break;
                case WeaponBehavior.ShieldBurst: BehaviorRadius = 4.5f; break;
                case WeaponBehavior.Fireball: BehaviorRadius = 2.2f; break;
            }
        }

        public float DamageAt(int level) => BaseDamage * (1f + 0.25f * (Mathf.Max(1, level) - 1));
        public float CooldownAt(int level) => BaseCooldown * Mathf.Pow(0.95f, Mathf.Max(1, level) - 1);
        public string NameAt(int level) => level >= MaxLevel ? "EVOLVED " + Name : Name;
    }

    public static class WeaponDatabase
    {
        public static readonly List<WeaponDefinition> All = new List<WeaponDefinition>
        {
            new WeaponDefinition("blade", "RIFT BLADE", WeaponArchetype.Cleave, Fx.Palette.Cyan,
                4f, 0.6f, "Slashes enemies in a wide arc around you."),
            new WeaponDefinition("bolter", "BOLTER", WeaponArchetype.Bolt, Fx.Palette.Magenta,
                1.5f, 0.45f, "Fires homing bolts at the nearest enemy."),
            new WeaponDefinition("halo", "HALO", WeaponArchetype.Orbit, Fx.Palette.Lime,
                1.2f, 0.25f, "Two blades orbit you, shredding anything they touch."),
            new WeaponDefinition("pulse", "PULSE", WeaponArchetype.Nova, Fx.Palette.Amber,
                2.5f, 1.4f, "Releases a shockwave that damages everything nearby."),
            new WeaponDefinition("scatter", "SCATTER", WeaponArchetype.Burst, Fx.Palette.Violet,
                2.2f, 0.9f, "Blasts a shotgun spread of short-range bolts."),
            new WeaponDefinition("aura", "RIFT AURA", WeaponArchetype.Aura, Fx.Palette.Lime,
                1.6f, 0.45f, "A burning aura damages everything around you."),
            new WeaponDefinition("hunter_bow", "HUNTER BOW", WeaponArchetype.Bolt, Fx.Palette.Cyan,
                2.4f, 0.7f, "A heavy bow that fires a single piercing arrow.", RarityTier.Uncommon, WeaponBehavior.Pierce),
            new WeaponDefinition("boomerang_bone", "BOOMERANG BONE", WeaponArchetype.Bolt, Fx.Palette.Amber,
                1.8f, 0.55f, "Throws a bone that curves back through the horde.", RarityTier.Common, WeaponBehavior.Boomerang),
            new WeaponDefinition("storm_staff", "STORM STAFF", WeaponArchetype.Nova, Fx.Palette.Cyan,
                3.2f, 1.7f, "Calls a crackling storm burst around you.", RarityTier.Rare, WeaponBehavior.Chain),
            new WeaponDefinition("flame_staff", "FLAME STAFF", WeaponArchetype.Bolt, Fx.Palette.Red,
                2.0f, 0.5f, "Hurls searing bolts that hit harder than they look.", RarityTier.Uncommon, WeaponBehavior.Fireball),
            new WeaponDefinition("frost_aura", "FROST AURA", WeaponArchetype.Aura, Fx.Palette.Cyan,
                1.4f, 0.5f, "A chilling ring that chips at everything nearby.", RarityTier.Rare, WeaponBehavior.FrostRing),
            new WeaponDefinition("orbit_hammers", "ORBIT HAMMERS", WeaponArchetype.Orbit, Fx.Palette.Amber,
                2.2f, 0.35f, "Heavy hammers orbit you and crush what they touch.", RarityTier.Epic, WeaponBehavior.Hammer),
            new WeaponDefinition("aegis_shield", "AEGIS SHIELD", WeaponArchetype.Nova, Fx.Palette.Lime,
                2.0f, 1.2f, "Slams a shield wave outward, clearing space.", RarityTier.Rare, WeaponBehavior.ShieldBurst),
            new WeaponDefinition("whirlwind", "WHIRLWIND", WeaponArchetype.Nova, Fx.Palette.Magenta,
                1.6f, 0.8f, "Spins up a tight vortex of repeated hits.", RarityTier.Epic, WeaponBehavior.Whirlwind),
            new WeaponDefinition("void_orb", "VOID ORB", WeaponArchetype.Aura, Fx.Palette.Violet,
                2.8f, 0.6f, "A void sphere gnaws at everything in range.", RarityTier.Legendary, WeaponBehavior.VoidPull)
        };

        public static WeaponDefinition Get(string id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }
    }
}
