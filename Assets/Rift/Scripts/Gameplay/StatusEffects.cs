using UnityEngine;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// Status bookkeeping for a single <see cref="Enemy"/>: bleed, lumen mark, root,
    /// slow, enfeeble, scorch and airborne. Plain timers and math only (no
    /// MonoBehaviour), so every rule here is unit-testable without a scene.
    /// <see cref="Enemy"/> owns one instance and forwards its public status API here.
    /// </summary>
    public sealed class StatusEffects
    {
        /// <summary>Seconds between damage ticks for bleed and scorch.</summary>
        public const float DotTickInterval = 0.5f;

        /// <summary>Bleed damage each stack deals per 0.5s tick.</summary>
        public const float BleedDamagePerStack = 0.5f;

        /// <summary>Outgoing damage multiplier while enfeebled (-25%).</summary>
        public const float EnfeebleDamageMultiplier = 0.75f;

        int _bleedStacks;
        float _bleedTimer;
        float _bleedTickTimer;
        float _lumenTimer;
        float _rootTimer;
        float _slowFactor = 1f;
        float _slowTimer;
        float _enfeebleTimer;
        float _scorchDamagePerTick;
        float _scorchTimer;
        float _scorchTickTimer;
        float _airborneTimer;

        /// <summary>Current bleed stacks; 0 when bleed is not active.</summary>
        public int BleedStacks => _bleedStacks;

        /// <summary>True while a lumen mark is active.</summary>
        public bool LumenMarked => _lumenTimer > 0f;

        /// <summary>Seconds left on root; 0 means free to steer.</summary>
        public float RootTimer => _rootTimer;

        /// <summary>Movement multiplier from slows: 1 is normal, 0.5 is half speed.</summary>
        public float SlowMultiplier => _slowTimer > 0f ? _slowFactor : 1f;

        /// <summary>Seconds left on enfeeble; 0 means normal damage.</summary>
        public float EnfeebledTimer => _enfeebleTimer;

        /// <summary>Seconds left of scorch; 0 means not burning.</summary>
        public float ScorchTimer => _scorchTimer;

        /// <summary>Seconds left of airborne; 0 means grounded.</summary>
        public float AirborneTimer => _airborneTimer;

        /// <summary>Damage this enemy deals: 0.75 while enfeebled, otherwise 1.</summary>
        public float OutgoingDamageMultiplier => _enfeebleTimer > 0f ? EnfeebleDamageMultiplier : 1f;

        /// <summary>Damage this enemy receives; 1 is normal. Enemy.TakeDamage applies it.</summary>
        public float DamageTakenMultiplier { get; set; } = 1f;

        /// <summary>Adds bleed stacks and refreshes the bleed duration (never shortens it). Stacks persist until it expires.</summary>
        public void ApplyBleed(int stacks, float duration)
        {
            if (stacks <= 0 || duration <= 0f) return;
            _bleedStacks += stacks;
            _bleedTimer = Mathf.Max(_bleedTimer, duration);
        }

        /// <summary>Marks the enemy for the next lumen consumer, refreshing the timer (never shortens it).</summary>
        public void ApplyLumenMark(float duration)
        {
            if (duration <= 0f) return;
            _lumenTimer = Mathf.Max(_lumenTimer, duration);
        }

        /// <summary>Consumes an active lumen mark: returns true once, then the mark clears.</summary>
        public bool ConsumeLumenMark()
        {
            if (_lumenTimer <= 0f) return false;
            _lumenTimer = 0f;
            return true;
        }

        /// <summary>Prevents steering for the duration; the longest active root wins.</summary>
        public void ApplyRoot(float duration)
        {
            if (duration <= 0f) return;
            _rootTimer = Mathf.Max(_rootTimer, duration);
        }

        /// <summary>
        /// Multiplies movement speed by factor (0.5 = half speed) for the duration.
        /// The strongest factor and the longest duration win while one slow is active.
        /// </summary>
        public void ApplySlow(float factor, float duration)
        {
            if (duration <= 0f) return;
            float clamped = Mathf.Clamp01(factor);
            _slowFactor = _slowTimer > 0f ? Mathf.Min(_slowFactor, clamped) : clamped;
            _slowTimer = Mathf.Max(_slowTimer, duration);
        }

        /// <summary>Reduces outgoing damage by 25% for the duration; the longest active enfeeble wins.</summary>
        public void ApplyEnfeeble(float duration)
        {
            if (duration <= 0f) return;
            _enfeebleTimer = Mathf.Max(_enfeebleTimer, duration);
        }

        /// <summary>
        /// Burns for damagePerTick every 0.5s for the duration. Re-applying refreshes
        /// the duration and keeps the stronger per-tick damage while already burning.
        /// </summary>
        public void ApplyScorch(float damagePerTick, float duration)
        {
            if (damagePerTick <= 0f || duration <= 0f) return;
            _scorchDamagePerTick = _scorchTimer > 0f ? Mathf.Max(_scorchDamagePerTick, damagePerTick) : damagePerTick;
            _scorchTimer = Mathf.Max(_scorchTimer, duration);
        }

        /// <summary>Lifts the enemy and disables steering for the duration; the longest active lift wins.</summary>
        public void ApplyAirborne(float duration)
        {
            if (duration <= 0f) return;
            _airborneTimer = Mathf.Max(_airborneTimer, duration);
        }

        /// <summary>
        /// Advances every status duration by dt and clears expired effects.
        /// Bleed and scorch damage clocks are driven separately by
        /// <see cref="ConsumeBleedTicks"/> and <see cref="ConsumeScorchTicks"/>,
        /// so the owner can route that damage through its own damage pipeline.
        /// Consume the damage clocks before calling Tick for a frame so the final
        /// tick at expiry still lands.
        /// </summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            if (_bleedTimer > 0f)
            {
                _bleedTimer = Mathf.Max(0f, _bleedTimer - dt);
                if (_bleedTimer <= 0f)
                {
                    _bleedStacks = 0;
                    _bleedTickTimer = 0f;
                }
            }

            if (_lumenTimer > 0f) _lumenTimer = Mathf.Max(0f, _lumenTimer - dt);
            if (_rootTimer > 0f) _rootTimer = Mathf.Max(0f, _rootTimer - dt);
            if (_enfeebleTimer > 0f) _enfeebleTimer = Mathf.Max(0f, _enfeebleTimer - dt);
            if (_airborneTimer > 0f) _airborneTimer = Mathf.Max(0f, _airborneTimer - dt);

            if (_slowTimer > 0f)
            {
                _slowTimer = Mathf.Max(0f, _slowTimer - dt);
                if (_slowTimer <= 0f) _slowFactor = 1f;
            }

            if (_scorchTimer > 0f)
            {
                _scorchTimer = Mathf.Max(0f, _scorchTimer - dt);
                if (_scorchTimer <= 0f)
                {
                    _scorchDamagePerTick = 0f;
                    _scorchTickTimer = 0f;
                }
            }
        }

        /// <summary>
        /// Advances the bleed damage clock by dt and outputs the damage of every
        /// 0.5s tick that elapsed (stacks * 0.5 each). Returns the number of ticks.
        /// Call it before <see cref="Tick"/> each frame; no-op without stacks.
        /// </summary>
        public int ConsumeBleedTicks(float dt, out float damage)
        {
            damage = 0f;
            if (_bleedStacks <= 0 || dt <= 0f) return 0;

            _bleedTickTimer += dt;
            int ticks = Mathf.FloorToInt(_bleedTickTimer / DotTickInterval);
            if (ticks <= 0) return 0;

            _bleedTickTimer -= ticks * DotTickInterval;
            damage = ticks * _bleedStacks * BleedDamagePerStack;
            return ticks;
        }

        /// <summary>
        /// Advances the scorch damage clock by dt and outputs the damage of every
        /// 0.5s tick that elapsed. Returns the number of ticks.
        /// Call it before <see cref="Tick"/> each frame; no-op when not burning.
        /// </summary>
        public int ConsumeScorchTicks(float dt, out float damage)
        {
            damage = 0f;
            if (_scorchTimer <= 0f || dt <= 0f) return 0;

            _scorchTickTimer += dt;
            int ticks = Mathf.FloorToInt(_scorchTickTimer / DotTickInterval);
            if (ticks <= 0) return 0;

            _scorchTickTimer -= ticks * DotTickInterval;
            damage = ticks * _scorchDamagePerTick;
            return ticks;
        }
    }
}
