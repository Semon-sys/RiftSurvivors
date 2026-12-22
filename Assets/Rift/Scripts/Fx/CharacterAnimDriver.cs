using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Lightweight character animation driver shared by the player warrior and shop NPCs.
    ///
    /// Rigged characters (Animator + AnimatorController) get their state forwarded to the
    /// controller's parameters (Speed / Airborne / Attack / AttackIndex / Hit / Dead - see
    /// Docs/CONTRACTS.md) with a subtle procedural layer on top (lean, landing squash, attack
    /// pulse). Idle and Run/Locomotion are cross-faded by speed so a rigged character never
    /// freezes in its bind pose. Unrigged statues never freeze either: breathing scale, idle
    /// head look and lantern sway keep every shopkeeper alive.
    ///
    /// Everything runs in LateUpdate: the Animator has already written its pose by then, so
    /// the scale/rotation lock here always wins - an animation clip can never blow the model
    /// back up to its un-normalised FBX size.
    ///
    /// Chat 1 calls the public hooks; nothing here touches gameplay state.
    /// </summary>
    public sealed class CharacterAnimDriver : MonoBehaviour
    {
        [Header("Targets")]
        [Tooltip("Visual root that receives the procedural layer (defaults to this transform).")]
        public Transform Model;
        public Animator Animator;
        public Transform Head;
        public Transform Lantern;

        [Header("Idle (unrigged or layered)")]
        public float BreathAmplitude = 0.012f;
        public float BreathSpeed = 1.7f;
        public float HeadLookDegrees = 9f;
        public float HeadLookSpeed = 0.23f;
        public float LanternSwayDegrees = 7f;

        [Header("Motion layer")]
        public float LeanDegrees = 10f;
        public float AttackPulseDegrees = 7f;
        public float HitPulseDegrees = 9f;
        public float SquashAmount = 0.10f;

        [Header("Locomotion cross-fade")]
        [Tooltip("Name of the looping idle state in the AnimatorController.")]
        public string IdleState = "Idle";
        [Tooltip("Name of the run state; when the controller has none, LocomotionState is used.")]
        public string RunState = "Run";
        [Tooltip("Blend-tree state that carries Walk/Run when there is no dedicated Run state.")]
        public string LocomotionState = "Locomotion";
        [Tooltip("Speed ratio above which Idle cross-fades into Run/Locomotion.")]
        public float RunSpeedThreshold = 0.12f;
        [Tooltip("Cross-fade duration in seconds.")]
        public float CrossFadeSeconds = 0.15f;
        [Tooltip("Damping applied to the Speed animator parameter.")]
        public float SpeedDamping = 0.1f;

        Vector3 _modelScale;
        Quaternion _modelRot;
        Vector3 _headRot;
        Quaternion _headBase;
        Quaternion _lanternBase;
        float _phase;
        float _attackPulse;
        float _hitPulse;
        float _squash;
        float _speedRatio;
        bool _grounded = true;
        bool _sliding;
        bool _prevGrounded = true;
        bool _rigged;
        float _seed;

        int _idleHash;
        int _runHash;
        int _locomotionHash;
        bool _hasIdle;
        bool _hasRun;
        bool _hasLocomotion;
        bool _hasSpeedParameter;
        bool _hasAirborneParameter;
        bool _hasSlidingParameter;
        bool _hasAttackTrigger;
        bool _hasHitTrigger;
        bool _hasDeadParameter;
        bool _parametersResolved;
        bool _locomotionResolved;
        float _crossFadeCooldown;

        void Awake()
        {
            if (Model == null) Model = transform;
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            _rigged = Animator != null && Animator.runtimeAnimatorController != null;
            _modelScale = Model.localScale;
            _modelRot = Model.localRotation;
            if (Head != null)
            {
                _headBase = Head.localRotation;
                _headRot = Head.localEulerAngles;
            }
            if (Lantern != null) _lanternBase = Lantern.localRotation;
            _seed = Mathf.Abs(transform.position.x * 0.37f + transform.position.z * 0.61f);
            _phase = _seed;
        }

        // ------------------------------------------------------------------ hooks (Chat 1)
        /// <summary>speedRatio: 0..1 of max move speed; grounded: feet on the floor; sliding: dash/slide.</summary>
        public void SetLocomotionState(float speedRatio, bool grounded, bool isSliding)
        {
            _speedRatio = Mathf.Clamp01(speedRatio);
            _grounded = grounded;
            _sliding = isSliding;
            if (_rigged)
            {
                EnsureParameters();
                if (_hasSpeedParameter) Animator.SetFloat("Speed", _speedRatio);
                if (_hasAirborneParameter) Animator.SetBool("Airborne", !grounded);
                if (_hasSlidingParameter) Animator.SetBool("Sliding", isSliding);
            }
        }

        public void TriggerAttack()
        {
            _attackPulse = 1f;
            if (!_rigged) return;
            EnsureParameters();
            if (_hasAttackTrigger) Animator.SetTrigger("Attack");
        }

        public void TriggerHit()
        {
            _hitPulse = 1f;
            if (!_rigged) return;
            EnsureParameters();
            if (_hasHitTrigger) Animator.SetTrigger("Hit");
        }

        public void SetDead(bool dead)
        {
            if (!_rigged) return;
            EnsureParameters();
            if (_hasDeadParameter) Animator.SetBool("Dead", dead);
        }

        // ------------------------------------------------------------------ procedural layer
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _phase += dt * BreathSpeed * (1f + _speedRatio * 0.8f);
            if (!_grounded && _prevGrounded) _squash = 0f;
            if (_grounded && !_prevGrounded) _squash = 1f;      // landing
            _prevGrounded = _grounded;
            _squash = Mathf.Max(0f, _squash - dt * 4.5f);
            _attackPulse = Mathf.Max(0f, _attackPulse - dt * 5.5f);
            _hitPulse = Mathf.Max(0f, _hitPulse - dt * 4.0f);

            UpdateLocomotion(dt);

            // breathing (always - statues breathe, rigged characters get it layered on the prop too)
            float breath = Mathf.Sin(_phase) * BreathAmplitude;
            float squash = _squash * SquashAmount;
            Vector3 scale = _modelScale;
            scale.y *= 1f + breath - squash;
            scale.x *= 1f - breath * 0.5f + squash * 0.6f;
            scale.z *= 1f - breath * 0.5f + squash * 0.6f;
            Model.localScale = scale;   // runs after the Animator: clips can never overwrite it

            // lean / pulses
            float lean = LeanDegrees * _speedRatio * (_sliding ? 1.8f : 1f);
            float pitch = lean - AttackPulseDegrees * _attackPulse - HitPulseDegrees * _hitPulse;
            float roll = Mathf.Sin(_phase * 0.5f) * 1.2f;
            Model.localRotation = _modelRot * Quaternion.Euler(pitch, 0f, roll);

            // head look (slow wander, suppressed while running)
            if (Head != null)
            {
                float look = (1f - _speedRatio * 0.7f) * HeadLookDegrees;
                float yaw = Mathf.Sin(_phase * HeadLookSpeed * 6f + _seed) * look;
                float nod = Mathf.Sin(_phase * HeadLookSpeed * 4f + 1.7f + _seed) * look * 0.45f;
                Head.localRotation = _headBase * Quaternion.Euler(nod, yaw, 0f);
            }

            // lantern pendulum
            if (Lantern != null)
            {
                float sway = Mathf.Sin(_phase * 1.3f + _seed) * LanternSwayDegrees * (0.35f + _speedRatio);
                Lantern.localRotation = _lanternBase * Quaternion.Euler(sway, 0f, sway * 0.6f);
            }
        }

        /// <summary>
        /// Cross-fades Idle and Run/Locomotion from the speed ratio. Only steers while the
        /// controller is already in one of those states, so attack/hit/jump/death clips are
        /// never interrupted; a cooldown stops a half-finished fade from being restarted.
        /// </summary>
        void UpdateLocomotion(float dt)
        {
            if (!_rigged) return;
            if (!_locomotionResolved) ResolveLocomotion();
            if (!_rigged) return;

            if (_hasSpeedParameter) Animator.SetFloat("Speed", _speedRatio, SpeedDamping, dt);
            if (_hasAirborneParameter) Animator.SetBool("Airborne", !_grounded);
            if (_hasSlidingParameter) Animator.SetBool("Sliding", _sliding);

            if (_crossFadeCooldown > 0f)
            {
                _crossFadeCooldown -= dt;
                return;
            }

            int current = Animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            if (!IsLocomotionState(current)) return;   // busy with a one-shot clip

            int desired;
            if (_speedRatio > RunSpeedThreshold)
                desired = _hasRun ? _runHash : (_hasLocomotion ? _locomotionHash : 0);
            else
                desired = _hasIdle ? _idleHash : 0;

            if (desired == 0 || desired == current) return;
            Animator.CrossFadeInFixedTime(desired, Mathf.Max(0.01f, CrossFadeSeconds), 0, 0f);
            _crossFadeCooldown = Mathf.Max(0.01f, CrossFadeSeconds);
        }

        bool IsLocomotionState(int stateHash)
        {
            if (stateHash == 0) return true;   // animator not initialised yet: steer it to Idle/Run
            return (_hasIdle && stateHash == _idleHash) ||
                   (_hasRun && stateHash == _runHash) ||
                   (_hasLocomotion && stateHash == _locomotionHash);
        }

        void ResolveLocomotion()
        {
            _locomotionResolved = true;
            if (Animator == null || Animator.runtimeAnimatorController == null)
            {
                _rigged = false;
                return;
            }

            _idleHash = Animator.StringToHash(IdleState);
            _runHash = Animator.StringToHash(RunState);
            _locomotionHash = Animator.StringToHash(LocomotionState);
            _hasIdle = Animator.HasState(0, _idleHash);
            _hasRun = Animator.HasState(0, _runHash);
            _hasLocomotion = Animator.HasState(0, _locomotionHash);

            EnsureParameters();
            if (_hasSpeedParameter) Animator.SetFloat("Speed", 0f);
        }

        /// <summary>Caches which controller parameters exist so a bare controller never logs warnings.</summary>
        void EnsureParameters()
        {
            if (_parametersResolved) return;
            _parametersResolved = true;
            if (Animator == null) return;
            AnimatorControllerParameter[] parameters = Animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                switch (parameters[i].name)
                {
                    case "Speed": _hasSpeedParameter = true; break;
                    case "Airborne": _hasAirborneParameter = true; break;
                    case "Sliding": _hasSlidingParameter = true; break;
                    case "Attack": _hasAttackTrigger = true; break;
                    case "Hit": _hasHitTrigger = true; break;
                    case "Dead": _hasDeadParameter = true; break;
                }
            }
        }
    }
}
