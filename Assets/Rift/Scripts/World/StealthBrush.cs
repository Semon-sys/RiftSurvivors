using System.Collections.Generic;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// A cluster of tall bushes. While the player stands inside any brush radius
    /// <see cref="PlayerInBrush"/> is true; the director can read it to make
    /// enemies lose track (slow their steering or drop their target) and
    /// <see cref="EnemyTrackFactor"/> offers a ready-made multiplier.
    /// </summary>
    public sealed class StealthBrush : WorldObjective
    {
        public const float BrushRadius = 2.4f;

        static readonly HashSet<StealthBrush> Occupied = new HashSet<StealthBrush>();

        /// <summary>True while the player stands inside at least one brush.</summary>
        public static bool PlayerInBrush { get; private set; }

        /// <summary>Raised when <see cref="PlayerInBrush"/> flips: true = hidden, false = exposed.</summary>
        public static event System.Action<bool> BrushChanged;

        /// <summary>Suggested enemy steering multiplier while the player is hidden (0.2 = nearly lost).</summary>
        public static float EnemyTrackFactor => PlayerInBrush ? 0.2f : 1f;

        public float Radius { get; private set; } = BrushRadius;
        public bool PlayerInside => Occupied.Contains(this);

        float _sway;

        public static StealthBrush Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("StealthBrush");
            go.transform.SetParent(parent, false);
            var brush = go.AddComponent<StealthBrush>();
            brush.PlaceAt(position);
            brush.Build();
            return brush;
        }

        void Build()
        {
            InteractRadius = Radius;
            Color tint = new Color(0.16f, 0.52f, 0.28f);

            for (int i = 0; i < 5; i++)
            {
                float angle = i / 5f * Mathf.PI * 2f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.9f + (i % 2) * 0.45f);
                Color leaf = Color.Lerp(tint, new Color(0.45f, 0.95f, 0.45f), i * 0.12f);
                SpawnVisual("prop_pine_tree", offset, 0.55f + (i % 2) * 0.1f, leaf,
                    PrimitiveType.Sphere, new Vector3(1.5f, 1.2f, 1.5f), 0.2f);
            }
            SpawnVisual("prop_pine_tree", new Vector3(0f, 0f, 0.2f), 0.8f, tint,
                PrimitiveType.Sphere, new Vector3(1.8f, 1.6f, 1.8f), 0.2f);
        }

        /// <summary>True when a world position is inside this brush's radius (ignores height).</summary>
        public bool Contains(Vector3 worldPosition)
        {
            Vector3 to = worldPosition - transform.position;
            to.y = 0f;
            return to.sqrMagnitude <= Radius * Radius;
        }

        protected override void OnObjectiveTick(float dt)
        {
            _sway += dt;
            transform.rotation = Quaternion.Euler(0f, Mathf.Sin(_sway * 0.8f) * 4f, 0f);

            PlayerController player = Director != null ? Director.Player : null;
            bool inside = player != null && !Consumed && Contains(player.transform.position);
            bool was = Occupied.Contains(this);
            if (inside == was) return;
            if (inside) Occupied.Add(this);
            else Occupied.Remove(this);
            Refresh();
        }

        static void Refresh()
        {
            bool value = Occupied.Count > 0;
            if (value == PlayerInBrush) return;
            PlayerInBrush = value;
            BrushChanged?.Invoke(value);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (!Occupied.Remove(this)) return;
            Refresh();
        }
    }
}
