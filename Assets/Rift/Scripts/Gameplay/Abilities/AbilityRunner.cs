using System;
using RiftSurvivors.Content;
using UnityEngine;

namespace RiftSurvivors.Gameplay.Abilities
{
    /// <summary>
    /// Owns one champion kit for a run: level gates, per-slot cooldowns and cast requests.
    /// Pure bookkeeping - damage, enemy status and visuals are applied by subscribers to
    /// <see cref="AbilityCast"/> / <see cref="AbilityResolved"/>.
    /// </summary>
    public sealed class AbilityRunner : MonoBehaviour
    {
        public const int SlotCount = 3;

        /// <summary>The kit this runner casts (set through <see cref="SetKit(ChampionKitDefinition)"/>).</summary>
        public ChampionKitDefinition Kit { get; private set; }

        /// <summary>Flat ability haste stat; cooldowns use <see cref="AbilityMath.EffectiveCooldown"/>.</summary>
        public float AbilityHaste;

        /// <summary>Player level. Gates the ultimate (rank 1 at 6, 2 at 11, 3 at 16).</summary>
        public int Level = 1;

        /// <summary>World-space origin is the owner's position plus this offset (chest height by default).</summary>
        public Vector3 OriginOffset = Vector3.up * 0.9f;

        /// <summary>World-space aim direction used by every cast. The owner updates it each frame.</summary>
        public Vector3 AimDirection = Vector3.forward;

        /// <summary>Multiplier applied to kit damage, normally PlayerStats.Damage.</summary>
        public float DamageScale = 1f;

        /// <summary>When true, casts fail until <see cref="HasTarget"/> is set.</summary>
        public bool RequireTarget;

        /// <summary>Whether a target exists in range; written by the owner that resolves targeting.</summary>
        public bool HasTarget = true;

        readonly float[] _remaining = new float[SlotCount];
        readonly float[] _totals = new float[SlotCount];
        IChampionKit _handler;

        /// <summary>Raised after a successful cast: slot, the ability that fired, and the cast origin.</summary>
        public event Action<AbilitySlot, AbilityDefinition, Vector3> AbilityCast;

        /// <summary>Raised when a slot's remaining cooldown changes (on cast and every cooling tick).</summary>
        public event Action<AbilitySlot, float> CooldownChanged;

        /// <summary>Raised after <see cref="AbilityCast"/> with the kit's resolved numbers.</summary>
        public event Action<AbilitySlot, AbilityCastResult> AbilityResolved;

        /// <summary>The kit math currently bound to this runner.</summary>
        public IChampionKit Handler => _handler;

        /// <summary>World-space cast origin.</summary>
        public Vector3 Origin => transform.position + OriginOffset;

        // ---------------------------------------------------------------- setup

        public void SetKit(ChampionKitDefinition kit)
        {
            Kit = kit;
            _handler = ChampionKitHandlers.For(kit);
            ResetCooldowns();
        }

        public void SetKit(ChampionKitId id)
        {
            SetKit(ChampionKitDatabase.Get(id));
        }

        public void SetLevel(int level)
        {
            Level = Mathf.Max(1, level);
        }

        // ------------------------------------------------------------ readiness

        /// <summary>Primary and Secondary are always available; the Ultimate unlocks at level 6.</summary>
        public bool IsUnlocked(AbilitySlot slot)
        {
            return slot != AbilitySlot.Ultimate || Level >= AbilityMath.UltimateUnlockLevel;
        }

        /// <summary>Rank of a slot at the current level (0 when locked).</summary>
        public int RankOf(AbilitySlot slot)
        {
            AbilityDefinition ability = Kit != null ? Kit.Ability(slot) : null;
            if (ability == null) return 0;
            if (slot == AbilitySlot.Ultimate)
                return Mathf.Clamp(AbilityMath.UltimateRank(Level), 0, ability.MaxRank);
            return Mathf.Clamp(1 + (Level - 1) / 5, 1, ability.MaxRank);
        }

        static bool IsValidSlot(AbilitySlot slot)
        {
            int index = (int)slot;
            return index >= 0 && index < SlotCount;
        }

        /// <summary>Remaining cooldown in seconds (0 when ready or for an invalid slot).</summary>
        public float CooldownOf(AbilitySlot slot)
        {
            return IsValidSlot(slot) ? _remaining[(int)slot] : 0f;
        }

        /// <summary>Full cooldown of the last cast in seconds (0 before the first cast).</summary>
        public float TotalCooldownOf(AbilitySlot slot)
        {
            return IsValidSlot(slot) ? _totals[(int)slot] : 0f;
        }

        /// <summary>Remaining fraction 0..1 for radial UI fill.</summary>
        public float CooldownFraction(AbilitySlot slot)
        {
            if (!IsValidSlot(slot)) return 0f;
            float total = _totals[(int)slot];
            return total <= 0f ? 0f : Mathf.Clamp01(_remaining[(int)slot] / total);
        }

        public bool IsReady(AbilitySlot slot)
        {
            return IsValidSlot(slot) && IsUnlocked(slot) && _remaining[(int)slot] <= 0f;
        }

        public AbilityDefinition AbilityOf(AbilitySlot slot)
        {
            return Kit != null ? Kit.Ability(slot) : null;
        }

        // ----------------------------------------------------------------- loop

        /// <summary>Advances every slot's cooldown. The owner calls this once per frame.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_remaining[i] <= 0f) continue;
                _remaining[i] = Mathf.Max(0f, _remaining[i] - dt);
                CooldownChanged?.Invoke((AbilitySlot)i, _remaining[i]);
            }
        }

        /// <summary>
        /// Casts a slot when it is unlocked, off cooldown and (if required) has a target.
        /// Returns false otherwise and changes nothing.
        /// </summary>
        public bool TryCast(AbilitySlot slot)
        {
            if (Kit == null || _handler == null) return false;
            if (!IsValidSlot(slot)) return false;
            if (!IsUnlocked(slot)) return false;
            if (RequireTarget && !HasTarget) return false;

            int index = (int)slot;
            if (_remaining[index] > 0f) return false;

            AbilityDefinition ability = Kit.Ability(slot);
            if (ability == null) return false;

            int rank = Mathf.Max(1, RankOf(slot));
            Vector3 aim = AimDirection.sqrMagnitude > 0.0001f ? AimDirection.normalized : transform.forward;
            Vector3 origin = Origin;

            AbilityCastResult result = _handler.Execute(
                new AbilityCastContext(slot, ability, rank, origin, aim, DamageScale));

            _totals[index] = AbilityMath.EffectiveCooldown(ability.BaseCooldown, AbilityHaste);
            _remaining[index] = _totals[index];

            CooldownChanged?.Invoke(slot, _remaining[index]);
            AbilityCast?.Invoke(slot, ability, origin);
            AbilityResolved?.Invoke(slot, result);
            return true;
        }

        public void ResetCooldowns()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                _remaining[i] = 0f;
                _totals[i] = 0f;
            }
        }
    }
}
