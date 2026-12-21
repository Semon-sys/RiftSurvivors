using RiftSurvivors.Content;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>
    /// Prism Arcanist: a splintering bolt, a blink nova and a piercing prism beam.
    /// The beam trades single-hit damage for repeated hits and extra rays at higher ranks.
    /// </summary>
    public sealed class PrismArcanistKit : IChampionKit
    {
        public ChampionKitId Id => ChampionKitId.PrismArcanist;
        public Color ThemeColor => new Color(0.42f, 0.82f, 1f);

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
                case AbilitySlot.Primary: // prism bolt
                    result.Radius = ability.Radius + 0.05f * (rank - 1);
                    result.Duration = 0.5f;
                    break;

                case AbilitySlot.Secondary: // blink then nova
                    result.Radius = ability.Radius + 0.3f * (rank - 1);
                    result.Duration = 0.3f;
                    break;

                case AbilitySlot.Ultimate: // piercing beam
                    result.Damage *= 1.25f;
                    result.Radius = Mathf.Max(0.9f, ability.Radius + 0.1f * rank);
                    result.HitsPerTarget = 1 + rank;
                    result.ProjectileCount = 1 + rank / 2;
                    result.Duration = 0.6f;
                    break;
            }

            return result;
        }
    }
}
