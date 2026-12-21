using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>
    /// Thrown bone that alternates legs: one shot flies out, the next comes back from the
    /// far edge through the horde, so the return trip re-hits everything it passed.
    /// </summary>
    public sealed class BoomerangHandler : IWeaponHandler
    {
        bool _outbound = true;

        public void Fire(WeaponFireContext context)
        {
            Vector3 aim = context.DirectionToTarget;
            float travel = Mathf.Max(1f, context.Area);

            Vector3 start = _outbound ? context.Origin : context.Origin + aim * travel;
            Vector3 dir = _outbound ? aim : -aim;

            ProjectileOptions options = context.Projectile(context.Damage);
            options.Speed = _outbound ? 13f : 11f;
            options.Pierce = Mathf.Max(1, context.Pierce);
            options.Bounce = Mathf.Max(1, context.Bounce);
            options.Life = 2f;
            context.SpawnProjectile?.Invoke(start, dir, options);
            context.SpawnVisual?.Invoke(WeaponVisualKind.Boomerang, start, dir, context.Size);

            _outbound = !_outbound;
        }
    }
}
