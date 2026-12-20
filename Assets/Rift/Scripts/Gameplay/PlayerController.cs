using System;
using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// Physics-driven survivor: Rigidbody capsule, jump/dash, weapons, items and
    /// a character sheet combined through StatPipeline.
    /// </summary>
    public sealed class PlayerController : MonoBehaviour
    {
        public PlayerStats Stats { get; private set; }
        public PlayerStats BaseStats { get; private set; }
        public CharacterDefinition Character { get; private set; }
        public List<WeaponInstance> Weapons { get; } = new List<WeaponInstance>();
        public List<ItemDefinition> Items { get; } = new List<ItemDefinition>();
        public int Hp { get; private set; }
        public int MaxHp => Stats.MaxHp;
        public bool IsInvulnerable => _invuln > 0f;
        public bool IsGrounded => _grounded;
        public Transform Model => _model;

        public event Action<int, int> HpChanged;
        public event Action Died;

        GameDirector _director;
        Rigidbody _rb;
        Transform _model;
        Transform _camera;
        Animator _animator;
        Vector3 _moveInput;
        bool _grounded;
        float _coyote;
        float _jumpBuffer;
        float _dashTimer;
        float _invuln;
        float _regenTimer;
        bool _dead;
        int _tomeMight;
        int _tomeVitality;
        int _tomeHaste;

        const float JumpSpeed = 9.4f;
        const float GravityLimit = -30f;

        public static PlayerController Create(GameDirector director, Vector3 position)
        {
            var go = new GameObject("Player");
            go.transform.position = position;
            var player = go.AddComponent<PlayerController>();
            player.Init(director);
            return player;
        }

        void Init(GameDirector director)
        {
            _director = director;
            _camera = director.Camera.transform;
            gameObject.layer = 2; // Ignore Raycast: keeps the camera collision off the player
            BaseStats = new PlayerStats();
            Character = CharacterDatabase.Get("knight");
            Stats = StatPipeline.Compute(BaseStats, Character, Items);
            Hp = Stats.MaxHp;

            var capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.height = 1.6f;
            capsule.radius = 0.35f;
            capsule.center = new Vector3(0f, 0.8f, 0f);

            _rb = gameObject.AddComponent<Rigidbody>();
            _rb.mass = 1f;
            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            var modelGo = new GameObject("Model");
            modelGo.transform.SetParent(transform, false);
            _model = modelGo.transform;

            GameObject knightAsset = Resources.Load<GameObject>("Knight/Knight");
            if (knightAsset != null)
            {
                GameObject knight = Instantiate(knightAsset, _model, false);
                knight.transform.localPosition = Vector3.zero;
                knight.transform.localRotation = Quaternion.identity;
                knight.transform.localScale = Vector3.one;
                _animator = knight.GetComponent<Animator>();
                if (_animator == null) _animator = knight.AddComponent<Animator>();
                _animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("KnightAnimator");
                _animator.applyRootMotion = false;
            }

            HpChanged?.Invoke(Hp, Stats.MaxHp);
        }

        // ------------------------------------------------------------ loadout

        public void EquipCharacter(CharacterDefinition character, int tomeMight, int tomeVitality, int tomeHaste)
        {
            Character = character ?? CharacterDatabase.Get("knight");
            _tomeMight = tomeMight;
            _tomeVitality = tomeVitality;
            _tomeHaste = tomeHaste;
            RecomputeStats(true);
        }

        public void RecomputeStats(bool fullHeal = false)
        {
            int oldMax = Stats?.MaxHp ?? 0;
            int oldHp = Hp;
            Stats = StatPipeline.Compute(BaseStats, Character, Items, _tomeMight, _tomeVitality, _tomeHaste);
            if (fullHeal) Hp = Stats.MaxHp;
            else if (Stats.MaxHp > oldMax) Hp = Mathf.Min(Stats.MaxHp, oldHp + (Stats.MaxHp - oldMax));
            else Hp = Mathf.Min(oldHp, Stats.MaxHp);
            HpChanged?.Invoke(Hp, Stats.MaxHp);
        }

        public bool AddWeapon(WeaponDefinition def)
        {
            if (def == null || Weapons.Count >= 5) return false;
            Weapons.Add(new WeaponInstance(def));
            return true;
        }

        public bool UpgradeWeapon(string id)
        {
            foreach (WeaponInstance w in Weapons)
                if (w.Def.Id == id) return w.LevelUp();
            return false;
        }

        public void AddItem(ItemDefinition item)
        {
            if (item == null) return;
            Items.Add(item);
            RecomputeStats();
        }

        public void AddStatUpgrade(string id)
        {
            if (BaseStats.Apply(id)) RecomputeStats();
        }

        // --------------------------------------------------------------- loop

        void Update()
        {
            if (_dead || _director == null || !_director.IsSimulating) return;

            float dt = Time.deltaTime;
            UpdateGrounded();

            Keyboard kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            bool jumpPressed = false;
            bool dashPressed = false;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
                dashPressed = kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
            }
            if (input.sqrMagnitude > 1f) input.Normalize();

            Vector3 camForward = Vector3.ProjectOnPlane(_camera.forward, Vector3.up).normalized;
            Vector3 camRight = Vector3.ProjectOnPlane(_camera.right, Vector3.up).normalized;
            _moveInput = camForward * input.y + camRight * input.x;
            if (_moveInput.sqrMagnitude > 1f) _moveInput.Normalize();

            if (_grounded) _coyote = 0.12f;
            else _coyote -= dt;
            _jumpBuffer = jumpPressed ? 0.12f : _jumpBuffer - dt;
            if (_jumpBuffer > 0f && _coyote > 0f) Jump();

            _dashTimer -= dt;
            if (dashPressed && _dashTimer <= 0f) Dash(_moveInput);

            if (_invuln > 0f) _invuln -= dt;
            if (Stats.RegenInterval > 0f)
            {
                _regenTimer += dt;
                if (_regenTimer >= Stats.RegenInterval)
                {
                    _regenTimer = 0f;
                    Heal(1);
                }
            }

            Vector3 facing = _moveInput;
            if (facing.sqrMagnitude < 0.01f)
            {
                Enemy nearest = _director.FindNearestEnemy(transform.position, 20f);
                if (nearest != null) facing = nearest.transform.position - transform.position;
            }
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.01f)
                _model.rotation = Quaternion.Slerp(_model.rotation, Quaternion.LookRotation(facing), 14f * dt);

            if (_animator != null)
            {
                Vector3 v = _rb.linearVelocity;
                _animator.SetFloat("Speed", new Vector3(v.x, 0f, v.z).magnitude / Mathf.Max(1f, Stats.MoveSpeed));
                _animator.SetBool("Airborne", !_grounded);
            }

            bool blink = _invuln > 0f && Mathf.Repeat(_invuln, 0.16f) < 0.08f;
            _model.gameObject.SetActive(!blink);

            if (transform.position.y < -25f)
            {
                transform.position = new Vector3(0f, 5f, 0f);
                _rb.linearVelocity = Vector3.zero;
            }
        }

        void FixedUpdate()
        {
            if (_rb == null || _dead || _director == null || !_director.IsSimulating) return;

            float dt = Time.fixedDeltaTime;
            Vector3 v = _rb.linearVelocity;
            Vector3 target = _moveInput * Stats.MoveSpeed;
            Vector3 horizontal = new Vector3(v.x, 0f, v.z);
            float acceleration = _grounded ? 55f : 16f;
            horizontal = Vector3.MoveTowards(horizontal, target, acceleration * dt);
            _rb.linearVelocity = new Vector3(horizontal.x, Mathf.Max(v.y, GravityLimit), horizontal.z);
        }

        void UpdateGrounded()
        {
            Vector3 origin = transform.position + Vector3.up * 0.15f;
            _grounded = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.42f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                         && hit.rigidbody == null;
        }

        void Jump()
        {
            _jumpBuffer = 0f;
            _coyote = 0f;
            _grounded = false;
            Vector3 v = _rb.linearVelocity;
            _rb.linearVelocity = new Vector3(v.x, JumpSpeed, v.z);
            _director.PlayAudio("dash", 0.28f, 0.3f);
        }

        void Dash(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.01f) direction = _model.forward;
            direction.y = 0f;
            direction.Normalize();
            Vector3 v = _rb.linearVelocity;
            _rb.linearVelocity = new Vector3(v.x * 0.2f, Mathf.Max(v.y, 0f), v.z * 0.2f) + direction * 14f;
            _invuln = Mathf.Max(_invuln, 0.35f);
            _dashTimer = Stats.DashCooldown;
            _director.PlayAudio("dash", 0.6f);
            Juice.AddShake(0.08f);
        }

        public void PlayAttack()
        {
            if (_animator != null) _animator.SetTrigger("Attack");
        }

        /// <summary>Overrides velocity, e.g. from a jump pad.</summary>
        public void Launch(Vector3 velocity)
        {
            if (_rb == null) return;
            _rb.linearVelocity = velocity;
            _grounded = false;
            _coyote = 0f;
        }

        public void Damage(int amount, Vector3 source)
        {
            if (_dead || _invuln > 0f || amount <= 0) return;
            int final = Mathf.Max(1, amount - Stats.Armor);
            Hp = Mathf.Max(0, Hp - final);
            _invuln = 1.2f;
            if (_animator != null) _animator.SetTrigger("Hit");

            Vector3 push = transform.position - source;
            push.y = 0f;
            if (push.sqrMagnitude > 0.01f)
                _rb.AddForce(push.normalized * 8f + Vector3.up * 4f, ForceMode.VelocityChange);

            if (Stats.Thorns > 0) _director.ReflectDamage(transform.position, Stats.Thorns * 3f);

            HpChanged?.Invoke(Hp, Stats.MaxHp);
            _director.OnPlayerDamaged(transform.position);
            if (Hp <= 0)
            {
                _dead = true;
                if (_animator != null) _animator.SetBool("Dead", true);
                Died?.Invoke();
            }
        }

        public void Heal(int amount)
        {
            if (_dead || amount <= 0) return;
            int before = Hp;
            Hp = Mathf.Min(Stats.MaxHp, Hp + amount);
            if (Hp != before) HpChanged?.Invoke(Hp, Stats.MaxHp);
        }
    }
}
