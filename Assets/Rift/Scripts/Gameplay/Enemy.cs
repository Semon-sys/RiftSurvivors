using System;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// A physics-driven enemy: Rigidbody collider, chases on the XZ plane, hops,
    /// and gets popped into the air by hits.
    /// </summary>
    public sealed class Enemy : MonoBehaviour
    {
        public EnemyKind Kind { get; private set; }
        public float Hp { get; private set; }
        public float MaxHp { get; private set; }
        public float Radius { get; private set; }
        public int XpValue { get; private set; }

        public event Action<Enemy> Killed;

        GameDirector _director;
        Transform _target;
        Transform _model;
        Material _mat;
        Color _color;
        Rigidbody _rb;
        float _speed;
        float _age;
        float _phase;
        float _hopTimer;
        float _shootTimer;
        float _flash;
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

            PrimitiveType type;
            float scale;
            float hp;
            float speed;
            int xp;
            switch (kind)
            {
                case EnemyKind.Swarm:
                    type = PrimitiveType.Sphere; _color = Palette.Cyan;
                    scale = 0.5f; hp = 1.2f; speed = 5.2f; xp = 1;
                    break;
                case EnemyKind.Brute:
                    type = PrimitiveType.Cube; _color = Palette.Violet;
                    scale = 1.5f; hp = 12f; speed = 1.8f; xp = 3;
                    break;
                case EnemyKind.Warden:
                    type = PrimitiveType.Sphere; _color = Palette.Amber;
                    scale = 2.4f; hp = 60f; speed = 1.5f; xp = 10;
                    break;
                default:
                    type = PrimitiveType.Capsule; _color = Palette.Magenta;
                    scale = 1f; hp = 3f; speed = 3.2f; xp = 1;
                    break;
            }

            MaxHp = Hp = hp * hpScale;
            Radius = scale * 0.5f;
            _speed = speed * speedScale;
            XpValue = xp;
            _shootTimer = 2f;
            _hopTimer = Random.Range(0.2f, 1f);

            _rb = gameObject.AddComponent<Rigidbody>();
            _rb.mass = kind == EnemyKind.Brute ? 3f : kind == EnemyKind.Warden ? 10f : 1f;
            _rb.linearDamping = 0.4f;
            _rb.angularDamping = 3f;

            switch (kind)
            {
                case EnemyKind.Swarm:
                {
                    var sphere = gameObject.AddComponent<SphereCollider>();
                    sphere.radius = 0.28f;
                    sphere.center = new Vector3(0f, scale * 0.5f, 0f);
                    break;
                }
                case EnemyKind.Brute:
                {
                    var box = gameObject.AddComponent<BoxCollider>();
                    box.size = Vector3.one * scale;
                    box.center = new Vector3(0f, scale * 0.5f, 0f);
                    break;
                }
                case EnemyKind.Warden:
                {
                    var sphere = gameObject.AddComponent<SphereCollider>();
                    sphere.radius = scale * 0.5f;
                    sphere.center = new Vector3(0f, scale * 0.5f, 0f);
                    break;
                }
                default:
                {
                    var capsule = gameObject.AddComponent<CapsuleCollider>();
                    capsule.height = scale * 2f;
                    capsule.radius = scale * 0.35f;
                    capsule.center = new Vector3(0f, scale, 0f);
                    break;
                }
            }

            _mat = PrimitiveFactory.Material(_color, 1.3f);
            GameObject body = GameObject.CreatePrimitive(type);
            body.name = "Body";
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, scale * 0.5f + 0.05f, 0f);
            body.transform.localScale = Vector3.one * scale;
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<MeshRenderer>().material = _mat;

            var modelGo = new GameObject("Model");
            modelGo.transform.SetParent(transform, false);
            _model = modelGo.transform;
            body.transform.SetParent(_model, true);
        }

        void Update()
        {
            if (_dead || _director == null || !_director.IsSimulating || _target == null) return;

            float dt = Time.deltaTime;
            _age += dt;

            if (_flash > 0f)
            {
                _flash -= dt;
                _mat.SetColor("_BaseColor", Color.white);
            }
            else
            {
                _mat.SetColor("_BaseColor", _color);
            }

            if (Kind == EnemyKind.Warden)
            {
                _shootTimer -= dt;
                if (_shootTimer <= 0f)
                {
                    _shootTimer = 3f;
                    _director.SpawnEnemyRing(transform.position + Vector3.up, 12);
                    _director.PlayAudio("explode", 0.3f, 0.2f);
                }
            }

            Vector3 to = _target.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                _model.rotation = Quaternion.Slerp(_model.rotation, Quaternion.LookRotation(to), 8f * dt);
            _model.localScale = Vector3.one * (1f + Mathf.Sin(_age * 6f + _phase) * 0.06f);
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
            return Physics.Raycast(origin, Vector3.down, Radius + 0.8f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Applies damage and a physics pop. Returns true when this hit killed the enemy.</summary>
        public bool TakeDamage(float damage, Vector3 direction, bool crit = false)
        {
            if (_dead) return false;
            Hp -= damage;
            _flash = 0.06f;
            if (_rb != null)
                _rb.AddForce(direction.normalized * (crit ? 14f : 9f) + Vector3.up * (crit ? 6f : 4f), ForceMode.VelocityChange);
            if (Hp <= 0f)
            {
                _dead = true;
                Killed?.Invoke(this);
                Destroy(gameObject);
                return true;
            }
            return false;
        }
    }
}
