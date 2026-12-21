using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Visuals;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Mega objective: a glowing rift arena. Entering the pit wakes it and spawns
    /// a boss-tier Enemy through the public <see cref="Enemy.Create"/> factory,
    /// owned by <see cref="GameDirector.I"/> and targeting
    /// <see cref="GameDirector.Player"/>. While the player holds the arena the
    /// pit channels rift damage into the boss; killing it pays a large reward and
    /// raises <see cref="RiftPitCleared"/>.
    /// </summary>
    public sealed class RiftPit : WorldObjective
    {
        public const float PitRadius = 4.5f;
        public const float ActivateRadius = 3.6f;
        public const float BossHpScale = 1.5f;
        public const float BossSpeedScale = 1.1f;
        public const float PitDamagePerSecond = 5f;
        public const int GoldReward = 120;

        public bool IsActive { get; private set; }
        public bool IsCleared { get; private set; }
        public Enemy Boss { get; private set; }

        /// <summary>Raised once when the pit boss dies.</summary>
        public static event System.Action RiftPitCleared;

        /// <summary>
        /// Optional spawn seam: the director can install a factory that creates
        /// and registers the boss through its own spawn path. When null the pit
        /// uses the public <see cref="Enemy.Create"/> factory with
        /// <see cref="GameDirector.I"/> as owner and <see cref="GameDirector.Player"/>
        /// as target.
        /// </summary>
        public static System.Func<Vector3, Enemy> BossSpawnOverride;

        GameObject _ring;
        Vector3 _ringBaseScale;
        Transform _rune;
        float _spin;
        float _pitDamageTimer;

        public static RiftPit Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("RiftPit");
            go.transform.SetParent(parent, false);
            var pit = go.AddComponent<RiftPit>();
            pit.PlaceAt(position);
            pit.Build();
            return pit;
        }

        void Build()
        {
            InteractRadius = PitRadius;

            ObjectiveVisuals.Primitive(PrimitiveType.Cylinder, transform.position + new Vector3(0f, 0.04f, 0f),
                new Vector3(8.4f, 0.04f, 8.4f), new Color(0.06f, 0.01f, 0.12f), 0.5f, transform);
            _ring = ObjectiveVisuals.Primitive(PrimitiveType.Cylinder, transform.position + new Vector3(0f, 0.08f, 0f),
                new Vector3(9.2f, 0.05f, 9.2f), Palette.Magenta, 2.8f, transform);
            _ringBaseScale = _ring.transform.localScale;

            SpawnVisual("prop_boss_portal", Vector3.zero, 0.9f, Palette.Violet,
                PrimitiveType.Cylinder, new Vector3(2.4f, 0.2f, 2.4f), 1.2f);

            for (int i = 0; i < 4; i++)
            {
                float angle = i / 4f * Mathf.PI * 2f + Mathf.PI * 0.25f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 4f;
                ObjectiveVisuals.Primitive(PrimitiveType.Cube, transform.position + offset + Vector3.up * 1.6f,
                    new Vector3(0.5f, 3.2f, 0.5f), Palette.Violet, 1.8f, transform);
            }

            GameObject rune = ObjectiveVisuals.Primitive(PrimitiveType.Cube, transform.position + new Vector3(0f, 2.4f, 0f),
                Vector3.one * 0.8f, Palette.Magenta, 3f, transform);
            _rune = rune.transform;
        }

        protected override void OnObjectiveTick(float dt)
        {
            _spin += dt * 45f;
            if (_rune != null) _rune.localRotation = Quaternion.Euler(_spin * 0.7f, _spin, 0f);
            if (_ring != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * (IsActive ? 6f : 3f)) * 0.05f;
                _ring.transform.localScale = new Vector3(_ringBaseScale.x * pulse, _ringBaseScale.y, _ringBaseScale.z * pulse);
            }

            if (IsCleared) return;

            if (!IsActive && PlayerNear(ActivateRadius))
            {
                Activate();
                return;
            }

            if (!IsActive) return;
            if (Boss == null)
            {
                // The boss vanished without a Killed callback (external destroy): do not wedge the pit.
                Clear();
                return;
            }

            // The arena feeds on the fight: while the player holds the pit the boss
            // takes steady rift damage, so the encounter can finish even if the
            // director's weapon loop does not know about this enemy. Applied in
            // half-second ticks so the hit feedback does not fire every frame.
            if (!PlayerNear(PitRadius)) return;
            _pitDamageTimer += dt;
            if (_pitDamageTimer < 0.5f) return;
            Boss.TakeDamage(PitDamagePerSecond * _pitDamageTimer, Vector3.zero);
            _pitDamageTimer = 0f;
        }

        void Activate()
        {
            if (!TrySpawnBoss()) return;
            IsActive = true;
            Play("sfx_boss_roar", 1f);
            ObjectiveVisuals.Nova(transform.position, 6f, Palette.Magenta);
        }

        bool TrySpawnBoss()
        {
            GameDirector director = GameDirector.I;
            if (director == null || director.Player == null) return false;

            Vector3 position = TerrainField.Snap(transform.position) + Vector3.up * 0.6f;
            // Parented to the pit so the boss is torn down with the run world.
            Enemy boss = BossSpawnOverride != null
                ? BossSpawnOverride(position)
                : Enemy.Create(transform, director, EnemyKind.Golem, position,
                    director.Player.transform, BossHpScale, BossSpeedScale);
            if (boss == null) return false;

            Boss = boss;
            boss.Killed += OnBossKilled;
            return true;
        }

        void OnBossKilled(Enemy enemy)
        {
            if (enemy != Boss) return;
            enemy.Killed -= OnBossKilled;
            Boss = null;
            Clear();
        }

        void Clear()
        {
            if (IsCleared) return;
            IsCleared = true;
            IsActive = false;

            GameDirector director = GameDirector.I;
            if (director != null)
            {
                director.AddGold(GoldReward);
                director.PlayAudio("levelup", 1f);
                PowerupPickup.Create(transform.position + Vector3.right * 2f, transform.parent, PowerupType.Rage);
                PowerupPickup.Create(transform.position - Vector3.right * 2f, transform.parent, PowerupType.Shield);
                if (director.Player != null) director.Player.Heal(2);
            }

            ObjectiveVisuals.Nova(transform.position, 8f, Palette.Amber);
            RiftPitCleared?.Invoke();
        }

        protected override void OnObjectiveHit(Vector3 origin, float radius, float damage)
        {
            if (!IsActive || Boss == null) return;
            Vector3 to = Boss.transform.position - origin;
            to.y = 0f;
            float reach = radius + Boss.Radius;
            if (to.sqrMagnitude > reach * reach) return;
            Boss.TakeDamage(damage, to.normalized);
        }

        public override void ResetInteractable()
        {
            base.ResetInteractable();
            if (Boss != null)
            {
                Boss.Killed -= OnBossKilled;
                if (Application.isPlaying) Destroy(Boss.gameObject);
                else DestroyImmediate(Boss.gameObject);
                Boss = null;
            }
            IsActive = false;
            IsCleared = false;
            _pitDamageTimer = 0f;
        }
    }
}
