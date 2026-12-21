using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Visuals;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// One neutral mini-creep of a <see cref="JungleCamp"/>: a bobbing cube-ish
    /// body that walks the terrain, chases the player inside its aggro radius and
    /// bites on a timer. Takes damage through <see cref="TakeDamage"/>.
    /// </summary>
    public sealed class JungleCreep : MonoBehaviour
    {
        public float MaxHp { get; private set; } = 8f;
        public float Hp { get; private set; }
        public float Radius { get; private set; } = 0.45f;
        public float MoveSpeed { get; private set; } = 2.8f;
        public float AggroRadius { get; private set; } = 11f;
        public float AttackRange { get; private set; } = 1.7f;
        public float AttackInterval { get; private set; } = 1.1f;
        public int ContactDamage { get; private set; } = 1;

        JungleCamp _camp;
        Transform _visual;
        Color _tint;
        float _attackTimer;
        float _bob;
        float _pop;
        bool _dead;

        public static JungleCreep Spawn(JungleCamp camp, Vector3 position, Color tint)
        {
            var go = new GameObject("JungleCreep");
            go.transform.SetParent(camp != null ? camp.transform : null, false);
            go.transform.position = TerrainField.Snap(position);

            var creep = go.AddComponent<JungleCreep>();
            creep._camp = camp;
            creep._tint = tint;
            creep.Hp = creep.MaxHp;
            creep._attackTimer = 0.5f + Mathf.Abs(position.x * 0.17f + position.z * 0.31f) % 0.8f;
            creep.Build();
            return creep;
        }

        void Build()
        {
            var visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            _visual = visual.transform;

            GameObject model = ModelLibrary.Spawn("enemy_slime", _visual, Vector3.zero, 0.7f, _tint);
            if (model == null)
                ObjectiveVisuals.Primitive(PrimitiveType.Cube, _visual.position + Vector3.up * 0.45f,
                    new Vector3(0.8f, 0.8f, 0.8f), _tint, 0.9f, _visual);

            ObjectiveVisuals.Primitive(PrimitiveType.Cube, _visual.position + Vector3.up * 0.62f + Vector3.forward * 0.42f,
                new Vector3(0.42f, 0.1f, 0.06f), Color.white, 2.2f, _visual);
        }

        void Update()
        {
            if (_dead) return;
            GameDirector director = GameDirector.I;
            if (director == null || !director.IsSimulating || director.Player == null) return;

            float dt = Time.deltaTime;
            _bob += dt;
            _pop = Mathf.Max(0f, _pop - dt * 5f);

            Vector3 playerPos = director.Player.transform.position;
            Vector3 to = playerPos - transform.position;
            to.y = 0f;
            float distance = to.magnitude;

            if (_visual != null)
            {
                _visual.localPosition = Vector3.up * Mathf.Abs(Mathf.Sin(_bob * 4f)) * 0.12f;
                _visual.localScale = Vector3.one * (1f + _pop * 0.25f);
                if (to.sqrMagnitude > 0.001f)
                    _visual.rotation = Quaternion.Slerp(_visual.rotation, Quaternion.LookRotation(to), 8f * dt);
            }

            if (distance > AggroRadius) return;

            if (distance > AttackRange)
            {
                transform.position = TerrainField.Snap(transform.position + to.normalized * (MoveSpeed * dt));
                return;
            }

            _attackTimer -= dt;
            if (_attackTimer > 0f) return;
            _attackTimer = AttackInterval;
            _pop = 1f;
            director.Player.Damage(ContactDamage, transform.position);
            ObjectiveVisuals.Impact(transform.position + Vector3.up * 0.5f, _tint, 0.6f);
        }

        /// <summary>Applies damage; the camp is notified once when this creep dies.</summary>
        public void TakeDamage(float damage, Vector3 from)
        {
            if (_dead) return;
            Hp -= Mathf.Max(0f, damage);
            _pop = 1f;
            ObjectiveVisuals.Impact(transform.position + Vector3.up * 0.5f, _tint, 0.8f);
            if (Hp > 0f) return;
            Die();
        }

        void Die()
        {
            if (_dead) return;
            _dead = true;
            if (_camp != null) _camp.NotifyCreepKilled(this);
            ObjectiveVisuals.Nova(transform.position, 0.9f, _tint);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
    }
}
