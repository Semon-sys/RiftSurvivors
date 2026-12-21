using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Void sphere: pulls the horde inward first, then ticks damage on everything held in range.</summary>
    public sealed class VoidPullHandler : IWeaponHandler
    {
        public void Fire(WeaponFireContext context)
        {
            float radius = Mathf.Max(1f, context.Area);
            context.SpawnVisual?.Invoke(WeaponVisualKind.VoidPull, context.Origin, Vector3.up, radius);
            context.PullEnemies?.Invoke(context.Origin, radius * 1.5f, context.PullStrength);

            // Without a live pull callback the attraction still reads through the nearest target.
            if (context.PullEnemies == null && context.HasTarget)
            {
                Vector3 toward = (context.Origin - context.NearestEnemyPosition).normalized;
                context.DamageEnemy?.Invoke(0, context.Damage * 0.25f, toward);
            }

            context.DamageArea?.Invoke(context.Origin, radius * 0.8f, context.Damage * 0.75f);
        }
    }
}
