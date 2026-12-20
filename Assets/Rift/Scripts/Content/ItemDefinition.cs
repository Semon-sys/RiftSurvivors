using System.Collections.Generic;
using RiftSurvivors.Core;

namespace RiftSurvivors.Content
{
    public enum ItemEffect
    {
        DamagePct,
        FireRatePct,
        MoveSpeedPct,
        MaxHp,
        CritChance,
        MagnetPct,
        XpPct,
        ProjectileSpeedPct,
        DashCooldownPct,
        Regen,
        Armor,
        Lifesteal,
        Projectiles,
        Pierce,
        Homing,
        ProjectileSizePct,
        ExplodeOnKill,
        ChainOnHit,
        Thorns,
        SilverGain
    }

    /// <summary>Passive loot. Each copy stacks; stats flow through StatPipeline, procs through ItemProcs.</summary>
    public sealed class ItemDefinition
    {
        public ItemDefinition(string id, string name, ItemEffect effect, float magnitude, UpgradeRarity rarity, string tag, string description)
        {
            Id = id;
            Name = name;
            Effect = effect;
            Magnitude = magnitude;
            Rarity = rarity;
            Tag = tag;
            Description = description;
        }

        public string Id { get; }
        public string Name { get; }
        public ItemEffect Effect { get; }
        public float Magnitude { get; }
        public UpgradeRarity Rarity { get; }
        public string Tag { get; }
        public string Description { get; }
    }

    public static class ItemDatabase
    {
        public static readonly List<ItemDefinition> All = new List<ItemDefinition>
        {
            new ItemDefinition("sharp_rounds", "SHARP ROUNDS", ItemEffect.DamagePct, 0.15f, UpgradeRarity.Common, "offense", "Damage +15%"),
            new ItemDefinition("overcharge", "OVERCHARGE", ItemEffect.FireRatePct, 0.12f, UpgradeRarity.Common, "offense", "Fire rate +12%"),
            new ItemDefinition("servos", "SERVOS", ItemEffect.MoveSpeedPct, 0.10f, UpgradeRarity.Common, "mobility", "Move speed +10%"),
            new ItemDefinition("plating", "PLATING", ItemEffect.MaxHp, 1f, UpgradeRarity.Rare, "defense", "+1 max integrity"),
            new ItemDefinition("lens", "FOCUS LENS", ItemEffect.CritChance, 0.06f, UpgradeRarity.Rare, "offense", "Crit chance +6%"),
            new ItemDefinition("magnet_core", "MAGNET CORE", ItemEffect.MagnetPct, 0.40f, UpgradeRarity.Common, "utility", "Pickup radius +40%"),
            new ItemDefinition("neural_link", "NEURAL LINK", ItemEffect.XpPct, 0.20f, UpgradeRarity.Common, "utility", "XP gain +20%"),
            new ItemDefinition("rail_oil", "RAIL OIL", ItemEffect.ProjectileSpeedPct, 0.20f, UpgradeRarity.Common, "offense", "Projectile speed +20%"),
            new ItemDefinition("phase_cell", "PHASE CELL", ItemEffect.DashCooldownPct, 0.15f, UpgradeRarity.Common, "mobility", "Dash cooldown -15%"),
            new ItemDefinition("nanites", "NANITES", ItemEffect.Regen, 4f, UpgradeRarity.Rare, "defense", "Regenerate 1 HP every 4s"),
            new ItemDefinition("carapace", "CARAPACE", ItemEffect.Armor, 1f, UpgradeRarity.Rare, "defense", "Armor +1 (reduces hits)"),
            new ItemDefinition("vampiric_fang", "VAMPIRIC FANG", ItemEffect.Lifesteal, 0.08f, UpgradeRarity.Epic, "offense", "8% chance to heal on hit"),
            new ItemDefinition("splitter_lens", "SPLITTER LENS", ItemEffect.Projectiles, 1f, UpgradeRarity.Epic, "offense", "+1 projectile"),
            new ItemDefinition("piercer", "PIERCER", ItemEffect.Pierce, 1f, UpgradeRarity.Rare, "offense", "Projectiles pierce +1"),
            new ItemDefinition("seeker", "SEEKER", ItemEffect.Homing, 1f, UpgradeRarity.Epic, "offense", "Projectiles home in"),
            new ItemDefinition("heavy_core", "HEAVY CORE", ItemEffect.ProjectileSizePct, 0.20f, UpgradeRarity.Common, "offense", "Projectiles 20% bigger"),
            new ItemDefinition("volatile_core", "VOLATILE CORE", ItemEffect.ExplodeOnKill, 1f, UpgradeRarity.Rare, "proc", "Kills explode"),
            new ItemDefinition("chain_coil", "CHAIN COIL", ItemEffect.ChainOnHit, 1f, UpgradeRarity.Epic, "proc", "Hits chain to a nearby enemy"),
            new ItemDefinition("spike_mail", "SPIKE MAIL", ItemEffect.Thorns, 1f, UpgradeRarity.Common, "defense", "Reflect damage when hit"),
            new ItemDefinition("silver_tongue", "SILVER TONGUE", ItemEffect.SilverGain, 0.25f, UpgradeRarity.Rare, "utility", "Silver gain +25%")
        };

        public static ItemDefinition Get(string id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }
    }
}
