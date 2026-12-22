using RiftSurvivors.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Opaque speed streaks that peel off the survivor above 1.6x walk speed.
    /// Fully pooled (fixed cube budget, no per-frame allocation) and driven by
    /// <see cref="PlayerController"/>: intensity scales from the 1.6x threshold up to
    /// the 2.2x hop ceiling, so the effect only reads during real momentum.
    /// </summary>
    public sealed class SpeedLinesFx : MonoBehaviour
    {
        /// <summary>Walk-speed multiple where streaks start appearing.</summary>
        public const float SpeedThreshold = 1.45f;

        /// <summary>Streaks reach full intensity at this multiple of walk speed.</summary>
        const float FullIntensitySpeed = 2.2f;

        const int MaxStreaks = 24;
        const float MinLifetime = 0.16f;
        const float MaxLifetime = 0.32f;
        const float StreakRadius = 1.05f;

        struct Streak
        {
            public Transform Transform;
            public float Age;
            public float Lifetime;
            public Vector3 Direction;
            public float Length;
        }

        Rigidbody _body;
        PlayerController _player;
        Material _material;
        readonly Streak[] _streaks = new Streak[MaxStreaks];
        int _next;
        float _spawnCredit;

        /// <summary>Builds the pooled streak ring and returns the ticking driver.</summary>
        public static SpeedLinesFx Attach(Rigidbody body, PlayerController player)
        {
            var go = new GameObject("SpeedLines");
            SpeedLinesFx fx = go.AddComponent<SpeedLinesFx>();
            fx._body = body;
            fx._player = player;
            fx.Build();
            return fx;
        }

        void Build()
        {
            _material = PrimitiveFactory.Material(Color.white, 3.4f);

            for (int i = 0; i < MaxStreaks; i++)
            {
                GameObject streak = GameObject.CreatePrimitive(PrimitiveType.Cube);
                streak.name = "SpeedStreak";
                Collider collider = streak.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
                MeshRenderer renderer = streak.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                streak.SetActive(false);
                _streaks[i].Transform = streak.transform;
            }
        }

        void Update()
        {
            if (_player == null || _body == null) { Destroy(gameObject); return; }
            if (_player.Stats == null) return;

            float ratio = _player.CurrentSpeed / Mathf.Max(1f, _player.Stats.MoveSpeed);
            float dt = Time.deltaTime;
            Animate(dt);

            if (ratio <= SpeedThreshold) { _spawnCredit = 0f; return; }

            Vector3 velocity = _body.linearVelocity;
            velocity.y = 0f;
            if (velocity.sqrMagnitude < 0.5f) return;
            Vector3 direction = velocity.normalized;

            float intensity = Mathf.Clamp01(
                (ratio - SpeedThreshold) / (FullIntensitySpeed - SpeedThreshold));
            _spawnCredit += dt * Mathf.Lerp(7f, 30f, intensity);
            while (_spawnCredit >= 1f)
            {
                _spawnCredit -= 1f;
                Spawn(direction, intensity);
            }
        }

        void Spawn(Vector3 direction, float intensity)
        {
            int index = _next;
            _next = (_next + 1) % MaxStreaks;
            Streak streak = _streaks[index];

            Transform transform = streak.Transform;
            Vector3 sideways = Vector3.Cross(Vector3.up, direction);
            Vector3 offset = sideways * Random.Range(-StreakRadius, StreakRadius)
                             + Vector3.up * Random.Range(0.35f, 1.55f)
                             - direction * Random.Range(0f, 0.4f);
            transform.position = _player.transform.position + offset;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            streak.Age = 0f;
            streak.Lifetime = Random.Range(MinLifetime, MaxLifetime) * Mathf.Lerp(0.7f, 1f, intensity);
            streak.Direction = direction;
            streak.Length = Mathf.Lerp(0.8f, 2.2f, intensity) * Random.Range(0.7f, 1.3f);
            float width = Mathf.Lerp(0.012f, 0.028f, intensity);
            transform.localScale = new Vector3(width, width, streak.Length);
            transform.gameObject.SetActive(true);
            _streaks[index] = streak;
        }

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }

        void Animate(float dt)
        {
            for (int i = 0; i < MaxStreaks; i++)
            {
                Streak streak = _streaks[i];
                if (streak.Transform == null || !streak.Transform.gameObject.activeSelf) continue;

                streak.Age += dt;
                float t = Mathf.Clamp01(streak.Age / Mathf.Max(0.01f, streak.Lifetime));

                // Slide backwards along the motion so the streak trails the player,
                // then shrink to nothing (opaque, so fade is done with scale).
                streak.Transform.position -= streak.Direction * (8f + 10f * t) * dt;
                float taper = (1f - t) * (1f - t);
                Vector3 scale = streak.Transform.localScale;
                scale.z = streak.Length * (0.4f + 0.6f * taper);
                scale.x = scale.y = Mathf.Max(0.001f, scale.x * (1f - dt * 2.5f));
                streak.Transform.localScale = scale;

                if (t >= 1f) streak.Transform.gameObject.SetActive(false);
                _streaks[i] = streak;
            }
        }
    }
}
