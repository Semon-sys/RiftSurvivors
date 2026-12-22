using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Front arc slash: two overlapping cuts in front of the player instead of a full circle.</summary>
    public sealed class CleaveHandler : IWeaponHandler
    {
        public void Fire(WeaponFireContext context)
        {
            // The swing keeps one direction, but it aims: a melee auto-weapon should
            // cut at the nearest enemy even when the warrior is running away.
            Vector3 forward = context.HasTarget ? context.DirectionToTarget : context.Aim;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = context.Aim;
            forward.Normalize();

            // Size (Tome of Size, items) widens the swing: the arc visual and both
            // hit lobes share one reach, so the blade grows with its tomes.
            float size = Mathf.Max(0.25f, context.Size);
            float reach = Mathf.Max(1f, context.Area * size);

            context.SpawnVisual?.Invoke(WeaponVisualKind.Slash, context.Origin + Vector3.up * 0.5f, forward, reach);

            // Near cut: the whole hit lands just ahead of the player.
            context.DamageArea?.Invoke(context.Origin + forward * (reach * 0.35f), reach * 0.5f, context.Damage);
            // Far sweep: the tip of the arc clips enemies for half damage. The lobe
            // stops exactly at the arc's edge (0.72 + 0.28 = 1.0 reach), so the hit
            // never lands outside what the player sees.
            context.DamageArea?.Invoke(context.Origin + forward * (reach * 0.72f), reach * 0.28f, context.Damage * 0.5f);
        }
    }
}
