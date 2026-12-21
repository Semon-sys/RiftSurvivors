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
        int _attackIndex;
        bool _attackCombo;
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
        float _hopWindow;
        float _hopCharge;
        int _hopChain;

        // ---- procedural model motion (used when the character has no animator)
        Transform _modelVisual;
        Vector3 _modelBaseScale = Vector3.one;
        Vector3 _modelRestPosition;
        Camera _cameraComponent;
        ThirdPersonCamera _thirdPerson;
        float _baseFov = 60f;
        float _baseFovKick = -1f;
        float _bobPhase;
        float _hopStretch;
        float _lean;
        float _slideTilt;
        float _attackTimer;
        float _dustTimer;
        float _lastModelYaw;
        bool _wasGrounded = true;

        const float JumpSpeed = 9.4f;
        const float GravityLimit = -30f;
        const float CoyoteTime = 0.12f;
        const float JumpBufferTime = 0.12f;
        const float GroundAcceleration = 55f;
        const float AirAcceleration = 24f;
        const float AirDrag = 0.75f;
        // Air-control ceiling over MoveSpeed. It must stay >= MaxHopSpeedMultiplier:
        // ChainHop clamps to this cap and AirStep decays anything above it, so a lower
        // value would silently shave the top of the bunnyhop chain. Air strafing shares
        // the same ceiling; the hop chain is what reaches it instantly on a perfect landing.
        const float AirSpeedMultiplier = 2.4f;
        const float MomentumFriction = 8f;
        const float SlideDuration = 0.55f;
        const float SlideCooldown = 0.7f;
        const float SlideBoost = 1.4f;
        const float SlideFriction = 4f;
        const float SlideSlopeAcceleration = 0.75f;
        const float SlopeAcceleration = 0.55f;
        const float HopSpeedGain = 0.12f;
        const float HopMinChainSpeed = 0.35f;
        const float AirTurnRate = 2.6f;
        const float AttackPunchSeconds = 0.32f;

        /// <summary>Seconds after a landing during which a jump counts as a perfect hop.</summary>
        public const float HopWindow = 0.12f;

        /// <summary>
        /// Ceiling of the bunnyhop speed multiplier over the base MoveSpeed. Each perfect
        /// hop adds <c>HopSpeedGain</c> (0.12), so twelve chained hops reach 2.4x. The air
        /// cap shares this value, which keeps the top of the chain reachable and sustainable.
        /// </summary>
        public const float MaxHopSpeedMultiplier = 2.4f;

        /// <summary>Current bunnyhop speed multiplier (1 = no chain, up to <see cref="MaxHopSpeedMultiplier"/>).</summary>
        public float HopSpeedMultiplier => 1f + _hopCharge;

        /// <summary>Perfect hops chained since the last grounded reset.</summary>
        public int HopChain => _hopChain;

        /// <summary>True while a landing still counts as a perfect hop.</summary>
        public bool IsHopWindowActive => _hopWindow > 0f;

        /// <summary>Raised with (chain length, speed multiplier) on every perfect hop.</summary>
        public event Action<int, float> HopChained;

        /// <summary>True when there is a rigged character with a controller driving it.</summary>
        bool HasAnimator => _animator != null && _animator.runtimeAnimatorController != null;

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
            _cameraComponent = director.Camera;
            _thirdPerson = director.Camera.GetComponent<ThirdPersonCamera>();
            _baseFov = _cameraComponent != null ? _cameraComponent.fieldOfView : 60f;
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

            // Prefer the imported custom warrior for the knight; fall back to the KayKit
            // knight (rigged + animator) when the FBX has not been imported.
            if (Character != null && Character.Id == "knight")
                _modelVisual = SpawnWarriorModel(_model, Vector3.zero)?.transform;

            if (_modelVisual == null)
            {
                GameObject knightAsset = Resources.Load<GameObject>("Knight/Knight");
                if (knightAsset != null)
                {
                    GameObject knight = Instantiate(knightAsset, _model, false);
                    knight.transform.localPosition = Vector3.zero;
                    knight.transform.localRotation = Quaternion.identity;
                    knight.transform.localScale = Vector3.one;
                    _modelVisual = knight.transform;
                    _animator = knight.GetComponent<Animator>();
                    if (_animator == null) _animator = knight.AddComponent<Animator>();
                    _animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("KnightAnimator");
                    _animator.applyRootMotion = false;
                }
            }
            if (_modelVisual != null && _animator == null)
            {
                _animator = _modelVisual.GetComponent<Animator>();
                _attackCombo = _animator != null &&
                    System.Array.Exists(_animator.parameters, p => p.name == "AttackIndex");
            }
            if (_modelVisual != null)
            {
                _modelBaseScale = _modelVisual.localScale;
                _modelRestPosition = _modelVisual.localPosition;
                _lastModelYaw = _model.eulerAngles.y;
            }

            HpChanged?.Invoke(Hp, Stats.MaxHp);
        }

        // ------------------------------------------------------ character model

        /// <summary>Resources path of the imported low-poly warrior (FBX + texture set).</summary>
        public const string WarriorResourcePath = "Art/Models/char_warrior_custom";

        /// <summary>Normalized height of the custom warrior in metres.</summary>
        public const float WarriorHeight = 1.8f;

        static Material _warriorBodyMaterial;
        static Material _warriorInkMaterial;

        /// <summary>
        /// Instantiates the custom warrior under <paramref name="parent"/> with its feet on the
        /// parent origin and a normalized height. Assigns URP materials from the exported
        /// BaseColor / Emission textures, attaches the WarriorAnimator, hides the collision proxy
        /// and strips colliders. Returns null when the FBX has not been imported, so callers can
        /// fall back to KayKit.
        /// </summary>
        public static GameObject SpawnWarriorModel(Transform parent, Vector3 localPosition,
            float targetHeight = WarriorHeight)
        {
            GameObject prefab = Resources.Load<GameObject>(WarriorResourcePath);
            if (prefab == null) return null;

            GameObject instance = Instantiate(prefab, parent, false);
            instance.name = "char_warrior_custom";
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) UnityEngine.Object.Destroy(colliders[i]);

            Transform[] children = instance.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++) children[i].gameObject.layer = 2; // Ignore Raycast

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer.gameObject.name.IndexOf("_COL", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    renderer.enabled = false; // collision proxy: never visible
                    continue;
                }
                Material[] materials = renderer.sharedMaterials;
                bool ink = false;
                for (int m = 0; m < materials.Length; m++)
                {
                    if (IsInkMaterial(materials[m]))
                    {
                        materials[m] = WarriorInkMaterial();
                        ink = true;
                    }
                    else
                    {
                        materials[m] = WarriorBodyMaterial();
                    }
                }
                renderer.sharedMaterials = materials;
                if (ink) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Animator animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("WarriorAnimator");
            animator.applyRootMotion = false;

            Bounds bounds = MeasureBounds(instance, out bool hasBounds);
            if (hasBounds && bounds.size.y > 0.001f)
            {
                instance.transform.localScale *= Mathf.Max(0.01f, targetHeight / bounds.size.y);
                bounds = MeasureBounds(instance, out hasBounds);
                if (hasBounds)
                {
                    Vector3 up = Vector3.up;
                    float feet = bounds.min.y - (parent != null ? parent.position.y : 0f);
                    instance.transform.localPosition -= up * feet;
                }
            }
            return instance;
        }

        static Bounds MeasureBounds(GameObject root, out bool hasBounds)
        {
            Bounds bounds = default;
            hasBounds = false;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (!renderer.enabled) continue;
                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
            return bounds;
        }

        static bool IsInkMaterial(Material material)
        {
            return material != null && material.name.IndexOf("Ink", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static Material WarriorBodyMaterial()
        {
            if (_warriorBodyMaterial != null) return _warriorBodyMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            _warriorBodyMaterial = new Material(shader) { name = "WarriorCustom_Body" };

            Texture2D baseColor = Resources.Load<Texture2D>("Art/Models/char_warrior_custom_basecolor");
            Texture2D emission = Resources.Load<Texture2D>("Art/Models/char_warrior_custom_emission");
            if (baseColor != null)
            {
                baseColor.filterMode = FilterMode.Point;
                _warriorBodyMaterial.mainTexture = baseColor;
                if (_warriorBodyMaterial.HasProperty("_BaseMap"))
                    _warriorBodyMaterial.SetTexture("_BaseMap", baseColor);
            }
            _warriorBodyMaterial.color = Color.white;
            if (_warriorBodyMaterial.HasProperty("_BaseColor"))
                _warriorBodyMaterial.SetColor("_BaseColor", Color.white);
            if (_warriorBodyMaterial.HasProperty("_Smoothness"))
                _warriorBodyMaterial.SetFloat("_Smoothness", 0.14f);

            if (emission != null)
            {
                emission.filterMode = FilterMode.Point;
                _warriorBodyMaterial.EnableKeyword("_EMISSION");
                if (_warriorBodyMaterial.HasProperty("_EmissionMap"))
                    _warriorBodyMaterial.SetTexture("_EmissionMap", emission);
                if (_warriorBodyMaterial.HasProperty("_EmissionColor"))
                    _warriorBodyMaterial.SetColor("_EmissionColor", Color.white * 1.1f);
            }
            return _warriorBodyMaterial;
        }

        static Material WarriorInkMaterial()
        {
            if (_warriorInkMaterial != null) return _warriorInkMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            _warriorInkMaterial = new Material(shader) { name = "WarriorCustom_Ink" };
            Color ink = new Color(0.012f, 0.014f, 0.024f);
            _warriorInkMaterial.color = ink;
            if (_warriorInkMaterial.HasProperty("_BaseColor"))
                _warriorInkMaterial.SetColor("_BaseColor", ink);
            return _warriorInkMaterial;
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

        /// <summary>
        /// Replaces the item inventory with a crafted id list (ForgeRunner output: components
        /// consumed, result appended) and recomputes the sheet once.
        /// </summary>
        public void ReplaceItems(IReadOnlyList<string> itemIds)
        {
            Items.Clear();
            if (itemIds != null)
            {
                for (int i = 0; i < itemIds.Count; i++)
                {
                    ItemDefinition item = ItemDatabase.Get(itemIds[i]);
                    if (item != null) Items.Add(item);
                }
            }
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

            // Squash-and-stretch + foot dust on the airborne transitions.
            if (_grounded && !_wasGrounded)
            {
                _hopStretch = -1f;
                _hopWindow = HopWindow;
                SpawnDust(transform.position, 8, 0.30f);
            }
            else if (!_grounded && _wasGrounded)
            {
                _hopStretch = 1f;
            }
            _wasGrounded = _grounded;

            // The perfect-hop window only lasts a moment after touchdown; missing it
            // drops the whole chain back to the base speed.
            if (_hopWindow > 0f)
            {
                _hopWindow -= dt;
                if (_hopWindow <= 0f) ResetHopChain();
            }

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
            UpdateFovRush(dt);

            if (HasAnimator)
            {
                Vector3 v = _rb.linearVelocity;
                _animator.SetFloat("Speed", new Vector3(v.x, 0f, v.z).magnitude / Mathf.Max(1f, Stats.MoveSpeed));
                _animator.SetBool("Airborne", !_grounded);
            }
            else
            {
                AnimateModel(dt);
            }

            bool blink = _invuln > 0f && Mathf.Repeat(_invuln, 0.16f) < 0.08f;
            _model.gameObject.SetActive(!blink);

            if (transform.position.y < -25f)
            {
                transform.position = new Vector3(0f, 5f, 0f);
                _rb.linearVelocity = Vector3.zero;
            }
        }

        // --------------------------------------------------- procedural motion

        /// <summary>
        /// Stand-in for a character animator: walk-hop bob, lean into turns, crouch-slide tilt,
        /// jump stretch / land squash and an attack swing punch, all on the model transform.
        /// Only runs when the loaded prefab has no animator (the custom warrior FBX is static).
        /// </summary>
        void AnimateModel(float dt)
        {
            if (_modelVisual == null || Stats == null) return;

            float moveT = Mathf.Clamp01(CurrentSpeed / Mathf.Max(1f, Stats.MoveSpeed));
            bool sliding = _slideTimer > 0f;
            bool walking = _grounded && !sliding && moveT > 0.03f;

            _bobPhase += dt * (walking ? 7f + CurrentSpeed * 1.3f : 2f);
            float bobAmplitude = walking ? Mathf.Lerp(0.04f, 0.11f, moveT) : 0f;
            float bob = Mathf.Abs(Mathf.Sin(_bobPhase)) * bobAmplitude;

            float yaw = _model.eulerAngles.y;
            float yawDelta = Mathf.DeltaAngle(_lastModelYaw, yaw);
            _lastModelYaw = yaw;
            float turnRate = dt > 0.0001f ? yawDelta / dt : 0f;
            float leanTarget = Mathf.Clamp(-turnRate * 0.018f, -14f, 14f) * Mathf.Lerp(0.35f, 1f, moveT);
            _lean = Mathf.Lerp(_lean, leanTarget, 1f - Mathf.Exp(-10f * dt));

            _slideTilt = Mathf.MoveTowards(_slideTilt, sliding ? 30f : 0f, 190f * dt);
            _hopStretch = Mathf.MoveTowards(_hopStretch, 0f, 7f * dt);

            float verticalSpeed = _rb != null ? _rb.linearVelocity.y : 0f;
            float airStretch = _grounded ? 0f : Mathf.Clamp(verticalSpeed * 0.014f, -0.12f, 0.16f);
            float stretchY = 1f + airStretch + _hopStretch * 0.10f;
            float stretchXz = 1f - airStretch * 0.55f - _hopStretch * 0.05f;

            float attack = 0f;
            if (_attackTimer > 0f)
            {
                _attackTimer = Mathf.Max(0f, _attackTimer - dt);
                attack = Mathf.Sin((1f - _attackTimer / AttackPunchSeconds) * Mathf.PI);
            }

            float crouch = sliding ? -0.30f : 0f;
            Vector3 position = _modelRestPosition + new Vector3(0f, bob + crouch, 0f);
            Quaternion rotation = Quaternion.Euler(
                _slideTilt - attack * 22f,
                0f,
                _lean + Mathf.Sin(_bobPhase) * 2f * (walking ? 1f : 0f));
            Vector3 scale = new Vector3(
                _modelBaseScale.x * stretchXz * (1f + attack * 0.12f),
                _modelBaseScale.y * stretchY,
                _modelBaseScale.z * stretchXz * (1f + attack * 0.12f));

            float blend = 1f - Mathf.Exp(-16f * dt);
            _modelVisual.localPosition = Vector3.Lerp(_modelVisual.localPosition, position, blend);
            _modelVisual.localRotation = Quaternion.Slerp(_modelVisual.localRotation, rotation, blend);
            _modelVisual.localScale = Vector3.Lerp(_modelVisual.localScale, scale, blend);

            if (sliding)
            {
                _dustTimer -= dt;
                if (_dustTimer <= 0f)
                {
                    _dustTimer = 0.07f;
                    SpawnDust(transform.position, 2, 0.22f);
                }
            }
        }

        /// <summary>FOV rush above 1.25x base speed. ThirdPersonCamera owns the FOV lerp, so the
        /// rush widens its kick instead of fighting it; without that camera the FOV is nudged here.</summary>
        void UpdateFovRush(float dt)
        {
            if (Stats == null) return;
            float ratio = CurrentSpeed / Mathf.Max(1f, Stats.MoveSpeed);
            float rush = ratio > 1.25f ? Mathf.Clamp01((ratio - 1.25f) / 0.35f) : 0f;

            if (_thirdPerson != null)
            {
                if (_baseFovKick < 0f) _baseFovKick = _thirdPerson.FovKick;
                _thirdPerson.FovKick = _baseFovKick + rush * 6f;
                return;
            }
            if (_cameraComponent == null) return;
            float target = _baseFov + rush * 8f;
            _cameraComponent.fieldOfView =
                Mathf.Lerp(_cameraComponent.fieldOfView, target, 1f - Mathf.Exp(-6f * dt));
        }

        /// <summary>Small ground-aligned quads that drift, expand and vanish.</summary>
        void SpawnDust(Vector3 position, int count, float size)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3(
                    UnityEngine.Random.Range(-0.28f, 0.28f), 0.06f,
                    UnityEngine.Random.Range(-0.28f, 0.28f));
                GameObject puff = PrimitiveFactory.Quad(position + offset, Vector3.one * size,
                    new Color(0.82f, 0.78f, 0.66f), 0f, transform.parent);
                puff.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
                puff.AddComponent<DustPuff>().Init(
                    new Vector3(
                        UnityEngine.Random.Range(-0.7f, 0.7f),
                        UnityEngine.Random.Range(0.15f, 0.5f),
                        UnityEngine.Random.Range(-0.7f, 0.7f)),
                    size);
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

        /// <summary>Normal ground acceleration, momentum-friendly during the hop window.</summary>
        void GroundStep(float dt, ref Vector3 horizontal)
        {
            float speed = horizontal.magnitude;

            // Right after landing there is no friction: steering is free and the
            // bunnyhop multiplier is the speed floor, so a perfect hop keeps its speed.
            if (_hopWindow > 0f)
            {
                if (_moveInput.sqrMagnitude > 0.01f)
                {
                    Vector3 dir = speed > 0.01f ? horizontal / speed : _moveInput.normalized;
                    dir = Vector3.Slerp(dir, _moveInput.normalized, 6f * dt).normalized;
                    float floor = Mathf.Max(speed, Stats.MoveSpeed * HopSpeedMultiplier);
                    horizontal = dir * Mathf.MoveTowards(speed, floor, GroundAcceleration * dt);
                }
                horizontal += DownhillPull(dt, SlopeAcceleration);
                return;
            }

            if (speed > Stats.MoveSpeed)
            {
                Vector3 dir = horizontal / speed;
                if (_moveInput.sqrMagnitude > 0.01f)
                    dir = Vector3.Slerp(dir, _moveInput.normalized, 8f * dt).normalized;
                speed = Mathf.MoveTowards(speed, Stats.MoveSpeed, MomentumFriction * dt);
                horizontal = dir * speed;
            }
            else
            {
                Vector3 target = _moveInput * Stats.MoveSpeed;
                horizontal = Vector3.MoveTowards(horizontal, target, GroundAcceleration * dt);
            }

            horizontal += DownhillPull(dt, SlopeAcceleration);
        }

        /// <summary>
        /// Quake-style air control: steering turns momentum, building speed up to the
        /// 2.4x MoveSpeed air cap that is shared with the bunnyhop ceiling.
        /// </summary>
        void AirStep(float dt, ref Vector3 horizontal, float maxAirSpeed)
        {
            bool wasOverCap = horizontal.magnitude > maxAirSpeed;
            float speed = horizontal.magnitude;

            if (_moveInput.sqrMagnitude > 0.01f)
            {
                Vector3 wish = _moveInput.normalized;

                // Air-strafe: rotate the existing momentum toward the input without
                // losing speed, then accelerate along the wish direction.
                if (speed > 0.5f)
                {
                    Vector3 dir = horizontal / speed;
                    dir = Vector3.RotateTowards(dir, wish, AirTurnRate * dt, 0f);
                    horizontal = dir * speed;
                }

                float projected = Vector3.Dot(horizontal, wish);
                float add = maxAirSpeed - projected;
                if (add > 0f)
                    horizontal += wish * Mathf.Min(AirAcceleration * dt, add);
            }
            else
            {
                // No steering: keep the momentum, just a hint of drag.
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
            horizontal += DownhillPull(dt, SlideSlopeAcceleration);

            float speed = horizontal.magnitude;
            Vector3 dir = speed > 0.01f ? horizontal / speed : _slideDirection;
            if (_moveInput.sqrMagnitude > 0.01f)
                dir = Vector3.Slerp(dir, _moveInput.normalized, 3f * dt).normalized;

            speed = Mathf.MoveTowards(speed, 0f, SlideFriction * dt);
            horizontal = dir * speed;
        }

        /// <summary>Gravity along the ground plane, scaled by steepness: ramps and drop-offs pull you downhill.</summary>
        Vector3 DownhillPull(float dt, float strength)
        {
            if (_rb == null) return Vector3.zero;
            Vector3 position = _rb.position;
            Vector3 normal = TerrainField.SampleNormal(position.x, position.z);
            float steepness = Mathf.Clamp01(1f - normal.y);
            if (steepness <= 0.02f) return Vector3.zero;
            Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal);
            return downhill * (Physics.gravity.magnitude * strength * steepness * dt);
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
            SpawnDust(transform.position, 6, 0.26f);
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
            Vector3 horizontal = new Vector3(v.x, 0f, v.z);

            // A jump inside the landing window is a perfect hop: the momentum is kept
            // and the chain multiplier climbs one notch (up to the cap).
            if (_hopWindow > 0f && horizontal.magnitude > Stats.MoveSpeed * HopMinChainSpeed)
                horizontal = ChainHop(horizontal);
            else
                ResetHopChain();
            _hopWindow = 0f;

            _rb.linearVelocity = new Vector3(horizontal.x, JumpSpeed, horizontal.z);
            _director.PlayAudio("dash", 0.28f, 0.3f);
            SpawnDust(transform.position, 5, 0.22f);
        }

        /// <summary>
        /// Perfect-hop reward: keeps momentum and raises the speed multiplier one notch.
        /// The result is capped by the air ceiling, which now equals the hop ceiling so the
        /// top of the chain is not shaved off.
        /// </summary>
        Vector3 ChainHop(Vector3 horizontal)
        {
            _hopChain++;
            _hopCharge = Mathf.Min(MaxHopSpeedMultiplier - 1f, _hopCharge + HopSpeedGain);

            float speed = horizontal.magnitude;
            Vector3 direction = speed > 0.01f ? horizontal / speed
                : _moveInput.sqrMagnitude > 0.01f ? _moveInput.normalized
                : _model.forward;
            float target = Stats.MoveSpeed * HopSpeedMultiplier;
            float capped = Mathf.Min(Mathf.Max(speed, target), Stats.MoveSpeed * AirSpeedMultiplier);
            horizontal = direction * capped;

            HopChained?.Invoke(_hopChain, HopSpeedMultiplier);
            return horizontal;
        }

        void ResetHopChain()
        {
            _hopCharge = 0f;
            _hopChain = 0;
        }

        void AirJump()
        {
            _jumpBuffer = 0f;
            _airJumpsUsed++;
            Vector3 v = _rb.linearVelocity;
            _rb.linearVelocity = new Vector3(v.x, JumpSpeed, v.z);
            _director.PlayAudio("dash", 0.22f, 0.35f);
            SpawnDust(transform.position, 4, 0.2f);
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
            _attackTimer = AttackPunchSeconds;
            if (!HasAnimator) return;
            if (_attackCombo)
            {
                _attackIndex = 1 - _attackIndex;
                _animator.SetInteger("AttackIndex", _attackIndex);
            }
            _animator.SetTrigger("Attack");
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
            if (HasAnimator) _animator.SetTrigger("Hit");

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
                if (HasAnimator) _animator.SetBool("Dead", true);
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

    /// <summary>Tiny one-shot dust quad: drifts, expands and disappears.</summary>
    internal sealed class DustPuff : MonoBehaviour
    {
        const float Lifetime = 0.42f;

        Vector3 _drift;
        Vector3 _baseScale;
        float _age;

        public void Init(Vector3 drift, float size)
        {
            _drift = drift;
            _baseScale = Vector3.one * size;
        }

        void Update()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / Lifetime);
            transform.position += _drift * Time.deltaTime;
            transform.localScale = _baseScale * Mathf.Sin(t * Mathf.PI) * (1f + t * 1.8f);
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
