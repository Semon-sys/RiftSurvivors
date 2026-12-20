using System;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RiftSurvivors.Gameplay
{
    /// <summary>A 3D enemy built from a primitive. Chases the player on the XZ plane.</summary>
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
        float _speed;
        float _age;
        float _phase;
        float _shootTimer;
        float _flash;
        Vector3 _knock;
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

            _mat = PrimitiveFactory.Material(_color, 1.3f);
            GameObject body = GameObject.CreatePrimitive(type);
            body.name = "Body";
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, scale * 0.5f + 0.05f, 0f);
            body.transform.localScale = Vector3.one * scale;
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<MeshRenderer>().material = _mat;
            _model = body.transform;
        }

        void Update()
        {
            if (_dead || _director == null || !_director.IsSimulating || _target == null) return;

            float dt = Time.deltaTime;
            _age += dt;

            Vector3 to = _target.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 dir = dist > 0.01f ? to / dist : Vector3.forward;
            Vector3 vel = dir * _speed;

            if (Kind == EnemyKind.Swarm)
            {
                Vector3 perp = Vector3.Cross(Vector3.up, dir);
                vel += perp * (Mathf.Sin(_age * 7f + _phase) * 1.6f);
            }
            else if (Kind == EnemyKind.Warden)
            {
                if (dist > 8f) vel = dir * _speed;
                else if (dist < 5f) vel = -dir * _speed * 0.8f;
                else vel = Vector3.Cross(Vector3.up, dir) * _speed;
                _shootTimer -= dt;
                if (_shootTimer <= 0f)
                {
                    _shootTimer = 3f;
                    _director.SpawnEnemyRing(transform.position, 12);
                    _director.PlayAudio("explode", 0.3f, 0.2f);
                }
            }

            _knock = Vector3.MoveTowards(_knock, Vector3.zero, 25f * dt);
            transform.position += (vel + _knock) * dt;
            transform.position = RiftSurvivors.Visuals.TerrainField.Snap(transform.position);

            if (_model != null)
            {
                _model.Rotate(Vector3.up, 90f * dt, Space.World);
                _model.localPosition = new Vector3(0f, _model.localPosition.y + Mathf.Sin(_age * 4f + _phase) * 0.002f, 0f);
            }

            if (_flash > 0f)
            {
                _flash -= dt;
                _mat.SetColor("_BaseColor", Color.white);
            }
            else
            {
                _mat.SetColor("_BaseColor", _color);
            }
        }

        /// <summary>Applies damage. Returns true when this hit killed the enemy.</summary>
        public bool TakeDamage(float damage, Vector3 direction, bool crit = false)
        {
            if (_dead) return false;
            Hp -= damage;
            _flash = 0.06f;
            _knock += direction.normalized * (crit ? 4f : 2f);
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
