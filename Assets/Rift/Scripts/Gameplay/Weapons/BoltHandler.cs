using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Homing bolts: one projectile per projectile stat, each seeking the nearest enemy.</summary>
    public sealed class BoltHandler : IWeaponHandler
    {
        public void Fire(WeaponFireContext context)
        {
            Vector3 aim = context.DirectionToTarget;
            int count = Mathf.Max(1, context.ProjectileCount);

            for (int i = 0; i < count; i++)
            {
                float spread = (i - (count - 1) * 0.5f) * 7f;
                Vector3 dir = WeaponMath.RotateY(aim, spread);
                ProjectileOptions options = context.Projectile(context.Damage);
                options.Homing = true;
                options.Speed = 16f;
                context.SpawnProjectile?.Invoke(context.Origin, dir, options);
            }

            context.SpawnVisual?.Invoke(WeaponVisualKind.Muzzle, context.Origin, aim, context.Size);
        }
    }
}
