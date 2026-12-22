using System.Collections.Generic;
using RiftSurvivors.Core;

namespace RiftSurvivors.Content
{
    /// <summary>What an in-run tome boosts when it is levelled.</summary>
    public enum TomeEffect
    {
        Might,
        Quantity,
        Haste,
        Size,
        Precision,
        Agility,
        Wisdom,
        Fortune,
        Prosperity,
        Torment,
        Vigor,
        Regeneration,
        Armor,
        Magnetism,
        Velocity,
        Lifesteal,
        Thorns,
        Wind
    }

    /// <summary>Run-only tome: picked from level-up offers, stacks up to MaxLevel and applies to PlayerStats.</summary>
    public sealed class InRunTomeDefinition
    {
        public InRunTomeDefinition(string id, string name, TomeEffect effect, string description, float perLevel = 0.1f)
        {
            Id = id;
            Name = name;
            Effect = effect;
            Description = description;
            PerLevel = perLevel;
        }

        public string Id { get; }
        public string Name { get; }
        public TomeEffect Effect { get; }
        public string Description { get; }
        public float PerLevel { get; }
        public int MaxLevel => 5;

        public string NameAt(int level) => level <= 1 ? Name : Name + " +" + (level - 1);

        /// <summary>Applies the tome at the given level to an existing stat block (no new PlayerStats fields).</summary>
        public void Apply(PlayerStats stats, int level)
        {
            if (stats == null || level <= 0) return;
            float amount = PerLevel * level;
            switch (Effect)
            {
                case TomeEffect.Might:
                    stats.Damage *= 1f + amount;
                    break;
                case TomeEffect.Quantity:
                    stats.Projectiles += level;
                    break;
                case TomeEffect.Haste:
                    stats.FireRate *= 1f + amount;
                    break;
                case TomeEffect.Size:
                    stats.ProjectileSize *= 1f + amount;
                    break;
                case TomeEffect.Precision:
                    stats.CritChance += amount;
                    break;
                case TomeEffect.Agility:
                    stats.MoveSpeed *= 1f + amount;
                    break;
                case TomeEffect.Wisdom:
                    stats.XpGain *= 1f + amount;
                    break;
                case TomeEffect.Fortune:
                    // No luck stat exists yet: fortune feeds the closest luck-like fields.
                    stats.CritChance += amount * 0.5f;
                    stats.Magnet *= 1f + amount * 0.5f;
                    break;
                case TomeEffect.Prosperity:
                    stats.SilverGain *= 1f + amount;
                    break;
                case TomeEffect.Torment:
                    // Cursed tome: big damage for a smaller health pool.
                    stats.Damage *= 1f + amount * 2f;
                    stats.MaxHp = System.Math.Max(1, stats.MaxHp - level);
                    break;
                case TomeEffect.Vigor:
                    stats.MaxHp += level;
                    break;
                case TomeEffect.Regeneration:
                    stats.RegenInterval = stats.RegenInterval <= 0f
                        ? 8f
                        : System.Math.Max(1f, stats.RegenInterval * (1f - amount));
                    break;
                case TomeEffect.Armor:
                    stats.Armor += level;
                    break;
                case TomeEffect.Magnetism:
                    stats.Magnet *= 1f + amount;
                    break;
                case TomeEffect.Velocity:
                    stats.ProjectileSpeed *= 1f + amount;
                    break;
                case TomeEffect.Lifesteal:
                    stats.Lifesteal += amount;
                    break;
                case TomeEffect.Thorns:
                    stats.Thorns += level;
                    break;
                case TomeEffect.Wind:
                    stats.DashCooldown = System.Math.Max(0.2f, stats.DashCooldown * (1f - amount));
                    break;
            }
        }
    }

    public static class TomeDatabase
    {
        public static readonly List<InRunTomeDefinition> All = new List<InRunTomeDefinition>
        {
            new InRunTomeDefinition("might", "TOME OF MIGHT", TomeEffect.Might, "Damage +10% per level.", 0.10f),
            new InRunTomeDefinition("quantity", "TOME OF QUANTITY", TomeEffect.Quantity, "+1 projectile per level.", 1f),
            new InRunTomeDefinition("haste", "TOME OF HASTE", TomeEffect.Haste, "Fire rate +8% per level.", 0.08f),
            new InRunTomeDefinition("tome_size", "TOME OF SIZE", TomeEffect.Size, "Projectiles 10% bigger per level.", 0.10f),
            new InRunTomeDefinition("precision", "TOME OF PRECISION", TomeEffect.Precision, "Crit chance +5% per level.", 0.05f),
            new InRunTomeDefinition("agility", "TOME OF AGILITY", TomeEffect.Agility, "Move speed +6% per level.", 0.06f),
            new InRunTomeDefinition("wisdom", "TOME OF WISDOM", TomeEffect.Wisdom, "XP gain +12% per level.", 0.12f),
            new InRunTomeDefinition("fortune", "TOME OF FORTUNE", TomeEffect.Fortune, "Crit chance and pickup radius grow (closest luck stats).", 0.06f),
            new InRunTomeDefinition("prosperity", "TOME OF PROSPERITY", TomeEffect.Prosperity, "Silver gain +15% per level.", 0.15f),
            new InRunTomeDefinition("torment", "TOME OF TORMENT", TomeEffect.Torment, "Damage +20% per level, but -1 max integrity per level.", 0.10f),
            new InRunTomeDefinition("vigor", "TOME OF VIGOR", TomeEffect.Vigor, "+1 max integrity per level.", 1f),
            new InRunTomeDefinition("regeneration", "TOME OF REGENERATION", TomeEffect.Regeneration, "Mend faster: regen interval -12% per level.", 0.12f),
            new InRunTomeDefinition("armor", "TOME OF ARMOR", TomeEffect.Armor, "+1 armor per level.", 1f),
            new InRunTomeDefinition("magnetism", "TOME OF MAGNETISM", TomeEffect.Magnetism, "Pickup radius +15% per level.", 0.15f),
            new InRunTomeDefinition("velocity", "TOME OF VELOCITY", TomeEffect.Velocity, "Projectile speed +10% per level.", 0.10f),
            new InRunTomeDefinition("lifesteal", "TOME OF LIFESTEAL", TomeEffect.Lifesteal, "Steal 2% of damage as health per level.", 0.02f),
            new InRunTomeDefinition("thorns", "TOME OF THORNS", TomeEffect.Thorns, "+1 thorns per level.", 1f),
            new InRunTomeDefinition("wind", "TOME OF WIND", TomeEffect.Wind, "Dash cooldown -8% per level.", 0.08f)
        };

        public static InRunTomeDefinition Get(string id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }
    }
}
