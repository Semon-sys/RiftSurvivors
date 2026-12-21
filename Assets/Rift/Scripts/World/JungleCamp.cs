using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// A neutral creep camp: a glowing totem ringed by 3-5 mini-creeps. The
    /// creeps chase and bite the player when they come close. Killing every
    /// creep raises <see cref="Cleared"/> and drops a buff pickup worth gold and
    /// a short damage boost (<see cref="BuffGranted"/>).
    /// </summary>
    public sealed class JungleCamp : WorldObjective
    {
        public const int MinCreeps = 3;
        public const int MaxCreeps = 5;
        public const float CampRadius = 4.5f;
        public const int ClearGold = 20;
        public const float BuffDamageMultiplier = 1.3f;
        public const float BuffDuration = 15f;

        public static readonly Color Tint = new Color(0.35f, 0.95f, 0.45f);

        public bool IsCleared { get; private set; }
        public int CreepsRemaining => _creeps.Count;
        public IReadOnlyList<JungleCreep> Creeps => _creeps;

        /// <summary>Raised once when the last creep of the camp dies.</summary>
        public static event System.Action<JungleCamp> Cleared;

        /// <summary>Raised when the buff pickup is collected: damage multiplier, duration (seconds).</summary>
        public static event System.Action<float, float> BuffGranted;

        readonly List<JungleCreep> _creeps = new List<JungleCreep>();
        Transform _totem;
        float _spin;

        public static JungleCamp Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("JungleCamp");
            go.transform.SetParent(parent, false);
            var camp = go.AddComponent<JungleCamp>();
            camp.PlaceAt(position);
            camp.Build();
            return camp;
        }

        void Build()
        {
            InteractRadius = CampRadius;

            SpawnVisual("prop_shrine_curse", Vector3.zero, 1.1f, Tint,
                PrimitiveType.Cylinder, new Vector3(1.2f, 1.6f, 1.2f), 1.1f);
            GameObject crown = ObjectiveVisuals.Primitive(PrimitiveType.Sphere, transform.position + Vector3.up * 1.8f,
                Vector3.one * 0.5f, Tint, 2.4f, transform);
            _totem = crown.transform;
            ObjectiveVisuals.Primitive(PrimitiveType.Cylinder, transform.position + Vector3.up * 0.05f,
                new Vector3(6f, 0.03f, 6f), Tint, 1.6f, transform);

            int count = CreepCountFor(transform.position);
            for (int i = 0; i < count; i++)
            {
                float angle = i / (float)count * Mathf.PI * 2f + 0.45f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (2.2f + (i % 2) * 0.7f);
                _creeps.Add(JungleCreep.Spawn(this, transform.position + offset, Tint));
            }
        }

        /// <summary>Deterministic 3-5 creep count derived from the camp position (no RNG state needed).</summary>
        public static int CreepCountFor(Vector3 position)
        {
            int roll = Mathf.FloorToInt(Mathf.Abs(position.x) * 3.7f + Mathf.Abs(position.z) * 5.3f);
            return MinCreeps + roll % (MaxCreeps - MinCreeps + 1);
        }

        protected override void OnObjectiveTick(float dt)
        {
            _spin += dt * 40f;
            if (_totem != null) _totem.localRotation = Quaternion.Euler(0f, _spin, 0f);
        }

        protected override void OnObjectiveHit(Vector3 origin, float radius, float damage)
        {
            if (IsCleared) return;
            // Backwards so a creep that dies (and removes itself) cannot skip the next one.
            for (int i = _creeps.Count - 1; i >= 0; i--)
            {
                JungleCreep creep = _creeps[i];
                if (creep == null)
                {
                    _creeps.RemoveAt(i);
                    continue;
                }
                Vector3 to = creep.transform.position - origin;
                to.y = 0f;
                float reach = radius + creep.Radius;
                if (to.sqrMagnitude > reach * reach) continue;
                creep.TakeDamage(damage, to.normalized);
            }
        }

        internal void NotifyCreepKilled(JungleCreep creep)
        {
            _creeps.Remove(creep);
            if (_creeps.Count > 0 || IsCleared) return;
            Clear();
        }

        /// <summary>Raises <see cref="BuffGranted"/>; the pickup is a separate component, so it goes through here.</summary>
        internal static void RaiseBuffGranted(float damageMultiplier, float duration)
        {
            BuffGranted?.Invoke(damageMultiplier, duration);
        }

        void Clear()
        {
            IsCleared = true;
            Play("levelup", 0.8f);
            ObjectiveVisuals.Nova(transform.position, 3f, Tint);
            JungleBuffPickup.Create(transform.position, transform.parent);
            Cleared?.Invoke(this);
        }
    }
}
