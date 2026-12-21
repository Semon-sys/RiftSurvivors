using System;
using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using RiftSurvivors.Systems;
using RiftSurvivors.Visuals;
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
        public float InvulnerableRemaining => _invuln;
        public bool IsGrounded => _grounded;
        public Transform Model => _model;

        /// <summary>Horizontal speed (m/s), updated every frame. Read by the camera's FOV kick.</summary>
        public float CurrentSpeed { get; private set; }

        /// <summary>Extra jumps allowed while airborne. Items can raise this later.</summary>
        public int ExtraAirJumps;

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
        int _airJumpsUsed;
        float _slideTimer;
        float _slideCooldown;
        Vector3 _slideDirection;

        const float JumpSpeed = 9.4f;
        const float GravityLimit = -30f;
        const float CoyoteTime = 0.12f;
        const float JumpBufferTime = 0.12f;
        const float GroundAcceleration = 55f;
        const float AirAcceleration = 24f;
        const float AirDrag = 0.75f;
        const float AirSpeedMultiplier = 1.6f;
        const float MomentumFriction = 8f;
        const float SlideDuration = 0.55f;
        const float SlideCooldown = 0.7f;
        const float SlideBoost = 1.4f;
        const float SlideFriction = 4f;
        const float SlideSlopeAcceleration = 0.5f;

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
            bool slidePressed = false;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
                dashPressed = kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
                slidePressed = kb.leftCtrlKey.wasPressedThisFrame;
            }
            if (input.sqrMagnitude > 1f) input.Normalize();

            Vector3 camForward = Vector3.ProjectOnPlane(_camera.forward, Vector3.up).normalized;
            Vector3 camRight = Vector3.ProjectOnPlane(_camera.right, Vector3.up).normalized;
            _moveInput = camForward * input.y + camRight * input.x;
            if (_moveInput.sqrMagnitude > 1f) _moveInput.Normalize();

            if (_grounded)
            {
                _coyote = CoyoteTime;
                _airJumpsUsed = 0;
            }
            else _coyote -= dt;

            _jumpBuffer = jumpPressed ? JumpBufferTime : _jumpBuffer - dt;
            if (_jumpBuffer > 0f)
            {
                if (_coyote > 0f) Jump();
                else if (_airJumpsUsed < ExtraAirJumps) AirJump();
            }

            if (slidePressed && _grounded && _slideTimer <= 0f && _slideCooldown <= 0f) StartSlide();
            _slideTimer = Mathf.Max(0f, _slideTimer - dt);
            _slideCooldown = Mathf.Max(0f, _slideCooldown - dt);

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

            if (_rb != null)
            {
                Vector3 velocity = _rb.linearVelocity;
                CurrentSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            }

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
            Vector3 horizontal = new Vector3(v.x, 0f, v.z);
            float maxAirSpeed = Stats.MoveSpeed * AirSpeedMultiplier;

            if (_grounded)
            {
                if (_slideTimer > 0f) SlideStep(dt, ref horizontal);
                else GroundStep(dt, ref horizontal);
            }
            else
            {
                AirStep(dt, ref horizontal, maxAirSpeed);
            }

            _rb.linearVelocity = new Vector3(horizontal.x, Mathf.Max(v.y, GravityLimit), horizontal.z);
        }

        /// <summary>Normal ground acceleration, but excess momentum bleeds off instead of snapping.</summary>
        void GroundStep(float dt, ref Vector3 horizontal)
        {
            float speed = horizontal.magnitude;
            if (speed > Stats.MoveSpeed)
            {
                Vector3 dir = horizontal / speed;
                if (_moveInput.sqrMagnitude > 0.01f)
                    dir = Vector3.Slerp(dir, _moveInput.normalized, 8f * dt).normalized;
                speed = Mathf.MoveTowards(speed, Stats.MoveSpeed, MomentumFriction * dt);
                horizontal = dir * speed;
                return;
            }

            Vector3 target = _moveInput * Stats.MoveSpeed;
            horizontal = Vector3.MoveTowards(horizontal, target, GroundAcceleration * dt);
        }

        /// <summary>Quake-style air control: steering builds speed up to 1.6x MoveSpeed.</summary>
        void AirStep(float dt, ref Vector3 horizontal, float maxAirSpeed)
        {
            bool wasOverCap = horizontal.magnitude > maxAirSpeed;

            if (_moveInput.sqrMagnitude > 0.01f)
            {
                Vector3 wish = _moveInput.normalized;
                float projected = Vector3.Dot(horizontal, wish);
                float add = maxAirSpeed - projected;
                if (add > 0f)
                    horizontal += wish * Mathf.Min(AirAcceleration * dt, add);
            }
            else
            {
                // No steering: keep the momentum, just a hint of drag.
                float speed = horizontal.magnitude;
                if (speed > 0f) horizontal *= Mathf.Max(0f, speed - AirDrag * dt) / speed;
            }

            float magnitude = horizontal.magnitude;
            if (wasOverCap && magnitude > maxAirSpeed)
                horizontal = horizontal.normalized * Mathf.MoveTowards(magnitude, maxAirSpeed, MomentumFriction * dt);
            else
                horizontal = Vector3.ClampMagnitude(horizontal, maxAirSpeed);
        }

        /// <summary>Low-friction slide with slope gravity; momentum survives when it ends.</summary>
        void SlideStep(float dt, ref Vector3 horizontal)
        {
            Vector3 position = _rb.position;
            Vector3 normal = TerrainField.SampleNormal(position.x, position.z);
            Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal);
            horizontal += downhill * (Physics.gravity.magnitude * SlideSlopeAcceleration * dt);

            float speed = horizontal.magnitude;
            Vector3 dir = speed > 0.01f ? horizontal / speed : _slideDirection;
            if (_moveInput.sqrMagnitude > 0.01f)
                dir = Vector3.Slerp(dir, _moveInput.normalized, 3f * dt).normalized;

            speed = Mathf.MoveTowards(speed, 0f, SlideFriction * dt);
            horizontal = dir * speed;
        }

        void StartSlide()
        {
            if (_rb == null) return;
            Vector3 v = _rb.linearVelocity;
            Vector3 horizontal = new Vector3(v.x, 0f, v.z);
            if (horizontal.magnitude < 0.5f) return; // must be moving

            _slideDirection = _moveInput.sqrMagnitude > 0.01f ? _moveInput.normalized : horizontal.normalized;
            _slideTimer = SlideDuration;
            _slideCooldown = SlideDuration + SlideCooldown;

            Vector3 boosted = horizontal * SlideBoost;
            _rb.linearVelocity = new Vector3(boosted.x, v.y, boosted.z);
            _director.PlayAudio("dash", 0.35f, 0.18f);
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
            _slideTimer = 0f; // end the slide but keep its horizontal momentum
            Vector3 v = _rb.linearVelocity;
            _rb.linearVelocity = new Vector3(v.x, JumpSpeed, v.z);
            _director.PlayAudio("dash", 0.28f, 0.3f);
        }

        void AirJump()
        {
            _jumpBuffer = 0f;
            _airJumpsUsed++;
            Vector3 v = _rb.linearVelocity;
            _rb.linearVelocity = new Vector3(v.x, JumpSpeed, v.z);
            _director.PlayAudio("dash", 0.22f, 0.35f);
        }

        void Dash(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.01f) direction = _model.forward;
            direction.y = 0f;
            direction.Normalize();
            _slideTimer = 0f;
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

        /// <summary>Extends the invulnerability window, e.g. from a summoner spell shield.</summary>
        public void SetInvulnerable(float seconds)
        {
            _invuln = Mathf.Max(_invuln, seconds);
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
