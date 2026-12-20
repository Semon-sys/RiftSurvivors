using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using UnityEngine;

namespace RiftSurvivors.Systems
{
    /// <summary>Base stats + character + items + permanent tome upgrades → final stats.</summary>
    public static class StatPipeline
    {
        public static PlayerStats Compute(PlayerStats baseStats, CharacterDefinition character, IReadOnlyList<ItemDefinition> items,
            int tomeMight = 0, int tomeVitality = 0, int tomeHaste = 0)
        {
            PlayerStats stats = baseStats.Clone();

            if (character != null)
            {
                stats.MaxHp += Mathf.RoundToInt(character.HpBonus);
                stats.MoveSpeed *= character.SpeedMult;
                stats.Damage *= character.DamageMult;
                stats.FireRate *= character.FireRateMult;
                stats.CritChance += character.CritBonus;
            }

            stats.Damage *= 1f + 0.05f * tomeMight;
            stats.MaxHp += tomeVitality;
            stats.FireRate *= 1f + 0.04f * tomeHaste;

            if (items != null)
            {
                var counts = new Dictionary<ItemEffect, int>();
                for (int i = 0; i < items.Count; i++)
                {
                    ItemDefinition item = items[i];
                    if (item == null) continue;
                    counts.TryGetValue(item.Effect, out int previous);
                    Apply(stats, item, Mathf.Pow(0.85f, previous));
                    counts[item.Effect] = previous + 1;
                }
            }

            stats.MaxHp = Mathf.Max(1, stats.MaxHp);
            return stats;
        }

        /// <summary>Rarity multiplier for percentage item effects (Common 1.0 → Legendary 2.1).</summary>
        public static float RarityMultiplier(RarityTier rarity) => RarityTiers.StatMultiplier(rarity);

        static void Apply(PlayerStats stats, ItemDefinition item, float diminishing)
        {
            if (item == null) return;
            // Diminishing returns first, then rarity scaling; integer effects below stay unscaled.
            float magnitude = item.Magnitude * diminishing;
            float percent = magnitude * RarityTiers.StatMultiplier(item.Tier);
            switch (item.Effect)
            {
                case ItemEffect.DamagePct: stats.Damage *= 1f + percent; break;
                case ItemEffect.FireRatePct: stats.FireRate *= 1f + percent; break;
                case ItemEffect.MoveSpeedPct: stats.MoveSpeed *= 1f + percent; break;
                case ItemEffect.CritChance: stats.CritChance += percent; break;
                case ItemEffect.MagnetPct: stats.Magnet *= 1f + percent; break;
                case ItemEffect.XpPct: stats.XpGain *= 1f + percent; break;
                case ItemEffect.ProjectileSpeedPct: stats.ProjectileSpeed *= 1f + percent; break;
                case ItemEffect.DashCooldownPct: stats.DashCooldown *= Mathf.Max(0.1f, 1f - percent); break;
                case ItemEffect.Lifesteal: stats.Lifesteal += percent; break;
                case ItemEffect.ProjectileSizePct: stats.ProjectileSize *= 1f + percent; break;
                case ItemEffect.SilverGain: stats.SilverGain *= 1f + percent; break;
                case ItemEffect.MaxHp: stats.MaxHp += Mathf.RoundToInt(item.Magnitude); break;
                case ItemEffect.Regen: stats.RegenInterval = stats.RegenInterval <= 0f ? item.Magnitude : Mathf.Min(stats.RegenInterval, item.Magnitude); break;
                case ItemEffect.Armor: stats.Armor += Mathf.RoundToInt(item.Magnitude); break;
                case ItemEffect.Projectiles: stats.Projectiles += Mathf.RoundToInt(item.Magnitude); break;
                case ItemEffect.Pierce: stats.Pierce += Mathf.RoundToInt(item.Magnitude); break;
                case ItemEffect.Homing: stats.Homing = true; break;
                case ItemEffect.ExplodeOnKill: stats.ExplodeOnKill += 1; break;
                case ItemEffect.ChainOnHit: stats.ChainOnHit += 1; break;
                case ItemEffect.Thorns: stats.Thorns += 1; break;
            }
        }
    }
}
