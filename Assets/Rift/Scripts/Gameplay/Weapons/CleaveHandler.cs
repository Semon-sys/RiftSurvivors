using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Front arc slash: two overlapping cuts in front of the player instead of a full circle.</summary>
    public sealed class CleaveHandler : IWeaponHandler
    {
        public void Fire(WeaponFireContext context)
        {
            Vector3 forward = context.Aim;
            // Size (Tome of Size, items) widens the swing: the arc visual and both
            // hit lobes share one reach, so the blade grows with its tomes.
            float size = Mathf.Max(0.25f, context.Size);
            float reach = Mathf.Max(1f, context.Area * size);

            context.SpawnVisual?.Invoke(WeaponVisualKind.Slash, context.Origin + Vector3.up * 0.5f, forward, reach);

            // Near cut: the whole hit lands just ahead of the player.
            context.DamageArea?.Invoke(context.Origin + forward * (reach * 0.35f), reach * 0.5f, context.Damage);
            // Far sweep: the tip of the arc clips enemies for half damage.
            context.DamageArea?.Invoke(context.Origin + forward * (reach * 0.8f), reach * 0.4f, context.Damage * 0.5f);
        }
    }
}
