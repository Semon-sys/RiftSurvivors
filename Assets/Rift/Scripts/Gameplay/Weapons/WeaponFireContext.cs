using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>
    /// Everything one handler needs for a single shot: where it comes from, where it aims,
    /// the nearest enemy, the weapon's tuned numbers and the callbacks that touch the live world.
    /// Only vector/color math is used here, so handlers run in plain EditMode tests.
    /// </summary>
    public sealed class WeaponFireContext
    {
        // ---- spatial input
        public Vector3 Origin;
        public Vector3 AimDirection = Vector3.forward;
        public Vector3 NearestEnemyPosition;
        public bool HasTarget;

        /// <summary>Optional snapshot of live enemy positions; the index matches <see cref="DamageEnemy"/>.</summary>
        public IReadOnlyList<Vector3> EnemyPositions;

        // ---- weapon numbers
        public float Damage;
        public float Cooldown;
        public int ProjectileCount;
        public float Area;
        public float Size = 1f;
        public float CritChance;
        public int Pierce;
        public int Bounce;
        public int ChainCount;
        public float PullStrength;
        public Color Color = Color.white;
        public int Level = 1;
        public string WeaponId;
        public WeaponBehavior Behavior;

        /// <summary>Run time in seconds; handlers use it for orbit phases when it is supplied.</summary>
        public float Time;

        // ---- world callbacks
        public Action<Vector3, Vector3, ProjectileOptions> SpawnProjectile;
        public Action<Vector3, float, float> DamageArea;
        public Action<int, float, Vector3> DamageEnemy;
        public Action<WeaponVisualKind, Vector3, Vector3, float> SpawnVisual;
        /// <summary>Optional attraction callback; when absent VoidPull still ticks damage.</summary>
        public Action<Vector3, float, float> PullEnemies;

        public Vector3 Aim => AimDirection.sqrMagnitude > 0.0001f ? AimDirection.normalized : Vector3.forward;
        public bool HasEnemyList => EnemyPositions != null && EnemyPositions.Count > 0;
        public Vector3 DirectionToTarget => HasTarget ? (NearestEnemyPosition - Origin).normalized : Aim;

        /// <summary>Nearest enemy index in <see cref="EnemyPositions"/>, or -1 when none is in range.</summary>
        public int NearestEnemyIndex(Vector3 from, float maxDistance = float.MaxValue, ICollection<int> exclude = null)
        {
            if (!HasEnemyList) return -1;
            int best = -1;
            float bestSqr = maxDistance * maxDistance;
            for (int i = 0; i < EnemyPositions.Count; i++)
            {
                if (exclude != null && exclude.Contains(i)) continue;
                float sqr = (EnemyPositions[i] - from).sqrMagnitude;
                if (sqr > bestSqr) continue;
                bestSqr = sqr;
                best = i;
            }
            return best;
        }

        public Vector3 EnemyPosition(int index)
        {
            return HasEnemyList && index >= 0 && index < EnemyPositions.Count
                ? EnemyPositions[index]
                : NearestEnemyPosition;
        }

        /// <summary>Projectile options pre-filled from this context, so handlers only tweak what differs.</summary>
        public ProjectileOptions Projectile(float damage)
        {
            return new ProjectileOptions
            {
                Damage = damage,
                Speed = 14f,
                Size = Size,
                Life = 2.5f,
                Pierce = Pierce,
                Bounce = Bounce,
                Chain = ChainCount,
                CritChance = CritChance,
                Color = Color
            };
        }
    }
}
