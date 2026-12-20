using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>Global feel timers: screen shake and hit-stop.</summary>
    public static class Juice
    {
        public static float Shake;
        public static float HitStop;

        public static void AddShake(float amount) => Shake = Mathf.Max(Shake, amount);

        public static void AddHitStop(float duration) => HitStop = Mathf.Max(HitStop, duration);

        public static void Reset()
        {
            Shake = 0f;
            HitStop = 0f;
        }

        /// <summary>Returns the current shake offset and decays it.</summary>
        public static Vector3 TickShake(float unscaledDt, float decay = 18f)
        {
            if (Shake <= 0f) return Vector3.zero;
            Vector3 offset = Random.insideUnitSphere * Shake;
            Shake = Mathf.Max(0f, Shake - decay * unscaledDt * (0.5f + Shake));
            return offset;
        }
    }
}
