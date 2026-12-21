using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Radial instant shockwave: one full-damage circle centred on the player.</summary>
    public sealed class NovaHandler : IWeaponHandler
    {
        public void Fire(WeaponFireContext context)
        {
            float radius = Mathf.Max(1f, context.Area);
            context.DamageArea?.Invoke(context.Origin, radius, context.Damage);
            context.SpawnVisual?.Invoke(WeaponVisualKind.Nova, context.Origin, Vector3.up, radius);
        }
    }
}
