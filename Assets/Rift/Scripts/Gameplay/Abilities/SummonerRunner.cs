using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using RiftSurvivors.Visuals;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>
    /// Owns the two summoner spell slots (F and V): per-slot cooldowns, cast validation
    /// and the real world effects (blink, phase, smite, scorch, bulwark, enfeeble).
    /// </summary>
    public sealed class SummonerRunner : MonoBehaviour
    {
        public const int SlotCount = 2;

        // Effect tuning, public so the director and EditMode tests share the same numbers.
        public const float BlinkDistance = 7f;
        public const float ArenaEdgeMargin = 1f;
        public const float PhantomInvulnerability = 2f;
        public const float PhantomSpeedDuration = 1f;
        public const float PhantomSpeedMultiplier = 1.35f;
        public const float PhantomHopSpeed = 4f;
        public const float SmiteRange = 30f;
        public const float SmiteDamageMultiplier = 8f;
        public const float ScorchRadius = 4.5f;
        public const float ScorchDamagePerTick = 1.5f;
        public const float ScorchDuration = 4f;
        public const float BulwarkRadius = 4f;
        public const float BulwarkShield = 3f;
        public const float BulwarkEnfeebleDuration = 3f;
        public const float EnfeebleRadius = 6f;
        public const float EnfeebleSlowFactor = 0.5f;
        public const float EnfeebleDuration = 4f;

        readonly float[] _remaining = new float[SlotCount];
        readonly HashSet<Enemy> _hitEnemies = new HashSet<Enemy>();

        float _invulnerabilityGranted;
        float _shieldGranted;
        float _phantomSpeedTimer;
        float _phantomMoveBase = -1f;

        public SummonerSpellId Spell1 { get; set; } = SummonerSpellId.Blink;

        public SummonerSpellId Spell2 { get; set; } = SummonerSpellId.Bulwark;

        /// <summary>Raised on a successful cast: the spell id and the cast origin (player position).</summary>
        public event System.Action<SummonerSpellId, Vector3> SpellCast;

        /// <summary>When true (default) Update advances cooldowns; set false if the director drives Tick.</summary>
        public bool SelfTick { get; set; } = true;

        /// <summary>Remaining invulnerability window (seconds), read live from the player when one exists.</summary>
        public float InvulnerabilityGranted
        {
            get
            {
                PlayerController player = GameDirector.I != null ? GameDirector.I.Player : null;
                return player != null ? player.InvulnerableRemaining : _invulnerabilityGranted;
            }
        }

        /// <summary>Remaining Bulwark shield (decays one point per second). GameDirector applies it.</summary>
        public float ShieldGranted => _shieldGranted;

        /// <summary>Flat aim direction, taken from the player model when a run is live.</summary>
        public Vector3 AimDirection
        {
            get
            {
                PlayerController player = GameDirector.I != null ? GameDirector.I.Player : null;
                Vector3 forward = player != null && player.Model != null ? player.Model.forward : transform.forward;
                forward.y = 0f;
                return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            }
        }

        public SummonerSpellId SpellAt(int index)
        {
            if (index == 0) return Spell1;
            if (index == 1) return Spell2;
            return SummonerSpellId.Blink;
        }

        /// <summary>Seconds left before the slot is castable again (0 = ready).</summary>
        public float CooldownOf(int index) =>
            index >= 0 && index < SlotCount ? _remaining[index] : 0f;

        public float TotalCooldownOf(int index)
        {
            SummonerSpellDefinition def = SummonerSpellDatabase.Get(SpellAt(index));
            return def != null ? def.Cooldown : 0f;
        }

        /// <summary>0 = ready, 1 = just cast; handy for radial cooldown UI.</summary>
        public float CooldownFraction(int index)
        {
            float total = TotalCooldownOf(index);
            return total > 0f ? Mathf.Clamp01(CooldownOf(index) / total) : 0f;
        }

        public bool IsReady(int index) => CooldownOf(index) <= 0f;

        /// <summary>
        /// Where a blink from <paramref name="origin"/> lands: flat aim distance, clamped inside
        /// the arena and following the terrain height. Pure so EditMode tests can pin it.
        /// </summary>
        public static Vector3 BlinkDestination(Vector3 origin, Vector3 direction, float distance, float arenaRadius)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;

            Vector3 target = origin + direction.normalized * Mathf.Max(0f, distance);
            if (arenaRadius > 0f)
            {
                float maxRadius = Mathf.Max(0f, arenaRadius - ArenaEdgeMargin);
                Vector3 flat = new Vector3(target.x, 0f, target.z);
                if (flat.sqrMagnitude > maxRadius * maxRadius)
                {
                    flat = flat.normalized * maxRadius;
                    target.x = flat.x;
                    target.z = flat.z;
                }
            }

            target.y = origin.y + TerrainField.SampleHeight(target.x, target.z)
                                - TerrainField.SampleHeight(origin.x, origin.z);
            return target;
        }

        /// <summary>Slot F is index 0, slot V is index 1. Returns false while on cooldown.</summary>
        public bool TryCast(int index)
        {
            if (index < 0 || index >= SlotCount) return false;
            if (_remaining[index] > 0f) return false;
            SummonerSpellDefinition def = SummonerSpellDatabase.Get(SpellAt(index));
            if (def == null) return false;

            _remaining[index] = def.Cooldown;
            Vector3 origin = transform.position;
            ResolveEffect(def, origin);
            SpellCast?.Invoke(def.Id, origin);
            PlayFeedback(def, origin);
            return true;
        }

        /// <summary>Advances both slot cooldowns and the granted buff windows. Called by Update, or manually from tests.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < SlotCount; i++)
                if (_remaining[i] > 0f) _remaining[i] = Mathf.Max(0f, _remaining[i] - dt);

            if (_invulnerabilityGranted > 0f) _invulnerabilityGranted = Mathf.Max(0f, _invulnerabilityGranted - dt);
            if (_shieldGranted > 0f) _shieldGranted = Mathf.Max(0f, _shieldGranted - dt);
            TickPhantomSpeed(dt);
        }

        void Update()
        {
            if (SelfTick) Tick(Time.deltaTime);
        }

        // ------------------------------------------------------------- effects

        void ResolveEffect(SummonerSpellDefinition def, Vector3 origin)
        {
            GameDirector director = GameDirector.I;
            PlayerController player = director != null ? director.Player : null;

            switch (def.Id)
            {
                case SummonerSpellId.Blink:
                    Blink(player);
                    break;
                case SummonerSpellId.Phantom:
                    Phantom(player);
                    break;
                case SummonerSpellId.Smite:
                    Smite(director, player, origin, def);
                    break;
                case SummonerSpellId.Scorch:
                    ForEachEnemyInRadius(origin, ScorchRadius,
                        enemy => enemy.ApplyScorch(ScorchDamagePerTick, ScorchDuration));
                    break;
                case SummonerSpellId.Bulwark:
                    if (player != null) player.SetInvulnerable(BulwarkShield);
                    _invulnerabilityGranted = Mathf.Max(_invulnerabilityGranted, BulwarkShield);
                    _shieldGranted = Mathf.Max(_shieldGranted, BulwarkShield);
                    ForEachEnemyInRadius(origin, BulwarkRadius,
                        enemy => enemy.ApplyEnfeeble(BulwarkEnfeebleDuration));
                    break;
                case SummonerSpellId.Enfeeble:
                    ForEachEnemyInRadius(origin, EnfeebleRadius, enemy =>
                    {
                        enemy.ApplySlow(EnfeebleSlowFactor, EnfeebleDuration);
                        enemy.ApplyEnfeeble(EnfeebleDuration);
                    });
                    break;
            }
        }

        void Blink(PlayerController player)
        {
            if (player == null) return;
            GameDirector director = GameDirector.I;
            float arenaRadius = director != null ? director.ArenaRadius : 0f;
            Vector3 target = BlinkDestination(player.transform.position, AimDirection, BlinkDistance, arenaRadius);

            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic)
            {
                body.position = target;
                body.linearVelocity = Vector3.zero;
            }
            else
            {
                player.transform.position = target;
            }
        }

        void Phantom(PlayerController player)
        {
            if (player == null) return;
            player.SetInvulnerable(PhantomInvulnerability);
            _invulnerabilityGranted = Mathf.Max(_invulnerabilityGranted, PhantomInvulnerability);

            Rigidbody body = player.GetComponent<Rigidbody>();
            Vector3 velocity = body != null ? body.linearVelocity : Vector3.zero;
            player.Launch(new Vector3(velocity.x, PhantomHopSpeed, velocity.z));

            PlayerStats stats = player.Stats;
            if (stats == null) return;
            if (_phantomSpeedTimer <= 0f) _phantomMoveBase = stats.MoveSpeed;
            _phantomSpeedTimer = PhantomSpeedDuration;
            stats.MoveSpeed = _phantomMoveBase * PhantomSpeedMultiplier;
        }

        void TickPhantomSpeed(float dt)
        {
            if (_phantomSpeedTimer <= 0f) return;
            _phantomSpeedTimer = Mathf.Max(0f, _phantomSpeedTimer - dt);
            if (_phantomSpeedTimer > 0f) return;

            GameDirector director = GameDirector.I;
            PlayerStats stats = director != null && director.Player != null ? director.Player.Stats : null;
            // Only undo the buff if the stat block still holds it; a rebuild in between wins.
            if (stats != null && _phantomMoveBase >= 0f &&
                Mathf.Abs(stats.MoveSpeed - _phantomMoveBase * PhantomSpeedMultiplier) < 0.01f)
                stats.MoveSpeed = _phantomMoveBase;
            _phantomMoveBase = -1f;
        }

        void Smite(GameDirector director, PlayerController player, Vector3 origin, SummonerSpellDefinition def)
        {
            Enemy target = director != null ? director.FindNearestEnemy(origin, SmiteRange) : null;
            if (target == null) return;

            float damage = def.Magnitude;
            if (player != null && player.Stats != null)
                damage = Mathf.Max(damage, player.Stats.Damage * SmiteDamageMultiplier);

            Vector3 targetPosition = target.transform.position;
            Vector3 direction = targetPosition - origin;
            direction.y = 0f;
            if (Application.isPlaying)
                CombatFx.SpawnImpact(targetPosition + Vector3.up * target.Radius, Palette.Amber, 1.6f);
            target.TakeDamage(damage,
                direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward, true);
        }

        void ForEachEnemyInRadius(Vector3 origin, float radius, System.Action<Enemy> apply)
        {
            if (radius <= 0f) return;
            Collider[] hits = Physics.OverlapSphere(origin, radius, ~0, QueryTriggerInteraction.Ignore);
            _hitEnemies.Clear();
            for (int i = 0; i < hits.Length; i++)
            {
                Collider hit = hits[i];
                if (hit == null) continue;
                Enemy enemy = hit.GetComponentInParent<Enemy>();
                if (enemy == null || !_hitEnemies.Add(enemy)) continue;
                apply(enemy);
            }
            _hitEnemies.Clear();
        }

        // ------------------------------------------------------------ feedback

        void PlayFeedback(SummonerSpellDefinition def, Vector3 origin)
        {
            GameDirector director = GameDirector.I;
            if (director != null) director.PlayAudio(AudioCue(def.Id), 0.5f);

            // EditMode tests run TryCast without a scene; never spawn primitives there.
            if (!Application.isPlaying) return;

            switch (def.Id)
            {
                case SummonerSpellId.Blink:
                    CombatFx.SpawnImpact(origin, Palette.Cyan, 1.2f);
                    CombatFx.SpawnImpact(origin + AimDirection * def.Magnitude, Palette.Cyan, 1.2f);
                    break;
                case SummonerSpellId.Phantom:
                    CombatFx.SpawnNova(origin, 2.2f, Palette.Violet);
                    break;
                case SummonerSpellId.Smite:
                {
                    Enemy target = director != null ? director.FindNearestEnemy(origin, 30f) : null;
                    Vector3 point = target != null
                        ? target.transform.position + Vector3.up * target.Radius
                        : origin + AimDirection * 3f;
                    CombatFx.SpawnImpact(point, Palette.Amber, 1.6f);
                    break;
                }
                case SummonerSpellId.Scorch:
                    CombatFx.SpawnNova(origin, 4f, Palette.Red);
                    break;
                case SummonerSpellId.Bulwark:
                    CombatFx.SpawnNova(origin, 2.4f, Palette.Lime);
                    break;
                case SummonerSpellId.Enfeeble:
                    CombatFx.SpawnNova(origin, 4.5f, Palette.Magenta);
                    break;
            }
        }

        static string AudioCue(SummonerSpellId id) => id switch
        {
            SummonerSpellId.Blink => "dash",
            SummonerSpellId.Phantom => "dash",
            SummonerSpellId.Smite => "explode",
            SummonerSpellId.Scorch => "explode",
            SummonerSpellId.Bulwark => "levelup",
            SummonerSpellId.Enfeeble => "hit",
            _ => "hit"
        };
    }
}
