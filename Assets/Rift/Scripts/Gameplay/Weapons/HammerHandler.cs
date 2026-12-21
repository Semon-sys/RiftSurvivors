using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Heavy hammers orbit slower than blades and knock whatever they hit outward.</summary>
    public sealed class HammerHandler : IWeaponHandler
    {
        float _phase;

        public void Fire(WeaponFireContext context)
        {
            int hammers = Mathf.Max(1, context.ProjectileCount);
            float radius = Mathf.Max(1f, context.Area);
            _phase = context.Time > 0f ? context.Time * 90f : Mathf.Repeat(_phase + 40f, 360f);

            for (int i = 0; i < hammers; i++)
            {
                float angle = (_phase + i * 360f / hammers) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 pos = context.Origin + dir * radius + Vector3.up * 0.8f;
                context.SpawnVisual?.Invoke(WeaponVisualKind.Hammer, pos, dir, context.Size * 1.3f);
                context.DamageArea?.Invoke(pos, Mathf.Max(0.4f, context.Size * 0.6f), context.Damage);

                int target = context.NearestEnemyIndex(pos, radius);
                if (target < 0) continue;
                Vector3 away = (context.EnemyPosition(target) - context.Origin).normalized;
                context.DamageEnemy?.Invoke(target, context.Damage * 0.5f, away);
            }
        }
    }
}
