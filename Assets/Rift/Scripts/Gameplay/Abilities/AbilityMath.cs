using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>Pure ability formulas shared by every kit, summoner and keystone.</summary>
    public static class AbilityMath
    {
        /// <summary>Ultimate rank 1 unlocks here.</summary>
        public const int UltimateUnlockLevel = 6;
        /// <summary>Ultimate rank 2 unlocks here.</summary>
        public const int UltimateRank2Level = 11;
        /// <summary>Ultimate rank 3 unlocks here.</summary>
        public const int UltimateRank3Level = 16;

        /// <summary>
        /// Single source of truth for ability haste: cooldown shrinks along a
        /// diminishing curve, 100 haste halves it, negative haste is ignored.
        /// </summary>
        public static float EffectiveCooldown(float baseCooldown, float abilityHaste)
            => baseCooldown * (100f / (100f + Mathf.Max(0f, abilityHaste)));

        /// <summary>Linear per-rank damage growth; rank 1 is the base value.</summary>
        public static float DamageAtRank(float baseDamage, int rank, float perRank = 0.35f)
            => baseDamage * (1f + perRank * Mathf.Max(0, rank - 1));

        /// <summary>Ultimate rank for a player level: 0 locked, 1 at 6, 2 at 11, 3 at 16.</summary>
        public static int UltimateRank(int level)
            => level >= UltimateRank3Level ? 3
                : level >= UltimateRank2Level ? 2
                : level >= UltimateUnlockLevel ? 1
                : 0;
    }
}
