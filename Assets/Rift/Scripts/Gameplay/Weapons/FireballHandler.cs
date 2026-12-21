using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Lobbed fireball: a slow projectile that explodes for area damage on its first impact.</summary>
    public sealed class FireballHandler : IWeaponHandler
    {
        public void Fire(WeaponFireContext context)
        {
            Vector3 aim = context.DirectionToTarget;
            int count = Mathf.Max(1, context.ProjectileCount);

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = WeaponMath.RotateY(aim, (i - (count - 1) * 0.5f) * 10f);
                ProjectileOptions options = context.Projectile(context.Damage);
                options.Speed = 15f;
                options.Size = context.Size * 1.2f;
                options.ExplodeRadius = Mathf.Max(0.5f, context.Area);
                options.ExplodeDamage = context.Damage * 0.75f;
                context.SpawnProjectile?.Invoke(context.Origin, dir, options);
            }

            context.SpawnVisual?.Invoke(WeaponVisualKind.Fireball, context.Origin, aim, context.Size);
        }
    }
}
