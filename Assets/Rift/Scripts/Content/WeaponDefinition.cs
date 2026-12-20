using System.Collections.Generic;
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
        {
            Id = id;
            Name = name;
            Archetype = archetype;
            Color = color;
            BaseDamage = baseDamage;
            BaseCooldown = baseCooldown;
            Description = description;
            Rarity = rarity;
        }

        public string Id { get; }
        public string Name { get; }
        public WeaponArchetype Archetype { get; }
        public Color Color { get; }
        public float BaseDamage { get; }
        public float BaseCooldown { get; }
        public string Description { get; }
        public RarityTier Rarity { get; }
        public int MaxLevel => 8;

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
                2.4f, 0.7f, "A heavy bow that fires a single piercing arrow.", RarityTier.Uncommon),
            new WeaponDefinition("boomerang_bone", "BOOMERANG BONE", WeaponArchetype.Bolt, Fx.Palette.Amber,
                1.8f, 0.55f, "Throws a bone that curves back through the horde.", RarityTier.Common),
            new WeaponDefinition("storm_staff", "STORM STAFF", WeaponArchetype.Nova, Fx.Palette.Cyan,
                3.2f, 1.7f, "Calls a crackling storm burst around you.", RarityTier.Rare),
            new WeaponDefinition("flame_staff", "FLAME STAFF", WeaponArchetype.Bolt, Fx.Palette.Red,
                2.0f, 0.5f, "Hurls searing bolts that hit harder than they look.", RarityTier.Uncommon),
            new WeaponDefinition("frost_aura", "FROST AURA", WeaponArchetype.Aura, Fx.Palette.Cyan,
                1.4f, 0.5f, "A chilling ring that chips at everything nearby.", RarityTier.Rare),
            new WeaponDefinition("orbit_hammers", "ORBIT HAMMERS", WeaponArchetype.Orbit, Fx.Palette.Amber,
                2.2f, 0.35f, "Heavy hammers orbit you and crush what they touch.", RarityTier.Epic),
            new WeaponDefinition("aegis_shield", "AEGIS SHIELD", WeaponArchetype.Nova, Fx.Palette.Lime,
                2.0f, 1.2f, "Slams a shield wave outward, clearing space.", RarityTier.Rare),
            new WeaponDefinition("whirlwind", "WHIRLWIND", WeaponArchetype.Nova, Fx.Palette.Magenta,
                1.6f, 0.8f, "Spins up a tight vortex of repeated hits.", RarityTier.Epic),
            new WeaponDefinition("void_orb", "VOID ORB", WeaponArchetype.Aura, Fx.Palette.Violet,
                2.8f, 0.6f, "A void sphere gnaws at everything in range.", RarityTier.Legendary)
        };

        public static WeaponDefinition Get(string id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }
    }
}
