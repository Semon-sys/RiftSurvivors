using RiftSurvivors.Core;

namespace RiftSurvivors.Content
{
    /// <summary>Loot rarity for the new content wave. Legacy UpgradeRarity stays for the stat-upgrade pool.</summary>
    public enum RarityTier
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary
    }

    /// <summary>Shared RarityTier helpers: stat scaling, luck weighting and legacy rarity mapping.</summary>
    public static class RarityTiers
    {
        /// <summary>Multiplier applied to percentage item effects before diminishing returns.</summary>
        public static float StatMultiplier(RarityTier tier)
        {
            switch (tier)
            {
                case RarityTier.Uncommon: return 1.1f;
                case RarityTier.Rare: return 1.25f;
                case RarityTier.Epic: return 1.6f;
                case RarityTier.Legendary: return 2.1f;
                default: return 1f;
            }
        }

        /// <summary>Per-tier luck bonus: offer weight = base * (1 + Luck * bonus). Grows by tier.</summary>
        public static float LuckWeightBonus(RarityTier tier)
        {
            switch (tier)
            {
                case RarityTier.Uncommon: return 0.06f;
                case RarityTier.Rare: return 0.14f;
                case RarityTier.Epic: return 0.28f;
                case RarityTier.Legendary: return 0.50f;
                default: return 0f;
            }
        }

        /// <summary>Maps a new-content tier onto the legacy pool rarity (Uncommon folds into Common, Legendary into Epic).</summary>
        public static UpgradeRarity ToUpgradeRarity(RarityTier tier)
        {
            switch (tier)
            {
                case RarityTier.Rare: return UpgradeRarity.Rare;
                case RarityTier.Epic:
                case RarityTier.Legendary: return UpgradeRarity.Epic;
                default: return UpgradeRarity.Common;
            }
        }

        /// <summary>Maps a legacy pool rarity onto a tier: Common→Common, Rare→Rare, Epic→Epic.</summary>
        public static RarityTier FromUpgradeRarity(UpgradeRarity rarity)
        {
            switch (rarity)
            {
                case UpgradeRarity.Rare: return RarityTier.Rare;
                case UpgradeRarity.Epic: return RarityTier.Epic;
                default: return RarityTier.Common;
            }
        }
    }
}
