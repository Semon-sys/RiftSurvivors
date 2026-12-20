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
                for (int i = 0; i < items.Count; i++) Apply(stats, items[i]);

            stats.MaxHp = Mathf.Max(1, stats.MaxHp);
            return stats;
        }

        static void Apply(PlayerStats stats, ItemDefinition item)
        {
            if (item == null) return;
            switch (item.Effect)
            {
                case ItemEffect.DamagePct: stats.Damage *= 1f + item.Magnitude; break;
                case ItemEffect.FireRatePct: stats.FireRate *= 1f + item.Magnitude; break;
                case ItemEffect.MoveSpeedPct: stats.MoveSpeed *= 1f + item.Magnitude; break;
                case ItemEffect.MaxHp: stats.MaxHp += Mathf.RoundToInt(item.Magnitude); break;
                case ItemEffect.CritChance: stats.CritChance += item.Magnitude; break;
                case ItemEffect.MagnetPct: stats.Magnet *= 1f + item.Magnitude; break;
                case ItemEffect.XpPct: stats.XpGain *= 1f + item.Magnitude; break;
                case ItemEffect.ProjectileSpeedPct: stats.ProjectileSpeed *= 1f + item.Magnitude; break;
                case ItemEffect.DashCooldownPct: stats.DashCooldown *= 1f - item.Magnitude; break;
                case ItemEffect.Regen: stats.RegenInterval = stats.RegenInterval <= 0f ? item.Magnitude : Mathf.Min(stats.RegenInterval, item.Magnitude); break;
                case ItemEffect.Armor: stats.Armor += Mathf.RoundToInt(item.Magnitude); break;
                case ItemEffect.Lifesteal: stats.Lifesteal += item.Magnitude; break;
                case ItemEffect.Projectiles: stats.Projectiles += Mathf.RoundToInt(item.Magnitude); break;
                case ItemEffect.Pierce: stats.Pierce += Mathf.RoundToInt(item.Magnitude); break;
                case ItemEffect.Homing: stats.Homing = true; break;
                case ItemEffect.ProjectileSizePct: stats.ProjectileSize *= 1f + item.Magnitude; break;
                case ItemEffect.ExplodeOnKill: stats.ExplodeOnKill += 1; break;
                case ItemEffect.ChainOnHit: stats.ChainOnHit += 1; break;
                case ItemEffect.Thorns: stats.Thorns += 1; break;
                case ItemEffect.SilverGain: stats.SilverGain *= 1f + item.Magnitude; break;
            }
        }
    }
}
