using System;
using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;

namespace RiftSurvivors.Gameplay
{
    /// <summary>The six signature passives granted by iconic items.</summary>
    public enum IconicPassive
    {
        Executioner,
        Thorns,
        Vampiric,
        Overclock,
        Freeze,
        Greed
    }

    /// <summary>
    /// Maps iconic items (existing <see cref="ItemDatabase"/> ids) to one signature passive each
    /// and folds the passive into a rebuilt <see cref="PlayerStats"/> block. Pure static math with
    /// no scene objects, so EditMode tests can pin both the mapping and the stat deltas.
    /// The passive is a bonus on top of the item's own <see cref="ItemEffect"/>; copies stack
    /// because the ItemDatabase contract says each copy stacks.
    /// </summary>
    public static class IconicPassives
    {
        /// <summary>Iconic item ids, indexed by <see cref="IconicPassive"/> value.</summary>
        static readonly string[] OrderedItemIds =
        {
            "hunter_scope",      // Executioner
            "spike_mail",        // Thorns
            "vampiric_fang",     // Vampiric
            "overclock_battery", // Overclock
            "freeze_shard",      // Freeze
            "greed_coin"         // Greed
        };

        static readonly Dictionary<string, IconicPassive> ByItemId = BuildMap();

        // Per-copy bonuses layered on top of the item's normal effect.
        public const float ExecutionerCritChance = 0.15f;
        public const int ThornsReflect = 2;
        public const float VampiricLifesteal = 0.10f;
        public const float OverclockFireRateMultiplier = 1.20f;
        public const float FreezeProjectileSpeedMultiplier = 1.25f;
        public const float GreedSilverGainMultiplier = 1.25f;

        /// <summary>The six iconic item ids, in <see cref="IconicPassive"/> order.</summary>
        public static IReadOnlyList<string> ItemIds => OrderedItemIds;

        static Dictionary<string, IconicPassive> BuildMap()
        {
            var map = new Dictionary<string, IconicPassive>(OrderedItemIds.Length, StringComparer.Ordinal);
            for (int i = 0; i < OrderedItemIds.Length; i++)
                map[OrderedItemIds[i]] = (IconicPassive)i;
            return map;
        }

        /// <summary>The passive an item id grants, or null when the item is not iconic.</summary>
        public static IconicPassive? PassiveFor(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            if (ByItemId.TryGetValue(itemId, out IconicPassive passive)) return passive;
            return null;
        }

        /// <summary>
        /// Applies every owned iconic item to the stat block. Null entries and non-iconic items
        /// are ignored; duplicate iconic items apply once per copy.
        /// </summary>
        public static void Apply(PlayerStats stats, IReadOnlyList<ItemDefinition> items)
        {
            if (stats == null || items == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                IconicPassive? passive = PassiveFor(items[i]?.Id);
                if (passive.HasValue) Apply(stats, passive.Value);
            }
        }

        /// <summary>Applies one passive to the stat block; exposed for focused unit tests.</summary>
        public static void Apply(PlayerStats stats, IconicPassive passive)
        {
            if (stats == null) return;
            switch (passive)
            {
                case IconicPassive.Executioner:
                    // No separate crit-damage stat exists, so Executioner raises crit chance.
                    stats.CritChance += ExecutionerCritChance;
                    break;
                case IconicPassive.Thorns:
                    stats.Thorns += ThornsReflect;
                    break;
                case IconicPassive.Vampiric:
                    stats.Lifesteal += VampiricLifesteal;
                    break;
                case IconicPassive.Overclock:
                    stats.FireRate *= OverclockFireRateMultiplier;
                    break;
                case IconicPassive.Freeze:
                    // Chill has no dedicated stat; projectile speed is the closest existing knob.
                    stats.ProjectileSpeed *= FreezeProjectileSpeedMultiplier;
                    break;
                case IconicPassive.Greed:
                    stats.SilverGain *= GreedSilverGainMultiplier;
                    break;
            }
        }
    }
}
