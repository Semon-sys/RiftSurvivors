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

        /// <summary>Effective walk speed (MoveSpeed with every stat layer applied). Read-only contract for UI/camera.</summary>
        public float WalkSpeed => Stats != null ? Stats.MoveSpeed : 0f;

        /// <summary>Clean hops chained since the last grounded reset. Read-only contract for UI.</summary>
        public int BhopChainCount => _hopChain;

        /// <summary>True while a crouch-slide is driving movement.</summary>
        public bool IsSliding => _slideTimer > 0f;

        /// <summary>Signed vertical speed of the player body (m/s).</summary>
        public float VerticalSpeed => _rb != null ? _rb.linearVelocity.y : 0f;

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
        float _airCap = MaxHopSpeedMultiplier;
        float _groundLock;
        bool _risingFromJump;

        // ---- procedural model motion (used when the character has no animator)
        Transform _modelVisual;
        Vector3 _modelBaseScale = Vector3.one;
        Vector3 _modelRestPosition;
        Camera _cameraComponent;
        ThirdPersonCamera _thirdPerson;
        float _baseFov = 60f;
        float _bobPhase;
        float _hopStretch;
        float _lean;
        float _slideTilt;
        float _attackTimer;
        float _dustTimer;
        float _lastModelYaw;
        bool _wasGrounded = true;
        float _fallPeak;

        // ------------------------------------------------------- locomotion tuning

        /// <summary>
        /// Launch speed of a jump. With <see cref="Gravity"/> at -24 this is a
        /// 2.30 unit apex - enough to cleanly hop a single 2.0 unit terrace tier.
        /// </summary>
        const float JumpSpeed = 10.5f;
        const float GravityLimit = -30f;

        /// <summary>
        /// Hard ceiling on the upward speed the body can ever carry. Every legitimate
        /// source stays below it (jump 9.4, jump pad 15), so it only ever clips a
        /// collision-solver blow-up - the classic "one jump flings me across the map".
        /// </summary>
        public const float MaxUpSpeed = 20f;

        /// <summary>
        /// Vertical acceleration applied by the controller itself: the player rigidbody's
        /// built-in gravity is off so jump height is deterministic. At <see cref="JumpSpeed"/>
        /// (10.5) this gives a 2.30 unit jump with a 0.875 s air time.
        /// </summary>
        public const float Gravity = -24f;

        /// <summary>Steepest slope (degrees) the body still treats as walkable ground.</summary>
        public const float SlopeLimit = 50f;

        /// <summary>Highest ledge the controller eases over without a jump.</summary>
        public const float StepUpHeight = 0.45f;

        const float StepUpProbeDistance = 0.55f;
        const float StepUpSpeed = 9f;

        /// <summary>Seconds after leaving a ledge during which a jump still counts as grounded.</summary>
        public const float CoyoteTime = 0.12f;

        /// <summary>Seconds a jump press is remembered before landing.</summary>
        public const float JumpBufferTime = 0.14f;

        /// <summary>Seconds after landing during which a jump skips ground friction.</summary>
        public const float HopGraceWindow = 0.13f;

        const float GroundAcceleration = 55f;
        const float GroundFriction = 7f;
        const float StopSpeed = 1.5f;

        /// <summary>
        /// CS air-accelerate wish speed: Source caps the wish speed in the air, it is not
        /// the run speed. Steering only adds speed to the component not already moving
        /// this way, which is what makes strafe-jumping work.
        /// </summary>
        public const float AirWishSpeed = 1.25f;

        /// <summary>CS air-accelerate factor, deliberately small: turning adds no free speed.</summary>
        public const float AirAcceleration = 2f;

        const float SlideDuration = 0.55f;
        const float SlideMaxHold = 1.4f;
        const float SlideCooldown = 0.7f;
        const float SlideBoost = 1.4f;
        const float SlideFriction = 4f;
        const float SlideSlopeAcceleration = 0.75f;
        const float SlopeAcceleration = 0.55f;

        /// <summary>Momentum granted by each clean chained hop from hop #2 onward (5%).</summary>
        public const float HopSpeedGain = 0.05f;

        const float HopMinChainSpeed = 0.35f;
        const float AttackPunchSeconds = 0.32f;
        const float JumpGroundLock = 0.1f;
        const float DownhillThreshold = 0.02f;

        /// <summary>Legacy name for <see cref="HopGraceWindow"/>.</summary>
        public const float HopWindow = HopGraceWindow;

        /// <summary>1.0x MoveSpeed: a normal jump keeps exactly the walk speed.</summary>
        public const float WalkSpeedReference = 1f;

        /// <summary>
        /// Flat-ground hop ceiling over MoveSpeed. Horizontal speed is clamped to
        /// MoveSpeed * this every fixed step, so chaining or sliding can never exceed it.
        /// </summary>
        public const float MaxHopSpeedMultiplier = 2.2f;

        /// <summary>Hop ceiling while chaining off a downhill slide.</summary>
        public const float MaxSlideHopMultiplier = 2.4f;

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
            _rb.useGravity = false; // FixedUpdate integrates Gravity itself

            // Momentum juice: pooled speed streaks kick in above 1.6x walk speed.
            SpeedLinesFx.Attach(_rb, this);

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
            _groundLock = Mathf.Max(0f, _groundLock - dt);
            UpdateGrounded();
            // The 2.4x allowance is hop-scoped: back on the ground it is 2.2x again
            // until a jump that chains off a downhill slide raises it.
            if (_grounded) _airCap = MaxHopSpeedMultiplier;

            // Squash-and-stretch + foot dust on the airborne transitions.
            if (_grounded && !_wasGrounded)
            {
                _hopStretch = -1f;
                _hopWindow = HopGraceWindow;
                SpawnDust(transform.position, 8, 0.30f);
                // Impact shake scaled by how fast we were actually falling.
                float impact = Mathf.Clamp01((-_fallPeak - 6f) / 14f);
                if (impact > 0f) Juice.AddShake(impact * 0.14f);
                _fallPeak = 0f;
            }
            else if (!_grounded && _wasGrounded)
            {
                _hopStretch = 1f;
                _fallPeak = 0f;
            }
            if (!_grounded && _rb != null) _fallPeak = Mathf.Min(_fallPeak, _rb.linearVelocity.y);
            _wasGrounded = _grounded;

            Keyboard kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            bool jumpPressed = false;
            bool dashPressed = false;
            bool slidePressed = false;
            bool slideHeld = false;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
                dashPressed = kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
                slidePressed = kb.leftCtrlKey.wasPressedThisFrame;
                slideHeld = kb.leftCtrlKey.isPressed;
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
            if (_slideTimer > 0f)
            {
                // Hold Ctrl to keep the crouch-slide alive (it tops out at SlideMaxHold);
                // releasing lets momentum carry while the slide ends quickly.
                if (slideHeld && _grounded)
                    _slideTimer = Mathf.Min(_slideTimer + dt, SlideMaxHold);
                else
                    _slideTimer = Mathf.Max(0f, _slideTimer - dt * 3f);
            }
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

            // Safety net: never teleport the player across the map. If the body ever
            // slips under the terrain, lift it back onto the surface at the same XZ.
            Vector3 bodyPosition = transform.position;
            float floorHeight = TerrainField.SampleHeight(bodyPosition.x, bodyPosition.z);
            if (bodyPosition.y < floorHeight - 3f || bodyPosition.y < -25f)
            {
                transform.position = new Vector3(bodyPosition.x, floorHeight + 0.8f, bodyPosition.z);
                _rb.linearVelocity = Vector3.zero;
                _hopWindow = 0f;
                ResetHopChain();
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

        /// <summary>FOV rush above 1.25x base speed. ThirdPersonCamera gates and lerps its own
        /// rush from <see cref="CurrentSpeed"/>, so it is left alone here; without that camera
        /// the FOV is nudged directly.</summary>
        void UpdateFovRush(float dt)
        {
            if (Stats == null) return;
            float ratio = CurrentSpeed / Mathf.Max(1f, Stats.MoveSpeed);
            float rush = ratio > 1.25f ? Mathf.Clamp01((ratio - 1.25f) / 0.35f) : 0f;

            if (_thirdPerson != null) return;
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
            if (_rb == null || _director == null || !_director.IsSimulating) return;

            float dt = Time.fixedDeltaTime;
            Vector3 v = _rb.linearVelocity;

            // Vertical motion is integrated here so jump height does not depend on the
            // project gravity (the rigidbody's built-in gravity is off, see Init).
            // The upper clamp only ever catches a collision-solver blow-up: every
            // legitimate launch (jump 9.4, pad 15) is below MaxUpSpeed.
            float vertical = Mathf.Clamp(v.y + Gravity * dt, GravityLimit, MaxUpSpeed);

            if (_dead)
            {
                _rb.linearVelocity = new Vector3(v.x, vertical, v.z);
                return;
            }

            Vector3 horizontal = new Vector3(v.x, 0f, v.z);

            // The landing grace window runs on the fixed clock: it is exactly the span
            // in which a jump skips ground friction.
            if (_hopWindow > 0f)
            {
                _hopWindow -= dt;
                if (_hopWindow <= 0f) ResetHopChain();
            }

            if (_grounded)
            {
                if (_slideTimer > 0f) SlideStep(dt, ref horizontal);
                else
                {
                    GroundStep(dt, ref horizontal);
                    TryStepUp(dt);
                }
            }
            else
            {
                AirStep(dt, ref horizontal);
            }

            // Strict per-step ceiling: no formula above can leave the allowed range.
            horizontal = Vector3.ClampMagnitude(horizontal, MaxAllowedSpeed());

            _rb.linearVelocity = new Vector3(horizontal.x, vertical, horizontal.z);
        }

        /// <summary>Speed ceiling for the current state: 2.2x flat, 2.4x only downhill or in a hop chained off a downhill slide.</summary>
        float MaxAllowedSpeed()
        {
            float multiplier = _grounded
                ? (IsDownhill() ? MaxSlideHopMultiplier : MaxHopSpeedMultiplier)
                : _airCap;
            return Stats.MoveSpeed * multiplier;
        }

        /// <summary>True when the terrain under the player is steeper than a gentle ramp.</summary>
        bool IsDownhill()
        {
            if (_rb == null) return false;
            Vector3 position = _rb.position;
            Vector3 normal = TerrainField.SampleNormal(position.x, position.z);
            return 1f - normal.y > DownhillThreshold;
        }

        /// <summary>Ground friction (7.0) plus Quake-style acceleration toward 1.0x walk.</summary>
        void GroundStep(float dt, ref Vector3 horizontal)
        {
            float speed = horizontal.magnitude;

            // Inside the landing grace window a jump is still possible, so friction is
            // skipped: this is what lets a clean hop keep its momentum.
            if (_hopWindow <= 0f && speed > 0.01f)
            {
                float control = Mathf.Max(speed, StopSpeed);
                float newSpeed = Mathf.Max(0f, speed - control * GroundFriction * dt);
                horizontal *= newSpeed / speed;
            }

            // Ground accelerate: add speed only up to the walk wish speed along the input.
            float inputMagnitude = _moveInput.magnitude;
            if (inputMagnitude > 0.01f)
            {
                Vector3 wishDir = _moveInput / inputMagnitude;
                float wishSpeed = inputMagnitude * Stats.MoveSpeed;
                float currentProj = Vector3.Dot(horizontal, wishDir);
                float addSpeed = wishSpeed - currentProj;
                if (addSpeed > 0f)
                    horizontal += wishDir * Mathf.Min(GroundAcceleration * dt, addSpeed);
            }

            horizontal += DownhillPull(dt, SlopeAcceleration);
        }

        /// <summary>
        /// Exact CS/Source air-accelerate. There is no speed-preserving turn: steering can
        /// only add speed along the wish direction, and only while the projection on that
        /// direction is below <see cref="AirWishSpeed"/>, so a turn never creates energy.
        /// The accel term is scaled by the full move speed, as in Source (the wish speed is
        /// capped for the shortfall test but not for the acceleration).
        /// </summary>
        void AirStep(float dt, ref Vector3 horizontal)
        {
            if (_moveInput.sqrMagnitude > 0.01f && Stats != null)
                horizontal = AirAccelerate(horizontal, _moveInput, dt, AirAcceleration, AirWishSpeed, Stats.MoveSpeed);
        }

        /// <summary>
        /// One air-accelerate step with the accel term scaled by the wish speed itself.
        /// Kept for callers and tests that pin the CS properties without a player.
        /// </summary>
        public static Vector3 AirAccelerate(Vector3 horizontal, Vector3 wishDirection,
            float dt, float acceleration, float wishSpeed)
        {
            return AirAccelerate(horizontal, wishDirection, dt, acceleration, wishSpeed, wishSpeed);
        }

        /// <summary>
        /// One air-accelerate step, pure so tests can pin its properties: the added speed
        /// is capped by the wish-speed shortfall along the wish direction, so pressing W
        /// at walk speed adds nothing and no turn can multiply the momentum. The
        /// acceleration itself is scaled by <paramref name="moveSpeed"/> (Source's
        /// PM_AirAccelerate uses the uncapped wish speed there).
        /// </summary>
        public static Vector3 AirAccelerate(Vector3 horizontal, Vector3 wishDirection,
            float dt, float acceleration, float wishSpeed, float moveSpeed)
        {
            if (wishDirection.sqrMagnitude <= 0.0001f) return horizontal;
            wishDirection.Normalize();
            float currentProjection = Vector3.Dot(horizontal, wishDirection);
            float addSpeed = wishSpeed - currentProjection;
            if (addSpeed <= 0f) return horizontal;
            float accelSpeed = Mathf.Min(acceleration * dt * moveSpeed, addSpeed);
            return horizontal + wishDirection * accelSpeed;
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

            // The boost is still bounded by the same ceiling as every other step, so a
            // slide started at the top of a terrace cannot stack past 2.2x / 2.4x.
            Vector3 boosted = Vector3.ClampMagnitude(horizontal * SlideBoost, MaxAllowedSpeed());
            _rb.linearVelocity = new Vector3(boosted.x, v.y, boosted.z);
            _director.PlayAudio("dash", 0.35f, 0.18f);
            SpawnDust(transform.position, 6, 0.26f);
        }

        void UpdateGrounded()
        {
            // Just after a jump the capsule is still close to the floor: don't re-ground
            // and re-arm the hop window while ascending.
            if (_groundLock > 0f)
            {
                _grounded = false;
                return;
            }
            // Still climbing from a jump: re-grounding here would re-arm coyote and the
            // hop window mid-air, which is how a buffered jump chains off thin air.
            if (_risingFromJump)
            {
                if (_rb != null && _rb.linearVelocity.y > 0.05f)
                {
                    _grounded = false;
                    return;
                }
                _risingFromJump = false;
            }
            Vector3 origin = transform.position + Vector3.up * 0.15f;
            _grounded = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.42f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                         && hit.rigidbody == null
                         && Vector3.Angle(hit.normal, Vector3.up) <= SlopeLimit;
        }

        /// <summary>
        /// Smooth step-up: while grounded and pushing into a low ledge, the body is
        /// eased up onto it instead of stopping dead. The raised capsule is checked
        /// for clearance first, so it can never be pushed through geometry.
        /// </summary>
        void TryStepUp(float dt)
        {
            if (_rb == null) return;
            Vector3 direction = _moveInput;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            direction.Normalize();

            Vector3 feet = _rb.position;
            float probeHeight = StepUpHeight + 0.08f;
            if (!Physics.Raycast(feet + Vector3.up * probeHeight, direction, out RaycastHit wall,
                    StepUpProbeDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if (wall.rigidbody != null) return;              // moving bodies are never stepped over
            if (!(wall.collider is MeshCollider)) return;    // static mesh geometry only
            if (wall.normal.y > 0.55f) return;               // a slope, not a ledge

            Vector3 topProbe = wall.point + direction * 0.15f + Vector3.up * probeHeight;
            if (!Physics.Raycast(topProbe, Vector3.down, out RaycastHit ledge, StepUpHeight + 0.45f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;

            float rise = ledge.point.y - feet.y;
            if (rise <= 0.03f || rise > StepUpHeight) return;

            Vector3 target = new Vector3(feet.x, feet.y + rise + 0.02f, feet.z);
            const float checkRadius = 0.33f; // just inside the 0.35 capsule
            Vector3 bottom = target + Vector3.up * (checkRadius + 0.04f);
            Vector3 top = target + Vector3.up * (1.6f - checkRadius - 0.04f);
            if (Physics.CheckCapsule(bottom, top, checkRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;

            _rb.position = Vector3.MoveTowards(feet, target, StepUpSpeed * dt);
        }

        void Jump()
        {
            _jumpBuffer = 0f;
            _coyote = 0f;
            _grounded = false;
            _groundLock = JumpGroundLock;
            _risingFromJump = true;
            _slideTimer = 0f; // end the slide but keep its horizontal momentum
            Vector3 v = _rb.linearVelocity;
            Vector3 horizontal = new Vector3(v.x, 0f, v.z);

            // A hop only chains when a previous hop was already chained and the jump is
            // pressed inside its 0.13 s landing window. Anything else - the first jump,
            // a jump after a fall, a slide or a dash - is hop #1: it keeps at most 1.0x
            // walk speed, so no single jump can ever fling the player across the map.
            bool chained = _hopWindow > 0f && _hopChain > 0 &&
                           horizontal.magnitude > Stats.MoveSpeed * HopMinChainSpeed;
            if (chained)
            {
                _airCap = IsDownhill() ? MaxSlideHopMultiplier : MaxHopSpeedMultiplier;
                horizontal = ChainHop(horizontal);
            }
            else
            {
                ResetHopChain();
                _hopChain = 1;
                _airCap = WalkSpeedReference;
                horizontal = Vector3.ClampMagnitude(horizontal, Stats.MoveSpeed * WalkSpeedReference);
            }
            _hopWindow = 0f;

            horizontal = Vector3.ClampMagnitude(horizontal, MaxAllowedSpeed());
            _hopCharge = Mathf.Clamp(horizontal.magnitude / Stats.MoveSpeed - 1f, 0f, _airCap - 1f);
            _rb.linearVelocity = new Vector3(horizontal.x, JumpSpeed, horizontal.z);
            _director.PlayAudio("dash", 0.28f, 0.3f);
            SpawnDust(transform.position, 5, 0.22f);
        }

        /// <summary>
        /// Clean-hop reward: keeps the momentum and grants +5% per chained hop, capped at
        /// the active ceiling (2.2x flat, 2.4x downhill). Hop #1 never comes through here,
        /// and the speed is only touched once per hop - never per frame.
        /// </summary>
        Vector3 ChainHop(Vector3 horizontal)
        {
            _hopChain++;
            float speed = horizontal.magnitude * (1f + HopSpeedGain);
            speed = Mathf.Min(speed, Stats.MoveSpeed * _airCap);
            horizontal = speed > 0.01f ? horizontal.normalized * speed : Vector3.zero;

            _hopCharge = Mathf.Clamp(speed / Stats.MoveSpeed - 1f, 0f, _airCap - 1f);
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
            _risingFromJump = true;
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
            // External launchers share the same body ceiling as the controller.
            velocity.y = Mathf.Clamp(velocity.y, GravityLimit, MaxUpSpeed);
            _rb.linearVelocity = velocity;
            _grounded = false;
            _coyote = 0f;
            _hopWindow = 0f;
            _groundLock = JumpGroundLock;
            _risingFromJump = true;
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
