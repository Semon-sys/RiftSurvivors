using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>
    /// Pure proc maths for the keystones: no scene, no state, easy to pin in EditMode tests.
    /// The engine below only feeds these helpers counters and timers.
    /// </summary>
    public static class KeystoneMath
    {
        // Warlord: crits heal a fraction of the hit.
        public const float WarlordHealRatio = 0.06f;

        // Soul Harvest: permanent run stacks, capped.
        public const int SoulMaxStacks = 10;
        public const float SoulDamagePerStack = 0.04f;

        // Tempo Surge: N hits inside the window start an attack-speed burst.
        public const int TempoHitsPerBurst = 5;
        public const float TempoBurstDuration = 3f;
        public const float TempoAttackSpeedBonus = 0.30f;
        public const float TempoStreakWindow = 2.5f;

        // Storm Proc: chance on hit, chains to nearby enemies.
        public const float StormChance = 0.25f;
        public const float StormDamageRatio = 0.5f;
        public const int StormJumps = 3;
        public const float StormRadius = 5f;
        public const float StormInternalCooldown = 0.35f;

        // Windrunner: short speed window after a kill.
        public const float WindrunnerDuration = 3f;
        public const float WindrunnerMoveBonus = 0.25f;

        // Vanguard Strike: per-enemy shred stacks that add bonus damage.
        public const int VanguardMaxStacks = 5;
        public const float VanguardShredPerStack = 0.06f;
        public const float VanguardStackDuration = 4f;

        public static int WarlordHeal(float damage) =>
            Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(0f, damage) * WarlordHealRatio));

        public static int SoulStacksAfterKill(int stacks) => Mathf.Clamp(stacks + 1, 0, SoulMaxStacks);

        public static float SoulDamageMultiplier(int stacks) =>
            1f + Mathf.Clamp(stacks, 0, SoulMaxStacks) * SoulDamagePerStack;

        public static bool TempoBurstReady(int hitStreak) => hitStreak >= TempoHitsPerBurst;

        public static float TempoAttackSpeedMultiplier(bool burstActive) =>
            burstActive ? 1f + TempoAttackSpeedBonus : 1f;

        public static bool StormProcs(float roll, float chance) =>
            roll >= 0f && roll < Mathf.Clamp01(chance);

        public static float StormDamage(float hitDamage) =>
            Mathf.Max(1f, Mathf.Max(0f, hitDamage) * StormDamageRatio);

        public static float WindrunnerMoveMultiplier(bool active) =>
            active ? 1f + WindrunnerMoveBonus : 1f;

        public static int VanguardStacksAfterHit(int stacks) =>
            Mathf.Clamp(stacks + 1, 0, VanguardMaxStacks);

        public static float VanguardBonusDamage(float hitDamage, int stacks) =>
            Mathf.Max(0f, hitDamage) * VanguardShredPerStack * Mathf.Clamp(stacks, 0, VanguardMaxStacks);
    }

    /// <summary>
    /// Runs one equipped keystone: turns hit/kill callbacks into procs and exposes the
    /// resulting multipliers and counters. Proc maths lives in <see cref="KeystoneMath"/>.
    /// </summary>
    public sealed class KeystoneEngine : MonoBehaviour
    {
        sealed class ShredState
        {
            public int Stacks;
            public float Timer;
        }

        readonly Dictionary<Enemy, ShredState> _shred = new Dictionary<Enemy, ShredState>();
        readonly List<Enemy> _expiredShred = new List<Enemy>();

        KeystoneId _keystone = KeystoneId.Warlord;
        float _stormCooldown;
        float _tempoBoost;
        float _tempoIdle;
        int _tempoStreak;
        float _windrunnerTimer;
        int _soulStacks;
        int _warlordProcs;
        int _stormProcs;
        int _vanguardApplications;

        /// <summary>Equipped keystone. Changing it wipes stacks, timers and shred.</summary>
        public KeystoneId Keystone
        {
            get => _keystone;
            set
            {
                if (_keystone == value) return;
                _keystone = value;
                ResetState();
                RaiseStatsChanged();
            }
        }

        /// <summary>Fired whenever a keystone proc actually triggers (enemy may be null).</summary>
        public event System.Action<KeystoneId, Enemy> ProcTriggered;

        /// <summary>Raised whenever a keystone multiplier changes; GameDirector rebuilds run stats on it.</summary>
        public event System.Action StatsChanged;

        /// <summary>When true (default) Update advances timers; set false if the director drives Tick.</summary>
        public bool SelfTick { get; set; } = true;

        // ---- read-only state for tests and integration
        public int SoulStacks => _soulStacks;
        public float SoulDamageMultiplier => KeystoneMath.SoulDamageMultiplier(_soulStacks);
        public int TempoStacks => _tempoStreak;
        public float TempoBurstRemaining => _tempoBoost;
        public float AttackSpeedMultiplier => KeystoneMath.TempoAttackSpeedMultiplier(_tempoBoost > 0f);
        public float WindrunnerRemaining => _windrunnerTimer;
        public float MoveSpeedMultiplier => KeystoneMath.WindrunnerMoveMultiplier(_windrunnerTimer > 0f);
        public int WarlordProcs => _warlordProcs;
        public int StormProcs => _stormProcs;
        public int VanguardApplications => _vanguardApplications;
        public float StormCooldown => _stormCooldown;

        public int VanguardStacksOn(Enemy enemy)
        {
            if (enemy == null) return 0;
            return _shred.TryGetValue(enemy, out ShredState shred) ? shred.Stacks : 0;
        }

        // ------------------------------------------------------------------ hooks

        /// <summary>Called by the director's damage path for every enemy hit.</summary>
        public void OnHit(Enemy enemy, float damage, bool crit)
        {
            switch (_keystone)
            {
                case KeystoneId.Warlord:
                    if (!crit) return;
                    _warlordProcs++;
                    PlayerController player = GameDirector.I != null ? GameDirector.I.Player : null;
                    if (player != null) player.Heal(1);
                    PlayProcAudio("pickup", 0.35f);
                    SpawnProcFx(transform.position, Palette.Lime, false);
                    ProcTriggered?.Invoke(KeystoneId.Warlord, enemy);
                    break;

                case KeystoneId.TempoSurge:
                    _tempoStreak++;
                    _tempoIdle = 0f;
                    if (!KeystoneMath.TempoBurstReady(_tempoStreak)) return;
                    _tempoStreak = 0;
                    _tempoBoost = KeystoneMath.TempoBurstDuration;
                    RaiseStatsChanged();
                    PlayProcAudio("levelup", 0.25f);
                    SpawnProcFx(transform.position, Palette.Amber, true);
                    ProcTriggered?.Invoke(KeystoneId.TempoSurge, enemy);
                    break;

                case KeystoneId.StormProc:
                    if (enemy == null || _stormCooldown > 0f) return;
                    if (!KeystoneMath.StormProcs(UnityEngine.Random.value, KeystoneMath.StormChance)) return;
                    Vector3 stormPos = enemy.transform.position;
                    int jumps = ChainLightning(enemy, stormPos, damage);
                    if (jumps <= 0) return;
                    _stormCooldown = KeystoneMath.StormInternalCooldown;
                    _stormProcs++;
                    PlayProcAudio("hit", 0.4f);
                    SpawnProcFx(stormPos, Palette.Cyan, true);
                    ProcTriggered?.Invoke(KeystoneId.StormProc, enemy);
                    break;

                case KeystoneId.VanguardStrike:
                    if (enemy == null) return;
                    ApplyVanguard(enemy, damage);
                    break;

                case KeystoneId.SoulHarvest:
                case KeystoneId.Windrunner:
                    break; // kill-driven
            }
        }

        /// <summary>Called by the director's kill path for every enemy death.</summary>
        public void OnKill(Enemy enemy)
        {
            switch (_keystone)
            {
                case KeystoneId.SoulHarvest:
                    int before = _soulStacks;
                    _soulStacks = KeystoneMath.SoulStacksAfterKill(_soulStacks);
                    if (_soulStacks == before) return;
                    RaiseStatsChanged();
                    SpawnProcFx(enemy != null ? enemy.transform.position : transform.position, Palette.Violet, false);
                    ProcTriggered?.Invoke(KeystoneId.SoulHarvest, enemy);
                    break;

                case KeystoneId.Windrunner:
                    _windrunnerTimer = KeystoneMath.WindrunnerDuration;
                    RaiseStatsChanged();
                    PlayProcAudio("dash", 0.3f);
                    SpawnProcFx(transform.position, Palette.Lime, true);
                    ProcTriggered?.Invoke(KeystoneId.Windrunner, enemy);
                    break;

                case KeystoneId.VanguardStrike:
                    if (enemy != null && _shred.Remove(enemy)) RaiseStatsChanged();
                    break;
            }
        }

        /// <summary>Advances timers and expiry. Called by Update, or manually from tests.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            if (_stormCooldown > 0f) _stormCooldown = Mathf.Max(0f, _stormCooldown - dt);

            if (_tempoBoost > 0f)
            {
                _tempoBoost = Mathf.Max(0f, _tempoBoost - dt);
                if (_tempoBoost <= 0f) RaiseStatsChanged();
            }
            else if (_tempoStreak > 0)
            {
                _tempoIdle += dt;
                if (_tempoIdle >= KeystoneMath.TempoStreakWindow)
                {
                    _tempoStreak = 0;
                    _tempoIdle = 0f;
                }
            }

            if (_windrunnerTimer > 0f)
            {
                _windrunnerTimer = Mathf.Max(0f, _windrunnerTimer - dt);
                if (_windrunnerTimer <= 0f) RaiseStatsChanged();
            }

            TickShred(dt);
        }

        /// <summary>
        /// Folds the keystone's live multipliers into a stat block: attack speed, move speed
        /// and soul damage. GameDirector calls this from RebuildRunStats after tomes and shrines.
        /// </summary>
        public void ApplyToStats(PlayerStats stats)
        {
            if (stats == null) return;
            stats.FireRate *= AttackSpeedMultiplier;
            stats.MoveSpeed *= MoveSpeedMultiplier;
            stats.Damage *= SoulDamageMultiplier;
        }

        void Update()
        {
            if (SelfTick) Tick(Time.deltaTime);
        }

        // -------------------------------------------------------------- internals

        void RaiseStatsChanged() => StatsChanged?.Invoke();

        void ApplyVanguard(Enemy enemy, float damage)
        {
            Vector3 position = enemy.transform.position;
            if (!_shred.TryGetValue(enemy, out ShredState shred))
            {
                shred = new ShredState();
                _shred[enemy] = shred;
            }

            float bonus = KeystoneMath.VanguardBonusDamage(damage, shred.Stacks);
            int before = shred.Stacks;
            shred.Stacks = KeystoneMath.VanguardStacksAfterHit(shred.Stacks);
            shred.Timer = KeystoneMath.VanguardStackDuration;
            _vanguardApplications++;
            if (shred.Stacks != before) RaiseStatsChanged();

            if (bonus > 0f)
            {
                Vector3 push = position - transform.position;
                push.y = 0f;
                enemy.TakeDamage(bonus, push.sqrMagnitude > 0.0001f ? push.normalized : Vector3.forward, false);
            }

            PlayProcAudio("hit", 0.25f);
            SpawnProcFx(position, Palette.Amber, false);
            ProcTriggered?.Invoke(KeystoneId.VanguardStrike, enemy);
        }

        int ChainLightning(Enemy source, Vector3 origin, float damage)
        {
            Collider[] hits = Physics.OverlapSphere(origin, KeystoneMath.StormRadius, ~0, QueryTriggerInteraction.Ignore);
            var candidates = new List<Enemy>();
            for (int i = 0; i < hits.Length; i++)
            {
                Collider hit = hits[i];
                if (hit == null) continue;
                Enemy candidate = hit.GetComponentInParent<Enemy>();
                if (candidate == null || candidate == source || candidates.Contains(candidate)) continue;
                candidates.Add(candidate);
            }

            int jumps = 0;
            for (int jump = 0; jump < KeystoneMath.StormJumps && candidates.Count > 0; jump++)
            {
                int nearestIndex = -1;
                float nearestSqr = float.MaxValue;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Enemy candidate = candidates[i];
                    if (candidate == null) continue;
                    float sqr = (candidate.transform.position - origin).sqrMagnitude;
                    if (sqr >= nearestSqr) continue;
                    nearestSqr = sqr;
                    nearestIndex = i;
                }
                if (nearestIndex < 0) break;

                Enemy target = candidates[nearestIndex];
                candidates.RemoveAt(nearestIndex);
                if (target == null) continue;

                Vector3 targetPosition = target.transform.position;
                Vector3 direction = targetPosition - origin;
                direction.y = 0f;
                target.TakeDamage(KeystoneMath.StormDamage(damage),
                    direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward, false);
                SpawnChainFx(targetPosition);
                jumps++;
            }

            return jumps;
        }

        void TickShred(float dt)
        {
            if (_shred.Count == 0) return;
            _expiredShred.Clear();
            foreach (KeyValuePair<Enemy, ShredState> pair in _shred)
            {
                ShredState shred = pair.Value;
                shred.Timer -= dt;
                if (shred.Timer <= 0f || pair.Key == null) _expiredShred.Add(pair.Key);
            }
            for (int i = 0; i < _expiredShred.Count; i++) _shred.Remove(_expiredShred[i]);
            if (_expiredShred.Count > 0) RaiseStatsChanged();
            _expiredShred.Clear();
        }

        void ResetState()
        {
            _shred.Clear();
            _expiredShred.Clear();
            _stormCooldown = 0f;
            _tempoBoost = 0f;
            _tempoIdle = 0f;
            _tempoStreak = 0;
            _windrunnerTimer = 0f;
            _soulStacks = 0;
            _warlordProcs = 0;
            _stormProcs = 0;
            _vanguardApplications = 0;
        }

        void PlayProcAudio(string cue, float volume)
        {
            GameDirector director = GameDirector.I;
            if (director != null) director.PlayAudio(cue, volume);
        }

        void SpawnProcFx(Vector3 position, Color color, bool nova)
        {
            // EditMode tests exercise the engine without a scene; never spawn primitives there.
            if (!Application.isPlaying) return;
            if (nova) CombatFx.SpawnNova(position, 1.8f, color);
            else CombatFx.SpawnImpact(position + Vector3.up * 0.8f, color, 1f);
        }

        void SpawnChainFx(Vector3 position)
        {
            // Every storm jump gets its own crackle at the struck enemy.
            if (!Application.isPlaying) return;
            CombatFx.SpawnImpact(position + Vector3.up * 0.8f, Palette.Cyan, 0.9f);
        }
    }
}
