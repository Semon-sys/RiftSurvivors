using RiftSurvivors.Content;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>
    /// Iron Executioner: a bleeding cleave, a gap-closing lunge and an execute slam.
    /// Damage grows per rank and with the caster's damage stat; the cleave and slam widen with rank.
    /// </summary>
    public sealed class IronExecutionerKit : IChampionKit
    {
        public ChampionKitId Id => ChampionKitId.IronExecutioner;
        public Color ThemeColor => new Color(0.95f, 0.30f, 0.22f);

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
                case AbilitySlot.Primary: // wide bleeding cleave
                    result.Radius = ability.Radius + 0.2f * (rank - 1);
                    result.Duration = 0.2f;
                    result.AppliesBleed = true;
                    break;

                case AbilitySlot.Secondary: // forward lunge
                    result.Damage *= 1.15f;
                    result.Duration = 0.18f;
                    result.AppliesBleed = true;
                    break;

                case AbilitySlot.Ultimate: // execute slam
                    result.Damage *= 1.4f;
                    result.Radius = ability.Radius + 0.35f * (rank - 1);
                    result.Duration = 0.45f;
                    result.AppliesBleed = true;
                    result.Executes = true;
                    break;
            }

            return result;
        }
    }
}
