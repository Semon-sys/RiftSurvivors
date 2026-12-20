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
        {
            Id = id;
            Name = name;
            Archetype = archetype;
            Color = color;
            BaseDamage = baseDamage;
            BaseCooldown = baseCooldown;
            Description = description;
        }

        public string Id { get; }
        public string Name { get; }
        public WeaponArchetype Archetype { get; }
        public Color Color { get; }
        public float BaseDamage { get; }
        public float BaseCooldown { get; }
        public string Description { get; }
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
                1.6f, 0.45f, "A burning aura damages everything around you.")
        };

        public static WeaponDefinition Get(string id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }
    }
}
