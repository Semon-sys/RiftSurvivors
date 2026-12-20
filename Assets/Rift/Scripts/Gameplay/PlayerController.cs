using System;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftSurvivors.Gameplay
{
    /// <summary>Third-person survivor: camera-relative WASD, dash with i-frames, auto-fire handled by the director.</summary>
    public sealed class PlayerController : MonoBehaviour
    {
        public PlayerStats Stats { get; private set; }
        public int Hp { get; private set; }
        public int MaxHp => Stats.MaxHp;
        public bool IsInvulnerable => _invuln > 0f;
        public Transform Model => _model;

        public event Action<int, int> HpChanged;
        public event Action Died;

        GameDirector _director;
        CharacterController _cc;
        Transform _model;
        Transform _camera;
        Material _bodyMat;
        float _yVel;
        float _dashTimer;
        float _invuln;
        float _regenTimer;
        float _hurtFlash;
        bool _dead;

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
            Stats = new PlayerStats();
            Hp = Stats.MaxHp;

            _cc = gameObject.AddComponent<CharacterController>();
            _cc.height = 1.6f;
            _cc.radius = 0.4f;
            _cc.center = new Vector3(0f, 0.8f, 0f);

            var modelGo = new GameObject("Model");
            modelGo.transform.SetParent(transform, false);
            _model = modelGo.transform;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Hull";
            body.transform.SetParent(_model, false);
            body.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            body.transform.localScale = new Vector3(0.55f, 0.7f, 0.55f);
            Destroy(body.GetComponent<Collider>());
            _bodyMat = PrimitiveFactory.Material(Palette.Cyan, 1.4f);
            body.GetComponent<MeshRenderer>().material = _bodyMat;

            GameObject nose = PrimitiveFactory.Primitive(PrimitiveType.Cube, Vector3.zero, new Vector3(0.2f, 0.2f, 0.5f), Palette.Amber, 2f, _model);
            nose.transform.localPosition = new Vector3(0f, 0.8f, 0.55f);

            HpChanged?.Invoke(Hp, Stats.MaxHp);
        }

        void Update()
        {
            if (_dead || _director == null || !_director.IsSimulating) return;

            float dt = Time.deltaTime;
            Keyboard kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;

                _dashTimer -= dt;
                if ((kb.spaceKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame) && _dashTimer <= 0f)
                    Dash(input);
            }
            if (input.sqrMagnitude > 1f) input.Normalize();

            Vector3 camForward = Vector3.ProjectOnPlane(_camera.forward, Vector3.up).normalized;
            Vector3 camRight = Vector3.ProjectOnPlane(_camera.right, Vector3.up).normalized;
            Vector3 move = camForward * input.y + camRight * input.x;
            if (move.sqrMagnitude > 1f) move.Normalize();

            _yVel -= 25f * dt;
            if (_cc.isGrounded && _yVel < 0f) _yVel = -2f;
            _cc.Move((move * Stats.MoveSpeed + Vector3.up * _yVel) * dt);

            if (move.sqrMagnitude > 0.01f)
            {
                _model.rotation = Quaternion.Slerp(_model.rotation, Quaternion.LookRotation(move), 12f * dt);
            }

            Vector3 clamped = ClampToArena(transform.position);
            if (clamped != transform.position) transform.position = clamped;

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

            if (_hurtFlash > 0f)
            {
                _hurtFlash -= dt;
                _bodyMat.SetColor("_BaseColor", Color.white);
            }
            else
            {
                _bodyMat.SetColor("_BaseColor", Palette.Cyan);
            }

            _model.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 6f) * 0.05f, 0f);
            bool blink = _invuln > 0f && Mathf.Repeat(_invuln, 0.16f) < 0.08f;
            _model.gameObject.SetActive(!blink);
        }

        void Dash(Vector2 input)
        {
            Vector3 camForward = Vector3.ProjectOnPlane(_camera.forward, Vector3.up).normalized;
            Vector3 camRight = Vector3.ProjectOnPlane(_camera.right, Vector3.up).normalized;
            Vector3 dir = input.sqrMagnitude > 0.01f
                ? (camForward * input.y + camRight * input.x).normalized
                : _model.forward;
            _cc.Move(dir * 4f);
            _invuln = Mathf.Max(_invuln, 0.4f);
            _dashTimer = Stats.DashCooldown;
            _director.PlayAudio("dash", 0.6f);
            Juice.AddShake(0.08f);
        }

        Vector3 ClampToArena(Vector3 pos)
        {
            Vector3 flat = new Vector3(pos.x, 0f, pos.z);
            float radius = _director.ArenaRadius;
            if (flat.magnitude > radius)
            {
                flat = flat.normalized * radius;
                pos.x = flat.x;
                pos.z = flat.z;
            }
            return pos;
        }

        public void Damage(int amount, Vector3 source)
        {
            if (_dead || _invuln > 0f || amount <= 0) return;
            Hp = Mathf.Max(0, Hp - amount);
            _invuln = 1.2f;
            _hurtFlash = 0.15f;
            Vector3 push = transform.position - source;
            push.y = 0f;
            if (push.sqrMagnitude > 0.01f) _cc.Move(push.normalized * 0.8f);
            HpChanged?.Invoke(Hp, Stats.MaxHp);
            _director.OnPlayerDamaged(transform.position);
            if (Hp <= 0)
            {
                _dead = true;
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
