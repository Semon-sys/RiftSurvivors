using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>
    /// Forward vortex: a short line of lifting, fully piercing projectiles that scoop
    /// enemies up as it travels, plus a small hit at the player's feet.
    /// </summary>
    public sealed class WhirlwindHandler : IWeaponHandler
    {
        public void Fire(WeaponFireContext context)
        {
            Vector3 aim = context.DirectionToTarget;
            Vector3 origin = context.Origin + Vector3.up * 0.7f;

            for (int i = 0; i < 3; i++)
            {
                ProjectileOptions options = context.Projectile(context.Damage * (i == 0 ? 1f : 0.5f));
                options.Speed = 9f;
                options.Pierce = 99;
                options.Life = 1.2f;
                options.Lift = 1.2f + i * 0.4f;
                options.Size = context.Size * (1f - i * 0.2f);
                context.SpawnProjectile?.Invoke(origin + aim * (i * 0.5f), aim, options);
            }

            context.DamageArea?.Invoke(context.Origin + aim * 0.8f, Mathf.Max(0.8f, context.Area * 0.6f), context.Damage * 0.5f);
            context.SpawnVisual?.Invoke(WeaponVisualKind.Whirlwind, context.Origin, aim, context.Area);
        }
    }
}
