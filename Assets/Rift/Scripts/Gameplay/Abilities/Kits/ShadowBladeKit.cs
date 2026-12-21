using RiftSurvivors.Content;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>
    /// Shadow Blade: a dash stab, a smoke veil and a shadow flurry.
    /// The flurry trades per-hit damage for many hits; the smoke lingers as an area.
    /// </summary>
    public sealed class ShadowBladeKit : IChampionKit
    {
        public ChampionKitId Id => ChampionKitId.ShadowBlade;
        public Color ThemeColor => new Color(0.68f, 0.4f, 1f);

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
                case AbilitySlot.Primary: // dash stab
                    result.Damage *= 1.2f;
                    result.Range = ability.Range + 0.15f * (rank - 1);
                    result.Duration = 0.15f;
                    break;

                case AbilitySlot.Secondary: // smoke veil
                    result.Damage *= 0.6f;
                    result.Radius = ability.Radius + 0.35f * (rank - 1);
                    result.Duration = 2.5f + 0.5f * rank;
                    break;

                case AbilitySlot.Ultimate: // shadow flurry
                    result.HitsPerTarget = 3 + rank;
                    result.ProjectileCount = 4 + rank;
                    result.Damage *= 0.55f;
                    result.Duration = 1.2f + 0.2f * rank;
                    break;
            }

            return result;
        }
    }
}
