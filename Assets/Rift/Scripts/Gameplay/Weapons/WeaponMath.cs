using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>Small managed math helpers shared by the handlers (no engine ECalls).</summary>
    public static class WeaponMath
    {
        /// <summary>Rotates a direction around the world Y axis, matching Quaternion.AngleAxis(deg, up).</summary>
        public static Vector3 RotateY(Vector3 direction, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector3(
                direction.x * cos + direction.z * sin,
                direction.y,
                -direction.x * sin + direction.z * cos);
        }
    }
}
