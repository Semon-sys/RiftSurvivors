using System;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// A physics-driven skeleton enemy: Rigidbody collider, chases on the XZ plane,
    /// hops, gets popped into the air by hits, and plays a generated animator.
    /// </summary>
    public sealed class Enemy : MonoBehaviour
    {
        public EnemyKind Kind { get; private set; }
        public float Hp { get; private set; }
        public float MaxHp { get; private set; }
        public float Radius { get; private set; }
        public int XpValue { get; private set; }

        public event Action<Enemy> Killed;

        public bool IsElite { get; private set; }

        GameDirector _director;
        Transform _target;
        Transform _model;
        Animator _animator;
        Rigidbody _rb;
        Collider _collider;
        float _speed;
        float _age;
        float _phase;
        float _hopTimer;
        float _shootTimer;
        float _scaleMult = 1f;
        bool _dead;

        public static Enemy Create(Transform parent, GameDirector director, EnemyKind kind, Vector3 position, Transform target, float hpScale, float speedScale)
        {
            var go = new GameObject("Enemy_" + kind);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var enemy = go.AddComponent<Enemy>();
            enemy.Init(director, kind, target, hpScale, speedScale);
            return enemy;
        }

        void Init(GameDirector director, EnemyKind kind, Transform target, float hpScale, float speedScale)
        {
            _director = director;
            _target = target;
            Kind = kind;
            _phase = Random.value * 10f;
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

            _rb = gameObject.AddComponent<Rigidbody>();
            _rb.mass = kind == EnemyKind.Brute ? 3f : kind == EnemyKind.Warden ? 10f : kind == EnemyKind.Golem ? 25f : 1f;
            _rb.linearDamping = 0.4f;
            _rb.angularDamping = 3f;
            _rb.constraints = RigidbodyConstraints.FreezeRotation;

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

            var modelGo = new GameObject("Model");
            modelGo.transform.SetParent(transform, false);
            _model = modelGo.transform;

            GameObject asset = Resources.Load<GameObject>("Monsters/" + modelName);
            if (asset != null)
            {
                GameObject model = Instantiate(asset, _model, false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one * modelScale;
                _animator = model.GetComponent<Animator>();
                if (_animator == null) _animator = model.AddComponent<Animator>();
                _animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Monsters/Controllers/" + modelName);
                _animator.applyRootMotion = false;
            }
            else
            {
                Debug.LogWarning("Monster model missing: " + modelName);
                GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fallback.transform.SetParent(_model, false);
                fallback.transform.localPosition = new Vector3(0f, 0.8f, 0f);
                fallback.transform.localScale = Vector3.one * modelScale;
                Destroy(fallback.GetComponent<Collider>());
                fallback.GetComponent<MeshRenderer>().material = PrimitiveFactory.Material(Palette.Magenta, 1.3f);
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
                    if (_animator != null) _animator.SetTrigger("Attack");
                }
            }

            Vector3 to = _target.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                _model.rotation = Quaternion.Slerp(_model.rotation, Quaternion.LookRotation(to), 10f * dt);

            _model.localScale = Vector3.one * _scaleMult * (1f + Mathf.Sin(_age * 6f + _phase) * 0.04f);

            if (_animator != null)
            {
                Vector3 v = _rb.linearVelocity;
                _animator.SetFloat("Speed", new Vector3(v.x, 0f, v.z).magnitude / Mathf.Max(0.5f, _speed));
            }
        }

        void FixedUpdate()
        {
            if (_dead || _director == null || !_director.IsSimulating || _target == null || _rb == null) return;

            float dt = Time.fixedDeltaTime;
            Vector3 v = _rb.linearVelocity;
            Vector3 to = _target.position - transform.position;
            to.y = 0f;
            Vector3 desired = to.normalized * _speed;
            Vector3 horizontal = new Vector3(v.x, 0f, v.z);
            horizontal = Vector3.MoveTowards(horizontal, desired, 22f * dt);
            _rb.linearVelocity = new Vector3(horizontal.x, Mathf.Max(v.y, -25f), horizontal.z);

            _hopTimer -= dt;
            if (_hopTimer <= 0f)
            {
                _hopTimer = Random.Range(0.7f, 1.6f);
                if (IsGrounded()) _rb.AddForce(Vector3.up * Random.Range(2.5f, 4.5f), ForceMode.VelocityChange);
            }
        }

        bool IsGrounded()
        {
            Vector3 origin = transform.position + Vector3.up * 0.6f;
            return Physics.Raycast(origin, Vector3.down, Radius + 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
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
        }

        /// <summary>Applies damage and a physics pop. Returns true when this hit killed the enemy.</summary>
        public bool TakeDamage(float damage, Vector3 direction, bool crit = false)
        {
            if (_dead) return false;
            Hp -= damage;
            if (_animator != null) _animator.SetTrigger("Hit");
            if (_rb != null)
                _rb.AddForce(direction.normalized * (crit ? 14f : 9f) + Vector3.up * (crit ? 6f : 4f), ForceMode.VelocityChange);
            if (Hp <= 0f)
            {
                _dead = true;
                Die(direction, crit);
                return true;
            }
            return false;
        }

        /// <summary>Runs exactly once: flashes the model, launches it as a tumbling corpse and pops the body.</summary>
        void Die(Vector3 direction, bool crit)
        {
            if (_model != null)
            {
                Renderer[] renderers = _model.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0) CombatFeedback.HitFlash(renderers, Color.white, 0.08f);
                if (_animator != null) _animator.SetBool("Dead", true);

                Vector3 impulse = direction.normalized * (crit ? 7f : 5f) + Vector3.up * (crit ? 6f : 4.5f);
                GameObject corpse = _model.gameObject;
                corpse.transform.SetParent(null, true);
                CombatFeedback.LaunchCorpse(corpse, impulse);
                _model = null;
            }
            else if (_animator != null)
            {
                _animator.SetBool("Dead", true);
            }

            Killed?.Invoke(this);

            if (_collider != null) _collider.enabled = false;
            if (_rb != null) _rb.isKinematic = true;
            Destroy(gameObject);
        }
    }
}
