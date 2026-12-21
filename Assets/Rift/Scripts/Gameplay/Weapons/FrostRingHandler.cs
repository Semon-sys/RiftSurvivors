using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Chilling aura that pulses: an outer ring, then a tighter, harder inner ring.</summary>
    public sealed class FrostRingHandler : IWeaponHandler
    {
        int _pulse;

        public void Fire(WeaponFireContext context)
        {
            _pulse++;
            bool outer = (_pulse & 1) == 1;
            float radius = Mathf.Max(1f, context.Area) * (outer ? 1f : 0.6f);
            context.DamageArea?.Invoke(context.Origin, radius, context.Damage * (outer ? 0.6f : 1f));
            context.SpawnVisual?.Invoke(WeaponVisualKind.FrostRing, context.Origin, Vector3.up, radius);
        }
    }
}
