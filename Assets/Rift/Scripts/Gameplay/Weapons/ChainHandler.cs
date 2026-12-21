using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Lightning that jumps from target to target, losing damage on every hop.</summary>
    public sealed class ChainHandler : IWeaponHandler
    {
        public void Fire(WeaponFireContext context)
        {
            int jumps = Mathf.Max(1, context.ChainCount);
            float range = Mathf.Max(2f, context.Area * 2.5f);
            Vector3 from = context.Origin + Vector3.up * 0.5f;
            var visited = new HashSet<int>();
            int hits = 0;
            int index = context.NearestEnemyIndex(from, range * 2f);

            while (hits < jumps && index >= 0)
            {
                Vector3 to = context.EnemyPosition(index) + Vector3.up * 0.5f;
                Vector3 dir = (to - from).normalized;
                context.DamageEnemy?.Invoke(index, context.Damage * Mathf.Pow(0.8f, hits), dir);
                context.SpawnVisual?.Invoke(WeaponVisualKind.Chain, (from + to) * 0.5f, dir, Vector3.Distance(from, to));
                visited.Add(index);
                from = to;
                hits++;
                index = context.NearestEnemyIndex(from, range, visited);
            }

            // No position snapshot: still hit the nearest target through index 0.
            if (hits == 0 && context.HasTarget)
            {
                Vector3 to = context.NearestEnemyPosition + Vector3.up * 0.5f;
                Vector3 dir = (to - from).normalized;
                context.DamageEnemy?.Invoke(0, context.Damage, dir);
                context.SpawnVisual?.Invoke(WeaponVisualKind.Chain, (from + to) * 0.5f, dir, Vector3.Distance(from, to));
            }
        }
    }
}
