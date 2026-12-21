using RiftSurvivors.Content;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>One resolved cast request handed to a kit's math.</summary>
    public readonly struct AbilityCastContext
    {
        public AbilityCastContext(AbilitySlot slot, AbilityDefinition ability, int rank,
            Vector3 origin, Vector3 aim, float damageScale)
        {
            Slot = slot;
            Ability = ability;
            Rank = Mathf.Max(1, rank);
            Origin = origin;
            Aim = aim;
            DamageScale = damageScale > 0f ? damageScale : 1f;
        }

        public AbilitySlot Slot { get; }
        public AbilityDefinition Ability { get; }
        public int Rank { get; }
        public Vector3 Origin { get; }
        public Vector3 Aim { get; }
        public float DamageScale { get; }
    }

    /// <summary>
    /// Numbers one cast resolves to. Purely data: kits never touch enemies, the scene
    /// or the player - the caller turns this into hits, status and VFX.
    /// </summary>
    public sealed class AbilityCastResult
    {
        public AbilitySlot Slot;
        public float Damage;
        public float Radius;
        public float Range;
        public int ProjectileCount = 1;
        public int HitsPerTarget = 1;
        public float Duration;
        public bool AppliesBleed;
        public bool Executes;
        public Vector3 Origin;
        public Vector3 Direction;
    }

    /// <summary>Per-kit ability math. Implementations stay pure and engine-light.</summary>
    public interface IChampionKit
    {
        ChampionKitId Id { get; }
        Color ThemeColor { get; }
        AbilityCastResult Execute(AbilityCastContext context);
    }

    /// <summary>Kit id to math implementation; exactly one handler per kit.</summary>
    public static class ChampionKitHandlers
    {
        // Order matches ChampionKitId.
        static readonly IChampionKit[] ById =
        {
            new IronExecutionerKit(),
            new PrismArcanistKit(),
            new BountyGunnerKit(),
            new ShadowBladeKit()
        };

        public static IChampionKit For(ChampionKitId id)
        {
            int index = (int)id;
            return index >= 0 && index < ById.Length ? ById[index] : ById[0];
        }

        public static IChampionKit For(ChampionKitDefinition kit)
        {
            return kit != null ? For(kit.Id) : null;
        }
    }
}
