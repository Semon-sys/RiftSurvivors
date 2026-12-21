using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>High-velocity arrow that keeps going through a whole line of enemies.</summary>
    public sealed class PierceHandler : IWeaponHandler
    {
        public void Fire(WeaponFireContext context)
        {
            Vector3 aim = context.DirectionToTarget;
            int count = Mathf.Max(1, context.ProjectileCount);

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = WeaponMath.RotateY(aim, (i - (count - 1) * 0.5f) * 3f);
                ProjectileOptions options = context.Projectile(context.Damage);
                options.Speed = 32f;
                options.Pierce = Mathf.Max(3, context.Pierce);
                options.Size = context.Size * 0.8f;
                options.Life = 1.6f;
                context.SpawnProjectile?.Invoke(context.Origin, dir, options);
            }

            context.SpawnVisual?.Invoke(WeaponVisualKind.Pierce, context.Origin, aim, context.Size);
        }
    }
}
