using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Lightweight character animation driver shared by the player warrior and shop NPCs.
    ///
    /// Rigged characters (Animator + AnimatorController) get their state forwarded to the
    /// controller's parameters (Speed / Airborne / Attack / AttackIndex / Hit / Dead - see
    /// Docs/CONTRACTS.md) with a subtle procedural layer on top (lean, landing squash, attack
    /// pulse). Unrigged statues never freeze: breathing scale, idle head look and lantern sway
    /// keep every shopkeeper alive.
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
                Animator.SetFloat("Speed", _speedRatio);
                Animator.SetBool("Airborne", !grounded);
            }
        }

        public void TriggerAttack()
        {
            _attackPulse = 1f;
            if (_rigged) Animator.SetTrigger("Attack");
        }

        public void TriggerHit()
        {
            _hitPulse = 1f;
            if (_rigged) Animator.SetTrigger("Hit");
        }

        public void SetDead(bool dead)
        {
            if (_rigged) Animator.SetBool("Dead", dead);
        }

        // ------------------------------------------------------------------ procedural layer
        void Update()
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

            // breathing (always - statues breathe, rigged characters get it layered on the prop too)
            float breath = Mathf.Sin(_phase) * BreathAmplitude;
            float squash = _squash * SquashAmount;
            Vector3 scale = _modelScale;
            scale.y *= 1f + breath - squash;
            scale.x *= 1f - breath * 0.5f + squash * 0.6f;
            scale.z *= 1f - breath * 0.5f + squash * 0.6f;
            Model.localScale = scale;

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
    }
}
