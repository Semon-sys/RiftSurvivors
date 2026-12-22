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

        /// <summary>Horizontal speed (m/s), updated every frame.</summary>
        public float CurrentSpeed { get; private set; }

        /// <summary>Live horizontal speed of the movement step (m/s).</summary>
        public float CurrentHorizontalSpeed => _horizVel.magnitude;

        /// <summary>Current run move speed from stats, before any momentum.</summary>
        public float BaseMoveSpeed => Stats != null ? Stats.MoveSpeed : 0f;

        /// <summary>Effective walk speed - legacy name for <see cref="BaseMoveSpeed"/>.</summary>
        public float WalkSpeed => BaseMoveSpeed;

        /// <summary>Consecutive jumps made without settling back on the ground.</summary>
        public int BhopChainCount => _jumpStreak;

        /// <summary>True while a crouch-slide is driving movement.</summary>
        public bool IsSliding => _crouching && _grounded && CurrentHorizontalSpeed > MinSlideSpeed;

        /// <summary>True while crouch (Ctrl or Shift) is held.</summary>
        public bool IsCrouching => _crouching;

        /// <summary>Signed vertical speed of the player body (m/s).</summary>
        public float VerticalSpeed => _vertVel;

        /// <summary>Momentum as a multiple of base move speed (1 = plain walking).</summary>
        public float HopSpeedMultiplier =>
            BaseMoveSpeed > 0.01f ? CurrentHorizontalSpeed / BaseMoveSpeed : 1f;

        /// <summary>Compatibility bound for the QA hop audit: the hard safety ceiling.</summary>
        public const float MaxHopSpeedMultiplier = SafetySpeedMultiplier;

        /// <summary>Extra jumps allowed while airborne. Items can raise this later.</summary>
        public int ExtraAirJumps;

        public event Action<int, int> HpChanged;
        public event Action Died;

        GameDirector _director;
        Rigidbody _rb;
        Transform _model;
        Transform _camera;
        Animator _animator;
        bool _hasSpeedParam;
        bool _hasAirborneParam;
        bool _hasSlidingParam;
        bool _hasAttackParam;
        bool _hasAttackIndexParam;
        bool _hasHitParam;
        bool _hasDeadParam;
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int AirborneHash = Animator.StringToHash("Airborne");
        static readonly int SlidingHash = Animator.StringToHash("Sliding");
        static readonly int AttackHash = Animator.StringToHash("Attack");
        static readonly int AttackIndexHash = Animator.StringToHash("AttackIndex");
        static readonly int HitHash = Animator.StringToHash("Hit");
        static readonly int DeadHash = Animator.StringToHash("Dead");
        bool _crouchToggled;
        bool _hasSimulatedInput;
        Vector2 _simMove;
        float _simYawDelta;
        bool _simJump;
        bool _simCrouch;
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
        Vector3 _horizVel;
        float _vertVel;
        Vector2 _rawInput;
        bool _crouching;
        bool _jumpedThisFrame;
        int _jumpStreak;
        float _landingGrace;
        Vector3 _groundNormal = Vector3.up;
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
        /// Launch speed of a jump: with <see cref="Gravity"/> at -26 this is a
        /// 2.08 unit apex - enough to cleanly hop a terrace tier.
        /// </summary>
        public const float JumpSpeed = 10.4f;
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
        /// (10.4) this gives a 2.08 unit apex with a snappy 0.8 s air time.
        /// </summary>
        public const float Gravity = -26f;

        /// <summary>Steepest slope (degrees) the body still treats as walkable ground.</summary>
        public const float SlopeLimit = 50f;

        /// <summary>Highest ledge the controller eases over without a jump.</summary>
        public const float StepUpHeight = 0.45f;

        const float StepUpProbeDistance = 0.55f;
        const float StepUpSpeed = 9f;

        /// <summary>Seconds after leaving a ledge during which a jump still counts as grounded.</summary>
        public const float CoyoteTime = 0.08f;

        /// <summary>Seconds a jump press is remembered before landing.</summary>
        public const float JumpBufferTime = 0.10f;

        /// <summary>Seconds after landing during which a jump still counts as chained.</summary>
        const float LandingGraceWindow = 0.15f;

        /// <summary>Base acceleration, scaled per state and by the input axis.</summary>
        public const float MoveAcceleration = 55f;

        /// <summary>Air steering keeps half of the ground acceleration.</summary>
        const float AirMultiplier = 0.5f;

        /// <summary>Crouch-slide steering, braking and slope numbers (Megabonk model).</summary>
        const float SlideSteerMultiplier = 0.15f;
        const float SlideCounterMovement = 0.035f;
        const float SlideSlopeAccel = 26f;
        const float SlideSteerAlignment = 0.2f;
        const float SlideSteerBleed = 2.5f;
        const float SlopeAngleThreshold = 5f;
        const float MinSlideSpeed = 0.5f;

        /// <summary>Grounded counter movement (fraction of MoveAcceleration per second).</summary>
        const float CounterMovementFactor = 0.175f;

        /// <summary>Overspeed on the ground eases back to 1.0x over roughly this long.</summary>
        const float OverSpeedPullSeconds = 0.18f;

        /// <summary>Above this multiple a gentle quadratic drag starts; the hard bound is <see cref="SafetySpeedMultiplier"/>.</summary>
        const float DragStartMultiplier = 2.4f;
        const float QuadraticAirDrag = 0.02f;

        /// <summary>Hard ceiling multiple over MoveSpeed: physics can never leave this.</summary>
        public const float SafetySpeedMultiplier = 4f;

        const float DashSpeed = 14f;
        const float AttackPunchSeconds = 0.32f;
        const float JumpGroundLock = 0.1f;

        /// <summary>Raised with (chain length, speed multiplier) on every chained jump.</summary>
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
            // Movement owns friction (CounterMovement); a frictionless contact keeps
            // momentum intact on landings and slides instead of letting PhysX eat it.
            capsule.material = new PhysicsMaterial("PlayerFrictionless")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };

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
                _animator = _modelVisual.GetComponent<Animator>();
            CacheAnimatorParameters();
            if (_modelVisual != null)
            {
                _modelBaseScale = _modelVisual.localScale;
                _modelRestPosition = _modelVisual.localPosition;
                _lastModelYaw = _model.eulerAngles.y;
            }

            HpChanged?.Invoke(Hp, Stats.MaxHp);
        }

        void CacheAnimatorParameters()
        {
            _hasSpeedParam = false;
            _hasAirborneParam = false;
            _hasSlidingParam = false;
            _hasAttackParam = false;
            _hasAttackIndexParam = false;
            _hasHitParam = false;
            _hasDeadParam = false;
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            AnimatorControllerParameter[] parameters = _animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                switch (parameters[i].name)
                {
                    case "Speed": _hasSpeedParam = true; break;
                    case "Airborne": _hasAirborneParam = true; break;
                    case "Sliding": _hasSlidingParam = true; break;
                    case "Attack": _hasAttackParam = true; break;
                    case "AttackIndex": _hasAttackIndexParam = true; break;
                    case "Hit": _hasHitParam = true; break;
                    case "Dead": _hasDeadParam = true; break;
                }
            }
        }

        /// <summary>Drives movement from code (QA audits and deterministic tests).</summary>
        public void SetSimulatedInput(Vector2 move, float yawDelta, bool jump, bool crouch)
        {
            _hasSimulatedInput = true;
            _simMove = move;
            _simYawDelta = yawDelta;
            _simJump = jump;
            _simCrouch = crouch;
        }

        /// <summary>Returns movement control to live keyboard/mouse input.</summary>
        public void ClearSimulatedInput()
        {
            _hasSimulatedInput = false;
            _simMove = Vector2.zero;
            _simYawDelta = 0f;
            _simJump = false;
            _simCrouch = false;
        }

        /// <summary>Starts a crouch-slide via the simulated input hook.</summary>
        public void StartSlide()
        {
            _hasSimulatedInput = true;
            _simCrouch = true;
        }

        /// <summary>Stops a simulated crouch-slide and returns to live input.</summary>
        public void StopSlide()
        {
            ClearSimulatedInput();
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
            RefreshCharacterVisual();
            RecomputeStats(true);
        }

        void RefreshCharacterVisual()
        {
            if (_model == null || Character == null) return;
            string modelName = ModelLibrary.CharacterModelFor(Character.Id, out Color? tint);
            if (modelName == "char_warrior_custom" && _modelVisual != null && _modelVisual.name == "char_warrior_custom")
                return;

            if (_modelVisual != null)
            {
                _modelVisual.gameObject.SetActive(false);
                Destroy(_modelVisual.gameObject);
                _modelVisual = null;
                _animator = null;
            }

            if (modelName == "char_warrior_custom")
                _modelVisual = SpawnWarriorModel(_model, Vector3.zero)?.transform;

            if (_modelVisual == null)
            {
                GameObject spawned = ModelLibrary.Spawn(modelName, _model, Vector3.zero, 1f, tint);
                if (spawned != null) _modelVisual = spawned.transform;
            }

            if (_modelVisual != null)
            {
                _animator = _modelVisual.GetComponentInChildren<Animator>();
                CacheAnimatorParameters();
                _modelBaseScale = _modelVisual.localScale;
                _modelRestPosition = _modelVisual.localPosition;
                _lastModelYaw = _model.eulerAngles.y;
            }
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
        /// Replaces the item inventory with a new id list (components consumed, result appended)
        /// and recomputes the sheet once.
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

            // Squash-and-stretch + foot dust on the airborne transitions.
            if (_grounded && !_wasGrounded)
            {
                _hopStretch = -1f;
                _landingGrace = LandingGraceWindow;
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

            // The chain survives a short landing window; settling resets it.
            if (_grounded)
            {
                _landingGrace = Mathf.Max(0f, _landingGrace - dt);
                if (_landingGrace <= 0f) _jumpStreak = 0;
            }

            Vector2 input = Vector2.zero;
            bool jumpPressed = false;
            bool dashPressed = false;
            _crouching = false;
            if (_hasSimulatedInput)
            {
                input = _simMove;
                jumpPressed = _simJump;
                _simJump = false;
                _crouching = _simCrouch;
                if (Mathf.Abs(_simYawDelta) > 0.0001f && _thirdPerson != null)
                {
                    _thirdPerson.Yaw += _simYawDelta;
                    _simYawDelta = 0f;
                }
            }
            else
            {
                Keyboard kb = Keyboard.current;
                Mouse mouse = Mouse.current;
                if (kb != null)
                {
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
                    jumpPressed = kb.spaceKey.wasPressedThisFrame;
                    dashPressed = kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
                    // Crouch-slide on Ctrl (Hold or Toggle per GameSettings). Shift stays dash-only.
                    if (GameSettings.CrouchSlideToggle)
                    {
                        if (kb.leftCtrlKey.wasPressedThisFrame || kb.rightCtrlKey.wasPressedThisFrame)
                            _crouchToggled = !_crouchToggled;
                        _crouching = _crouchToggled;
                    }
                    else
                    {
                        _crouchToggled = false;
                        _crouching = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                    }
                }
                // Scroll wheel down is a secondary jump when enabled.
                if (GameSettings.ScrollWheelBhop && mouse != null && mouse.scroll.ReadValue().y < -0.01f)
                    jumpPressed = true;
            }
            // The Megabonk step wants the raw axis values (diagonal = full push on
            // both axes); only the facing/move direction is normalized.
            _rawInput = input;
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
                _horizVel = new Vector3(velocity.x, 0f, velocity.z);
                CurrentSpeed = _horizVel.magnitude;
            }
            UpdateFovRush(dt);

            if (HasAnimator)
            {
                Vector3 v = _rb.linearVelocity;
                if (_hasSpeedParam)
                    _animator.SetFloat(SpeedHash, new Vector3(v.x, 0f, v.z).magnitude / Mathf.Max(1f, Stats.MoveSpeed));
                if (_hasAirborneParam)
                    _animator.SetBool(AirborneHash, !_grounded);
                if (_hasSlidingParam)
                    _animator.SetBool(SlidingHash, IsSliding);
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
                _jumpStreak = 0;
                _landingGrace = 0f;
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
            bool sliding = IsSliding;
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
            // One-direction sword sweep: the yaw cut always goes the same way, never
            // an alternating backhand, and the forward pitch sells the weight.
            Quaternion rotation = Quaternion.Euler(
                _slideTilt - attack * 18f,
                attack * -32f,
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

        /// <summary>FOV rush above 1.15x base speed. ThirdPersonCamera gates and lerps its own
        /// rush from <see cref="CurrentHorizontalSpeed"/>, so it is left alone here; without
        /// that camera the FOV is nudged directly.</summary>
        void UpdateFovRush(float dt)
        {
            if (Stats == null) return;
            float ratio = CurrentSpeed / Mathf.Max(1f, Stats.MoveSpeed);
            float rush = ratio > 1.15f ? Mathf.Clamp01((ratio - 1.15f) / 0.35f) : 0f;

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
            // legitimate launch (jump 10.4, pad 15) is below MaxUpSpeed.
            _vertVel = Mathf.Clamp(v.y + Gravity * dt, GravityLimit, MaxUpSpeed);

            if (_dead)
            {
                _rb.linearVelocity = new Vector3(v.x, _vertVel, v.z);
                return;
            }

            _horizVel = new Vector3(v.x, 0f, v.z);
            Vector3 camForward = Vector3.ProjectOnPlane(_camera.forward, Vector3.up).normalized;
            Vector3 camRight = Vector3.ProjectOnPlane(_camera.right, Vector3.up).normalized;

            _horizVel = StepMegabonkHorizontal(_horizVel, _rawInput, camForward, camRight,
                Stats != null ? Stats.MoveSpeed : 6.5f, _grounded, _crouching,
                _jumpedThisFrame, _groundNormal, dt);

            if (_grounded && !_crouching) TryStepUp(dt);

            _rb.linearVelocity = new Vector3(_horizVel.x, _vertVel, _horizVel.z);
            CurrentSpeed = _horizVel.magnitude;
            _jumpedThisFrame = false;
        }

        /// <summary>
        /// One deterministic Megabonk movement step over a fixed dt. Pure, so the
        /// EditMode tests can pin every property without a scene:
        ///
        /// 1. <b>FindVelRelativeToLook</b> - the horizontal velocity is decomposed in
        ///    the camera frame (sideways = xMag, forward = yMag).
        /// 2. <b>Per-axis soft clamping</b> - each input axis is gated against its own
        ///    velocity component and the added speed never pushes that component past
        ///    maxSpeed. The total magnitude is never clamped to maxSpeed, so momentum
        ///    from slides and slopes survives; only a 4x safety ceiling bounds it.
        /// 3. <b>State multipliers</b> - 1.0 grounded, 0.5 in the air (smooth steering
        ///    that rewards gentle camera panning), 0.15 while crouch-sliding.
        /// 4. <b>CounterMovement</b> - skipped in the air or on the jump frame, light
        ///    while sliding (plus slope gravity), crisp while standing, with an
        ///    overspeed pull back toward 1.0x.
        /// </summary>
        public static Vector3 StepMegabonkHorizontal(
            Vector3 horizVel, Vector2 rawInput, Vector3 camForward, Vector3 camRight,
            float maxSpeed, bool grounded, bool crouching, bool jumpedThisFrame,
            Vector3 groundNormal, float dt)
        {
            maxSpeed = Mathf.Max(0.01f, maxSpeed);
            dt = Mathf.Max(0f, dt);

            camForward = Vector3.ProjectOnPlane(camForward, Vector3.up).normalized;
            camRight = Vector3.ProjectOnPlane(camRight, Vector3.up).normalized;

            // 1. FindVelRelativeToLook.
            float xMag = Vector3.Dot(horizVel, camRight);
            float yMag = Vector3.Dot(horizVel, camForward);

            // 2. Per-axis input gate: an axis that already runs at (or past) its own
            //    max speed ignores further input on that axis, but keeps its momentum.
            float x = rawInput.x;
            float y = rawInput.y;
            if (x > 0f && xMag >= maxSpeed) x = 0f;
            if (x < 0f && xMag <= -maxSpeed) x = 0f;
            if (y > 0f && yMag >= maxSpeed) y = 0f;
            if (y < 0f && yMag <= -maxSpeed) y = 0f;

            // 3. State multipliers.
            float multiplier;
            float multiplierV;
            if (!grounded)
            {
                multiplier = AirMultiplier;
                multiplierV = AirMultiplier;
            }
            else if (crouching)
            {
                multiplier = SlideSteerMultiplier;
                multiplierV = 0f; // no forward acceleration: a slide keeps what it has
            }
            else
            {
                multiplier = 1f;
                multiplierV = 1f;
            }

            float accelScale = MoveAcceleration * multiplier * dt;
            float addRight = SoftClampAdd(x * multiplier * accelScale, xMag, maxSpeed);
            float addForward = SoftClampAdd(y * multiplierV * accelScale, yMag, maxSpeed);
            horizVel += camRight * addRight + camForward * addForward;

            // 4. CounterMovement.
            horizVel = CounterMovementStep(horizVel, rawInput, camForward, camRight,
                maxSpeed, grounded, crouching, jumpedThisFrame, groundNormal, dt);

            // Hard bounds: gentle quadratic drag above 2.2x, absolute ceiling at 4x.
            float speed = horizVel.magnitude;
            float dragStart = maxSpeed * DragStartMultiplier;
            if (speed > dragStart)
            {
                float over = speed - dragStart;
                speed = Mathf.MoveTowards(speed, dragStart, QuadraticAirDrag * over * over * dt);
            }
            speed = Mathf.Min(speed, maxSpeed * SafetySpeedMultiplier);
            return speed > 0.0001f ? horizVel.normalized * speed : Vector3.zero;
        }

        /// <summary>Limits an acceleration add so its axis never passes maxSpeed.</summary>
        static float SoftClampAdd(float add, float current, float maxSpeed)
        {
            if (add > 0f) return Mathf.Min(add, Mathf.Max(0f, maxSpeed - current));
            if (add < 0f) return Mathf.Max(add, Mathf.Min(0f, -maxSpeed - current));
            return 0f;
        }

        /// <summary>
        /// Megabonk friction model. In the air, or on the frame a jump fires, nothing is
        /// touched - that is what lets 100% of a slide or strafe carry into the hop.
        /// Crouching applies only a light brake (the momentum safety net) plus slope
        /// gravity; standing applies a crisp opposing counter movement per camera axis
        /// and eases any overspeed back toward 1.0x over ~0.18 s.
        /// </summary>
        public static Vector3 CounterMovementStep(
            Vector3 horizVel, Vector2 rawInput, Vector3 camForward, Vector3 camRight,
            float maxSpeed, bool grounded, bool crouching, bool jumpedThisFrame,
            Vector3 groundNormal, float dt)
        {
            if (!grounded || jumpedThisFrame) return horizVel;

            float speed = horizVel.magnitude;

            if (crouching)
            {
                // Slope gravity projected onto the ground plane, scaled by steepness.
                Vector3 normal = groundNormal.sqrMagnitude > 0.01f ? groundNormal.normalized : Vector3.up;
                float slopeAngle = Vector3.Angle(normal, Vector3.up);
                Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal);
                bool onSlope = slopeAngle > SlopeAngleThreshold && downhill.sqrMagnitude > 0.0001f;
                bool movingDownhill = onSlope && (speed < 0.1f || Vector3.Dot(horizVel, downhill) >= -0.1f);

                // Megabonk's momentum safety net: very light brake on flats, even lighter
                // while slope gravity is accelerating the player downhill.
                if (speed > 0.01f)
                {
                    float drop = SlideCounterMovement * MoveAcceleration * dt * (movingDownhill ? 0.25f : 1f);
                    horizVel *= Mathf.Max(0f, speed - drop) / speed;
                }

                if (onSlope)
                {
                    float steepness = Mathf.Sin(slopeAngle * Mathf.Deg2Rad);
                    horizVel += downhill.normalized * (SlideSlopeAccel * steepness * dt);
                }

                // Steering hard across the slide bleeds speed: straight slides are fastest.
                if (speed > MinSlideSpeed && rawInput.sqrMagnitude > 0.1f)
                {
                    Vector3 wish = camForward * rawInput.y + camRight * rawInput.x;
                    if (wish.sqrMagnitude > 0.001f &&
                        Vector3.Dot(horizVel / speed, wish.normalized) < SlideSteerAlignment)
                        horizVel *= Mathf.Max(0f, 1f - SlideSteerBleed * dt);
                }
                return horizVel;
            }

            // Standing: counter only the axes that are not being fed.
            float xMag = Vector3.Dot(horizVel, camRight);
            float yMag = Vector3.Dot(horizVel, camForward);
            float counter = CounterMovementFactor * MoveAcceleration * dt;
            if (rawInput.x == 0f || Mathf.Sign(rawInput.x) != Mathf.Sign(xMag))
                horizVel -= camRight * (Mathf.Sign(xMag) * Mathf.Min(Mathf.Abs(xMag), counter));
            if (rawInput.y == 0f || Mathf.Sign(rawInput.y) != Mathf.Sign(yMag))
                horizVel -= camForward * (Mathf.Sign(yMag) * Mathf.Min(Mathf.Abs(yMag), counter));

            // Overspeed decays smoothly toward 1.0x - never an instant dead stop.
            speed = horizVel.magnitude;
            if (speed > maxSpeed)
            {
                float pull = (speed - maxSpeed) / OverSpeedPullSeconds;
                speed = Mathf.MoveTowards(speed, maxSpeed, pull * dt);
                horizVel = speed > 0.0001f ? horizVel.normalized * speed : Vector3.zero;
            }
            return horizVel;
        }

        void UpdateGrounded()
        {
            // Just after a jump the capsule is still close to the floor: don't re-ground
            // and re-arm coyote while ascending.
            if (_groundLock > 0f)
            {
                _grounded = false;
                return;
            }
            // Still climbing from a jump: re-grounding here would re-arm coyote mid-air,
            // which is how a buffered jump chains off thin air.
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
            bool hitGround = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.42f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            _grounded = hitGround && hit.rigidbody == null &&
                        Vector3.Angle(hit.normal, Vector3.up) <= SlopeLimit;
            if (_grounded) _groundNormal = hit.normal;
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
            _jumpedThisFrame = true;

            // Never alters horizontal velocity: 100% of strafe or slide momentum
            // carries into the air. Only the vertical speed is replaced.
            Vector3 v = _rb.linearVelocity;
            _horizVel = new Vector3(v.x, 0f, v.z);
            _vertVel = JumpSpeed;
            _rb.linearVelocity = new Vector3(_horizVel.x, JumpSpeed, _horizVel.z);

            // Chain telemetry only - the speed gain comes from the air model itself.
            bool chained = _landingGrace > 0f;
            _jumpStreak = chained ? Mathf.Max(1, _jumpStreak) + 1 : 1;
            _landingGrace = 0f;
            HopChained?.Invoke(_jumpStreak, HopSpeedMultiplier);

            _director.PlayAudio("dash", 0.28f, 0.3f);
            SpawnDust(transform.position, 5, 0.22f);
        }

        void AirJump()
        {
            _jumpBuffer = 0f;
            _airJumpsUsed++;
            _risingFromJump = true;
            _jumpedThisFrame = true;
            Vector3 v = _rb.linearVelocity;
            _vertVel = JumpSpeed;
            _rb.linearVelocity = new Vector3(v.x, JumpSpeed, v.z);
            _director.PlayAudio("dash", 0.22f, 0.35f);
            SpawnDust(transform.position, 4, 0.2f);
        }

        void Dash(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.01f) direction = _model.forward;
            direction.y = 0f;
            direction.Normalize();
            Vector3 v = _rb.linearVelocity;
            _horizVel = new Vector3(v.x * 0.2f, 0f, v.z * 0.2f) + direction * DashSpeed;
            _vertVel = Mathf.Max(v.y, 0f);
            _rb.linearVelocity = new Vector3(_horizVel.x, _vertVel, _horizVel.z);
            _invuln = Mathf.Max(_invuln, 0.35f);
            _dashTimer = Stats.DashCooldown;
            _director.PlayAudio("dash", 0.6f);
            Juice.AddShake(0.08f);
        }

        public void PlayAttack()
        {
            _attackTimer = AttackPunchSeconds;
            if (!HasAnimator) return;
            // One-direction swing: always the same cut, never an alternating combo,
            // so the arc FX and the hit cone always agree.
            if (_hasAttackIndexParam) _animator.SetInteger(AttackIndexHash, 0);
            if (_hasAttackParam) _animator.SetTrigger(AttackHash);
        }

        /// <summary>Overrides velocity, e.g. from a jump pad.</summary>
        public void Launch(Vector3 velocity)
        {
            if (_rb == null) return;
            // External launchers share the same body ceiling as the controller.
            velocity.y = Mathf.Clamp(velocity.y, GravityLimit, MaxUpSpeed);
            _rb.linearVelocity = velocity;
            _horizVel = new Vector3(velocity.x, 0f, velocity.z);
            _vertVel = velocity.y;
            _grounded = false;
            _coyote = 0f;
            _jumpBuffer = 0f;
            _groundLock = JumpGroundLock;
            _risingFromJump = true;
        }

        /// <summary>Extends the invulnerability window, e.g. from a shield pickup.</summary>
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
            if (HasAnimator && _hasHitParam) _animator.SetTrigger(HitHash);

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
                if (HasAnimator && _hasDeadParam) _animator.SetBool(DeadHash, true);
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
