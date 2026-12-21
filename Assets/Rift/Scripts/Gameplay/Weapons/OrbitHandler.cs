using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Spinning blades around the player: each blade damages whatever it passes through.</summary>
    public sealed class OrbitHandler : IWeaponHandler
    {
        float _phase;

        public void Fire(WeaponFireContext context)
        {
            int blades = Mathf.Max(1, context.ProjectileCount);
            float radius = Mathf.Max(0.75f, context.Area);
            float baseAngle = BaseAngle(context);

            for (int i = 0; i < blades; i++)
            {
                float angle = (baseAngle + i * 360f / blades) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 pos = context.Origin + dir * radius + Vector3.up * 0.6f;
                context.SpawnVisual?.Invoke(WeaponVisualKind.Orbit, pos, dir, context.Size);
                context.DamageArea?.Invoke(pos, Mathf.Max(0.3f, context.Size * 0.5f), context.Damage);
            }
        }

        float BaseAngle(WeaponFireContext context)
        {
            if (context.Time > 0f) return context.Time * 160f;
            _phase = Mathf.Repeat(_phase + 72f, 360f);
            return _phase;
        }
    }
}
