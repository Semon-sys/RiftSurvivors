using System;
using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// A physics-driven skeleton enemy: Rigidbody collider, chases on the XZ plane,
    /// hops, gets popped into the air by hits, and plays a generated animator.
    /// Instances are pooled by <see cref="GameDirector"/>; their model containers are
    /// pooled here so a horde reuses the same GameObjects instead of churning them.
    /// </summary>
    public sealed class Enemy : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int DeadId = Animator.StringToHash("Dead");

        // Physics LOD: beyond FarLodEnter the trash horde leaves PhysX and is moved
        // by hand; it re-enters inside FarLodExit (hysteresis avoids flicker).
        const float FarLodEnter = 65f;
        const float FarLodExit = 55f;
        const float FarLodStep = 0.1f;

        // Model containers keyed by model name: the whole "Model" root (animator + skinned mesh
        // child) is recycled after a corpse pops, so Instantiate only happens during warmup.
        static readonly Dictionary<string, Stack<GameObject>> ModelPools = new Dictionary<string, Stack<GameObject>>();
        static readonly Dictionary<string, GameObject> ModelAssets = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, RuntimeAnimatorController> ControllerAssets = new Dictionary<string, RuntimeAnimatorController>();
        static readonly Action<GameObject> RecycleCorpseAction = RecycleCorpse;

        public EnemyKind Kind { get; private set; }
        public float Hp { get; private set; }
        public float MaxHp { get; private set; }
        public float Radius { get; private set; }
        public int XpValue { get; private set; }

        public event Action<Enemy> Killed;

        public bool IsElite { get; private set; }

        /// <summary>Cached physics body, so hot loops never call GetComponent.</summary>
        public Rigidbody Body => _rb;

        /// <summary>True once this enemy died; a pooled instance keeps the flag until re-rented.</summary>
        public bool IsDead => _dead;

        /// <summary>Active bleed stacks; each stack deals 0.5 damage every 0.5s.</summary>
        public int BleedStacks => _status.BleedStacks;

        /// <summary>True while a lumen mark is active.</summary>
        public bool LumenMarked => _status.LumenMarked;

        /// <summary>Seconds left on root (0 = free to steer).</summary>
        public float RootTimer => _status.RootTimer;

        /// <summary>Movement multiplier from slows: 1 = normal, 0.5 = half speed.</summary>
        public float SlowFactor => _status.SlowMultiplier;

        /// <summary>Seconds left on enfeeble (0 = normal); attackers read this for the -25% damage window.</summary>
        public float EnfeebledTimer => _status.EnfeebledTimer;

        /// <summary>Seconds left of scorch (0 = not burning).</summary>
        public float ScorchTimer => _status.ScorchTimer;

        /// <summary>Seconds left of airborne (0 = grounded).</summary>
        public float AirborneTimer => _status.AirborneTimer;

        GameDirector _director;
        Transform _target;
        Transform _model;
        Animator _animator;
        Renderer[] _renderers;
        MaterialPropertyBlock _tintBlock;
        Rigidbody _rb;
        Collider _collider;
        float _speed;
        float _age;
        float _phase;
        float _hopTimer;
        float _shootTimer;
        float _scaleMult = 1f;
        float _airLift;
        StatusEffects _status = new StatusEffects();
        bool _dead;
        NavMeshAgent _agent;
        bool _farLod;
        float _farTimer;
        int _staggerPhase;
        float _navRetry;

        public static Enemy Create(Transform parent, GameDirector director, EnemyKind kind, Vector3 position, Transform target, float hpScale, float speedScale)
        {
            Enemy enemy = director != null ? director.RentEnemy(kind) : NewInstance(parent);
            enemy.transform.SetParent(parent, false);
            enemy.transform.position = position;
            enemy.Init(director, kind, target, hpScale, speedScale);
            return enemy;
        }

        /// <summary>Creates an uninitialized enemy body; the owner pools and initializes it.</summary>
        internal static Enemy NewInstance(Transform parent)
        {
            var go = new GameObject("Enemy");
            go.transform.SetParent(parent, false);
            return go.AddComponent<Enemy>();
        }

        /// <summary>Detaches from gameplay before entering the pool: no more events, no steering.</summary>
        internal void PrepareForPool()
        {
            _dead = true;
            _target = null;
            Killed = null;
            if (_agent != null) _agent.enabled = false;
            _farLod = false;
            _farTimer = 0f;
            if (_model != null)
            {
                RecycleCorpse(_model.gameObject);
                _model = null;
            }
            _renderers = null;
            _animator = null;
        }

        void Init(GameDirector director, EnemyKind kind, Transform target, float hpScale, float speedScale)
        {
            _director = director;
            _target = target;
            Kind = kind;
            gameObject.name = "Enemy_" + kind;
            _dead = false;
            IsElite = false;
            _age = 0f;
            _phase = Random.value * 10f;
            _scaleMult = 1f;
            _airLift = 0f;
            _status = new StatusEffects();
            _staggerPhase = GetEntityId().GetHashCode() & 1;
            _farLod = false;
            _farTimer = 0f;
            _navRetry = 0f;
            if (_agent != null) _agent.enabled = false;
            gameObject.layer = 2; // Ignore Raycast: camera and ground checks treat enemies as dynamic

            string modelName;
            float modelScale;
            float hp;
            float speed;
            int xp;
            switch (kind)
            {
                case EnemyKind.Swarm:
                    modelName = "Skeleton_Minion"; modelScale = 0.65f;
                    hp = 1.2f; speed = 5.2f; xp = 1;
                    break;
                case EnemyKind.Brute:
                    modelName = "Skeleton_Rogue"; modelScale = 1.7f;
                    hp = 12f; speed = 1.8f; xp = 3;
                    break;
                case EnemyKind.Warden:
                    modelName = "Skeleton_Mage"; modelScale = 1.5f;
                    hp = 60f; speed = 1.5f; xp = 10;
                    break;
                case EnemyKind.Golem:
                    modelName = "Skeleton_Warrior"; modelScale = 2.6f;
                    hp = 150f; speed = 1.2f; xp = 20;
                    break;
                default:
                    modelName = "Skeleton_Warrior"; modelScale = 1f;
                    hp = 3f; speed = 3.2f; xp = 1;
                    break;
            }

            MaxHp = Hp = hp * hpScale;
            Radius = 0.35f * modelScale;
            _speed = speed * speedScale;
            XpValue = xp;
            _shootTimer = 2f;
            _hopTimer = Random.Range(0.2f, 1f);

            EnsureBody(kind);
            AttachModel(modelName, modelScale, kind);
            if (kind == EnemyKind.Warden || kind == EnemyKind.Golem) EnableNavigation();
        }

        void EnsureBody(EnemyKind kind)
        {
            if (_rb == null)
            {
                _rb = gameObject.AddComponent<Rigidbody>();
                _rb.linearDamping = 0.4f;
                _rb.angularDamping = 3f;
                _rb.constraints = RigidbodyConstraints.FreezeRotation;
                _rb.interpolation = RigidbodyInterpolation.None;
                _rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            }
            _rb.mass = kind == EnemyKind.Brute ? 3f : kind == EnemyKind.Warden ? 10f : kind == EnemyKind.Golem ? 25f : 1f;
            // Trash bodies resolve overlaps gently: a dense swarm must not explode apart.
            _rb.maxDepenetrationVelocity = kind == EnemyKind.Swarm || kind == EnemyKind.Chaser ? 2f : 10f;
            _rb.isKinematic = false;
            _rb.useGravity = true;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;

            if (_collider == null)
            {
                switch (kind)
                {
                    case EnemyKind.Swarm:
                        var sphere = gameObject.AddComponent<SphereCollider>();
                        sphere.radius = 0.28f;
                        sphere.center = new Vector3(0f, 0.5f, 0f);
                        _collider = sphere;
                        break;
                    case EnemyKind.Brute:
                        var box = gameObject.AddComponent<BoxCollider>();
                        box.size = new Vector3(1f, 1.6f, 1f);
                        box.center = new Vector3(0f, 0.8f, 0f);
                        _collider = box;
                        break;
                    case EnemyKind.Warden:
                        var warden = gameObject.AddComponent<SphereCollider>();
                        warden.radius = 0.9f;
                        warden.center = new Vector3(0f, 1.2f, 0f);
                        _collider = warden;
                        break;
                    case EnemyKind.Golem:
                        var golem = gameObject.AddComponent<SphereCollider>();
                        golem.radius = 1.2f;
                        golem.center = new Vector3(0f, 1.4f, 0f);
                        _collider = golem;
                        break;
                    default:
                        var capsule = gameObject.AddComponent<CapsuleCollider>();
                        capsule.height = 1.8f;
                        capsule.radius = 0.35f;
                        capsule.center = new Vector3(0f, 0.9f, 0f);
                        _collider = capsule;
                        break;
                }
            }
            _collider.enabled = true;
        }

        void AttachModel(string modelName, float modelScale, EnemyKind kind)
        {
            GameObject container = RentModelContainer(modelName);
            _model = container.transform;
            _model.SetParent(transform, false);
            _model.localPosition = Vector3.zero;
            _model.localRotation = Quaternion.identity;
            _model.localScale = Vector3.one;

            EnemyModelTag tag = container.GetComponent<EnemyModelTag>();
            // Only the scale is per-kind (a shared model serves a 1x chaser and a 2.6x golem);
            // the child's local offset is authored once at creation and never tumbled.
            if (tag.Model != null) tag.Model.localScale = Vector3.one * modelScale;
            _animator = tag.Animator;
            _renderers = tag.Renderers;

            // The corpse rigidbody survives with the recycled container: park it while alive.
            Rigidbody corpseBody = container.GetComponent<Rigidbody>();
            if (corpseBody != null)
            {
                if (!corpseBody.isKinematic)
                {
                    corpseBody.linearVelocity = Vector3.zero;
                    corpseBody.angularVelocity = Vector3.zero;
                }
                corpseBody.isKinematic = true;
                corpseBody.useGravity = false;
                corpseBody.detectCollisions = false;
            }

            if (_animator != null)
            {
                // Tiny horde bodies stop animating entirely off-screen; big ones keep
                // their transforms so shadows and silhouettes stay correct.
                _animator.cullingMode = kind == EnemyKind.Swarm || kind == EnemyKind.Chaser
                    ? AnimatorCullingMode.CullCompletely
                    : AnimatorCullingMode.CullUpdateTransforms;
                _animator.Rebind();
                _animator.SetBool(DeadId, false);
                _animator.Update(0f);
            }

            ClearTint();
            ApplyShadowPolicy(kind);
        }

        static GameObject RentModelContainer(string modelName)
        {
            if (ModelPools.TryGetValue(modelName, out Stack<GameObject> pool))
            {
                while (pool.Count > 0)
                {
                    GameObject pooled = pool.Pop();
                    if (pooled == null) continue;
                    pooled.SetActive(true);
                    return pooled;
                }
            }
            return CreateModelContainer(modelName);
        }

        static GameObject CreateModelContainer(string modelName)
        {
            var container = new GameObject("Model");
            var tag = container.AddComponent<EnemyModelTag>();
            tag.Key = modelName;

            GameObject asset = LoadModelAsset(modelName);
            if (asset != null)
            {
                GameObject model = Instantiate(asset, container.transform, false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                Animator animator = model.GetComponent<Animator>();
                if (animator == null) animator = model.AddComponent<Animator>();
                animator.runtimeAnimatorController = LoadAnimatorController(modelName);
                animator.applyRootMotion = false;
                RiftArtMaterials.Apply(model);
                tag.Model = model.transform;
                tag.Animator = animator;
            }
            else
            {
                Debug.LogWarning("Monster model missing: " + modelName);
                GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fallback.transform.SetParent(container.transform, false);
                fallback.transform.localPosition = new Vector3(0f, 0.8f, 0f);
                Destroy(fallback.GetComponent<Collider>());
                fallback.GetComponent<MeshRenderer>().sharedMaterial = PrimitiveFactory.Material(Palette.Magenta, 1.3f);
                tag.Model = fallback.transform;
            }

            tag.Renderers = container.GetComponentsInChildren<Renderer>(true);
            return container;
        }

        static GameObject LoadModelAsset(string modelName)
        {
            if (ModelAssets.TryGetValue(modelName, out GameObject cached) && cached != null) return cached;
            GameObject asset = Resources.Load<GameObject>("Monsters/" + modelName);
            ModelAssets[modelName] = asset;
            return asset;
        }

        static RuntimeAnimatorController LoadAnimatorController(string modelName)
        {
            if (ControllerAssets.TryGetValue(modelName, out RuntimeAnimatorController cached) && cached != null) return cached;
            RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>("Monsters/Controllers/" + modelName);
            ControllerAssets[modelName] = controller;
            return controller;
        }

        /// <summary>Corpse popped: park the model container until the next enemy rents it.</summary>
        static void RecycleCorpse(GameObject corpse)
        {
            if (corpse == null) return;
            EnemyModelTag tag = corpse.GetComponent<EnemyModelTag>();
            if (tag == null || string.IsNullOrEmpty(tag.Key))
            {
                Destroy(corpse);
                return;
            }
            corpse.SetActive(false);
            if (!ModelPools.TryGetValue(tag.Key, out Stack<GameObject> pool))
            {
                pool = new Stack<GameObject>();
                ModelPools.Add(tag.Key, pool);
            }
            pool.Push(corpse);
        }

        void ApplyShadowPolicy(EnemyKind kind)
        {
            if (_renderers == null) return;
            // Tiny horde bodies skip the shadow pass entirely; big silhouettes keep theirs.
            bool tiny = kind == EnemyKind.Swarm || kind == EnemyKind.Chaser;
            ShadowCastingMode mode = tiny ? ShadowCastingMode.Off : ShadowCastingMode.On;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null) continue;
                renderer.shadowCastingMode = mode;
                renderer.receiveShadows = !tiny;
            }
        }

        void ClearTint()
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null) _renderers[i].SetPropertyBlock(null);
            }
        }

        void ApplyTint(Color color)
        {
            if (_renderers == null) return;
            if (_tintBlock == null) _tintBlock = new MaterialPropertyBlock();
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(_tintBlock);
                _tintBlock.SetColor(BaseColorId, color);
                _tintBlock.SetColor(ColorId, color);
                renderer.SetPropertyBlock(_tintBlock);
            }
        }

        void Update()
        {
            if (_dead || _director == null || !_director.IsSimulating || _target == null) return;

            float dt = Time.deltaTime;
            _age += dt;

            if (Kind == EnemyKind.Warden || Kind == EnemyKind.Golem)
            {
                _shootTimer -= dt;
                if (_shootTimer <= 0f)
                {
                    bool boss = Kind == EnemyKind.Golem;
                    _shootTimer = boss ? 2.4f : 3f;
                    _director.SpawnEnemyRing(transform.position + Vector3.up, boss ? 16 : 12);
                    _director.PlayAudio("explode", boss ? 0.5f : 0.3f, 0.2f);
                    if (_animator != null) _animator.SetTrigger(AttackId);
                }
            }

            Vector3 to = _target.position - transform.position;
            to.y = 0f;
            if (_model != null)
            {
                if (to.sqrMagnitude > 0.01f)
                    _model.rotation = Quaternion.Slerp(_model.rotation, Quaternion.LookRotation(to), 10f * dt);

                _model.localScale = Vector3.one * _scaleMult * (1f + Mathf.Sin(_age * 6f + _phase) * 0.04f);
            }

            if (_animator != null && !_farLod)
            {
                Vector3 v = _rb.linearVelocity;
                _animator.SetFloat(SpeedId, new Vector3(v.x, 0f, v.z).magnitude / Mathf.Max(0.5f, _speed));
            }
        }

        void FixedUpdate()
        {
            if (_dead || _director == null || !_director.IsSimulating || _target == null || _rb == null) return;

            float dt = Time.fixedDeltaTime;

            int bleedTicks = _status.ConsumeBleedTicks(dt, out float bleedDamage);
            int scorchTicks = _status.ConsumeScorchTicks(dt, out float scorchDamage);
            _status.Tick(dt);

            if (bleedTicks > 0) TakeDamage(bleedDamage, Vector3.zero);
            if (_dead) return;
            if (scorchTicks > 0) TakeDamage(scorchDamage, Vector3.zero);
            if (_dead) return;

            bool rooted = _status.RootTimer > 0f;
            bool airborne = _status.AirborneTimer > 0f;
            if (UpdateFarLod(dt, rooted || airborne)) return;

            Vector3 v = _rb.linearVelocity;
            Vector3 to = _target.position - transform.position;
            to.y = 0f;

            // CPU LOD: distant swarms steer at half rate; the Rigidbody keeps the
            // velocity, so the motion is unchanged while the math halves.
            if (Kind == EnemyKind.Swarm && !IsElite && to.sqrMagnitude > 225f
                && ((Time.frameCount + _staggerPhase) & 1) != 0) return;

            Vector3 chase = ChaseDirection(to);
            Vector3 horizontal = new Vector3(v.x, 0f, v.z);
            if (rooted || airborne)
            {
                horizontal = Vector3.zero;
            }
            else
            {
                Vector3 desired = chase * (_speed * _status.SlowMultiplier);
                horizontal = Vector3.MoveTowards(horizontal, desired, 22f * dt);
            }
            _rb.linearVelocity = new Vector3(horizontal.x, Mathf.Max(v.y, -25f), horizontal.z);

            _airLift = Mathf.MoveTowards(_airLift, airborne ? 0.9f : 0f, 8f * dt);
            if (_model != null) _model.localPosition = Vector3.up * _airLift;

            _hopTimer -= dt;
            if (_hopTimer <= 0f)
            {
                _hopTimer = Random.Range(0.7f, 1.6f);
                if (!rooted && !airborne && IsGrounded()) _rb.AddForce(Vector3.up * Random.Range(2.5f, 4.5f), ForceMode.VelocityChange);
            }
        }

        /// <summary>
        /// Steering direction: the NavMesh agent's path for big enemies, a straight
        /// line for everyone else (and for big ones while no baked patch covers them).
        /// </summary>
        Vector3 ChaseDirection(Vector3 to)
        {
            Vector3 chase = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.zero;
            // Big enemies retry every couple of seconds while the async patch bakes.
            bool big = IsElite || Kind == EnemyKind.Warden || Kind == EnemyKind.Golem;
            if (big && (_agent == null || !_agent.enabled) && (_navRetry -= Time.fixedDeltaTime) <= 0f)
            {
                _navRetry = 2f;
                EnableNavigation();
            }
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.nextPosition = transform.position;
                _agent.speed = _speed * _status.SlowMultiplier;
                _agent.SetDestination(_target.position);
                Vector3 steer = _agent.desiredVelocity;
                steer.y = 0f;
                if (steer.sqrMagnitude > 0.01f) chase = steer.normalized;
            }
            return chase;
        }

        /// <summary>
        /// Far-LOD switch. Returns true while the enemy is far: its Rigidbody is
        /// kinematic, its collider off, and it advances by hand a few times per
        /// second - so most of a 450-body horde costs PhysX nothing.
        /// </summary>
        bool UpdateFarLod(float dt, bool frozen)
        {
            float distSq = (_target.position - transform.position).sqrMagnitude;
            if (!frozen && CanLod && !_farLod && distSq > FarLodEnter * FarLodEnter) EnterFarLod();
            else if (_farLod && (distSq < FarLodExit * FarLodExit || !CanLod)) ExitFarLod();
            if (!_farLod) return false;
            if (frozen) return true;

            _farTimer -= dt;
            if (_farTimer > 0f) return true;
            _farTimer = FarLodStep;

            Vector3 to = _target.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
            {
                Vector3 step = to.normalized * Mathf.Min(_speed * _status.SlowMultiplier * FarLodStep, to.magnitude);
                Vector3 next = transform.position + step;
                next.y = RiftSurvivors.Visuals.TerrainField.HeightAt(next.x, next.z) + 0.6f;
                transform.position = next;
                if (_model != null) _model.rotation = Quaternion.LookRotation(to);
            }
            if (_animator != null) _animator.SetFloat(SpeedId, 1f);
            return true;
        }

        /// <summary>Only trash may leave PhysX; elites and bosses keep full physics.</summary>
        bool CanLod => !IsElite && Kind != EnemyKind.Warden && Kind != EnemyKind.Golem;

        void EnterFarLod()
        {
            _farLod = true;
            _farTimer = 0f;
            if (_rb != null)
            {
                if (!_rb.isKinematic) _rb.linearVelocity = Vector3.zero;
                _rb.isKinematic = true;
            }
            if (_collider != null) _collider.enabled = false;
        }

        void ExitFarLod()
        {
            _farLod = false;
            if (_collider != null) _collider.enabled = true;
            if (_rb != null)
            {
                _rb.position = transform.position;
                _rb.isKinematic = false;
                _rb.linearVelocity = Vector3.zero;
            }
        }

        /// <summary>Gives this big enemy a NavMesh agent when a baked patch covers it.</summary>
        void EnableNavigation()
        {
            if (_dead || _target == null || !Application.isPlaying) return;
            _agent = EnemyNavigation.TryAttach(gameObject, _target, Radius, _speed, 20f);
        }

        bool IsGrounded()
        {
            // Terrain height is exact for the generated floor and far cheaper than a
            // physics raycast in a 450-body horde (props are thin enough to ignore).
            float ground = RiftSurvivors.Visuals.TerrainField.HeightAt(transform.position.x, transform.position.z);
            return transform.position.y - ground <= Radius + 1.0f;
        }

        /// <summary>Turns this enemy into an elite: tougher, faster, gold-tinted, worth more XP.</summary>
        public void MakeElite()
        {
            if (IsElite || _dead) return;
            IsElite = true;
            MaxHp *= 2.2f;
            Hp = MaxHp;
            _speed *= 1.35f;
            XpValue += 1;
            _scaleMult = 1.22f;
            ApplyTint(Palette.Amber);
            EnableNavigation();
        }

        /// <summary>Adds bleed stacks and refreshes the bleed duration; every 0.5s deals stacks * 0.5 damage.</summary>
        public void ApplyBleed(int stacks, float duration) => _status.ApplyBleed(stacks, duration);

        /// <summary>Marks the enemy for the next lumen consumer, refreshing the mark timer.</summary>
        public void ApplyLumenMark(float duration) => _status.ApplyLumenMark(duration);

        /// <summary>Consumes an active lumen mark: true once, then the mark clears.</summary>
        public bool ConsumeLumenMark() => _status.ConsumeLumenMark();

        /// <summary>Prevents horizontal steering for the duration.</summary>
        public void ApplyRoot(float duration) => _status.ApplyRoot(duration);

        /// <summary>Multiplies movement speed by factor (0.5 = half speed) for the duration.</summary>
        public void ApplySlow(float factor, float duration) => _status.ApplySlow(factor, duration);

        /// <summary>Applies -25% outgoing damage for the duration; read it through EnfeebledTimer.</summary>
        public void ApplyEnfeeble(float duration) => _status.ApplyEnfeeble(duration);

        /// <summary>Burns for damagePerTick every 0.5s for the duration.</summary>
        public void ApplyScorch(float damagePerTick, float duration) => _status.ApplyScorch(damagePerTick, duration);

        /// <summary>Lifts the enemy and disables steering for the duration.</summary>
        public void ApplyAirborne(float duration) => _status.ApplyAirborne(duration);

        /// <summary>Applies damage and, for a non-zero direction, a physics pop. Returns true when this hit killed the enemy.</summary>
        public bool TakeDamage(float damage, Vector3 direction, bool crit = false)
        {
            if (_dead) return false;
            Hp -= damage * _status.DamageTakenMultiplier;
            if (_animator != null) _animator.SetTrigger(HitId);
            if (_rb != null && direction.sqrMagnitude > 0.0001f)
                _rb.AddForce(direction.normalized * (crit ? 14f : 9f) + Vector3.up * (crit ? 6f : 4f), ForceMode.VelocityChange);
            if (Hp <= 0f)
            {
                _dead = true;
                Die(direction, crit);
                return true;
            }
            return false;
        }

        /// <summary>Runs exactly once: flashes the model, launches it as a tumbling corpse and recycles the body.</summary>
        void Die(Vector3 direction, bool crit)
        {
            if (_model != null)
            {
                if (_renderers != null && _renderers.Length > 0) CombatFeedback.HitFlash(_renderers, Color.white, 0.08f);
                if (_animator != null) _animator.SetBool(DeadId, true);

                Vector3 impulse = direction.normalized * (crit ? 7f : 5f) + Vector3.up * (crit ? 6f : 4.5f);
                GameObject corpse = _model.gameObject;
                corpse.transform.SetParent(null, true);
                CombatFeedback.LaunchCorpse(corpse, impulse, RecycleCorpseAction);
                _model = null;
            }
            else if (_animator != null)
            {
                _animator.SetBool(DeadId, true);
            }
            _renderers = null;
            _animator = null;

            Killed?.Invoke(this);
            Killed = null;

            if (_agent != null) _agent.enabled = false;
            if (_collider != null) _collider.enabled = false;
            if (_rb != null) _rb.isKinematic = true;

            if (_director != null) _director.ReleaseEnemy(this);
            else Destroy(gameObject);
        }
    }

    /// <summary>Bookkeeping for a pooled enemy model container (renderers are cached once).</summary>
    internal sealed class EnemyModelTag : MonoBehaviour
    {
        public string Key;
        public Transform Model;
        public Animator Animator;
        public Renderer[] Renderers;
    }
}
