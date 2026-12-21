using RiftSurvivors.Content;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>
    /// Bounty Gunner: rapid twin shots, a roll burst and a marksman volley.
    /// Projectile counts climb with rank while each projectile keeps a fraction of the base damage.
    /// </summary>
    public sealed class BountyGunnerKit : IChampionKit
    {
        public ChampionKitId Id => ChampionKitId.BountyGunner;
        public Color ThemeColor => new Color(1f, 0.72f, 0.24f);

        public AbilityCastResult Execute(AbilityCastContext context)
        {
            AbilityDefinition ability = context.Ability;
            int rank = Mathf.Max(1, context.Rank);
            var result = new AbilityCastResult
            {
                Slot = context.Slot,
                Origin = context.Origin,
                Direction = context.Aim,
                Damage = AbilityMath.DamageAtRank(ability.BaseDamage, rank) * context.DamageScale,
                Radius = ability.Radius,
                Range = ability.Range
            };

            switch (context.Slot)
            {
                case AbilitySlot.Primary: // rapid shots
                    result.ProjectileCount = 2 + rank;
                    result.Damage *= 0.55f;
                    result.Radius = ability.Radius + 0.03f * (rank - 1);
                    result.Duration = 0.25f;
                    break;

                case AbilitySlot.Secondary: // roll burst
                    result.ProjectileCount = 4 + rank * 2;
                    result.Damage *= 0.6f;
                    result.Radius = ability.Radius + 0.15f * (rank - 1);
                    result.Duration = 0.35f;
                    break;

                case AbilitySlot.Ultimate: // marksman volley
                    result.ProjectileCount = 6 + rank * 2;
                    result.Damage *= 0.8f;
                    result.Radius = ability.Radius + 0.2f * (rank - 1);
                    result.Duration = 0.6f;
                    break;
            }

            return result;
        }
    }
}
