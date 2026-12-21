using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>
    /// Reactive shield wave: an annulus of impacts around the player rather than a filled nova,
    /// and a threat inside the ring is shoved outward with the full hit.
    /// </summary>
    public sealed class ShieldBurstHandler : IWeaponHandler
    {
        const int Spikes = 8;

        public void Fire(WeaponFireContext context)
        {
            float radius = Mathf.Max(1f, context.Area);
            context.SpawnVisual?.Invoke(WeaponVisualKind.ShieldBurst, context.Origin, Vector3.up, radius);

            for (int i = 0; i < Spikes; i++)
            {
                float angle = i / (float)Spikes * Mathf.PI * 2f;
                Vector3 point = context.Origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius * 0.85f;
                context.DamageArea?.Invoke(point, Mathf.Max(0.3f, radius * 0.2f), context.Damage * 0.5f);
            }

            int threat = context.NearestEnemyIndex(context.Origin, radius);
            if (threat < 0) return;
            Vector3 away = (context.EnemyPosition(threat) - context.Origin).normalized;
            context.DamageEnemy?.Invoke(threat, context.Damage, away);
        }
    }
}
