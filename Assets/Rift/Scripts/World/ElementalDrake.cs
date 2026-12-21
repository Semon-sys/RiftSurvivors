using RiftSurvivors.Gameplay;
using RiftSurvivors.Visuals;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>The four elemental drake flavours; <c>Gameplay/DrakeDirector</c> reacts to each on death.</summary>
    public enum DrakeType
    {
        Ember,
        Tide,
        Terra,
        Storm
    }

    /// <summary>
    /// A large neutral boss-like creature guarding an elemental site. It wakes
    /// when the player comes close, circles into range and pulses a projectile
    /// ring. On death it raises <see cref="DrakeSlain"/> with its type and world
    /// position and pays out gold.
    /// </summary>
    public sealed class ElementalDrake : WorldObjective
    {
        public const float BodyRadius = 1.2f;
        public const float AggroRadius = 14f;
        public const float RingInterval = 3.5f;
        public const int RingProjectiles = 10;
        public const float MaxHpBase = 90f;
        public const int GoldReward = 40;

        /// <summary>Element of this drake (named Element so it does not hide <see cref="Interactable.Type"/>).</summary>
        public DrakeType Element { get; private set; }
        public float Hp { get; private set; }
        public float MaxHp { get; private set; }
        public bool IsSlain { get; private set; }
        public bool IsAwake => _awake;

        /// <summary>Raised on death: drake type and the world position where it died.</summary>
        public static event System.Action<DrakeType, Vector3> DrakeSlain;

        Transform _body;
        Vector3 _bodyBaseScale;
        GameObject _ring;
        float _ringBaseWidth;
        float _ringTimer = 2f;
        float _bob;
        float _pop;
        bool _awake;

        public static ElementalDrake Create(Vector3 position, Transform parent, DrakeType type)
        {
            var go = new GameObject("ElementalDrake_" + type);
            go.transform.SetParent(parent, false);
            var drake = go.AddComponent<ElementalDrake>();
            drake.Element = type;
            drake.MaxHp = drake.Hp = MaxHpBase;
            drake.PlaceAt(position);
            drake.Build();
            return drake;
        }

        /// <summary>Element colour shared by the body, ring and the DrakeDirector map change.</summary>
        public static Color TintFor(DrakeType type) => type switch
        {
            DrakeType.Ember => new Color(1f, 0.35f, 0.12f),
            DrakeType.Tide => new Color(0.15f, 0.55f, 1f),
            DrakeType.Terra => new Color(0.35f, 0.9f, 0.35f),
            _ => new Color(0.65f, 0.35f, 1f)
        };

        void Build()
        {
            Color tint = TintFor(Element);
            InteractRadius = BodyRadius + 1.5f;

            GameObject body = SpawnVisual("enemy_miniboss", Vector3.zero, 1.5f, tint,
                PrimitiveType.Capsule, new Vector3(1.6f, 2.2f, 1.6f), 1.3f);
            _body = body.transform;
            _bodyBaseScale = _body.localScale;

            ObjectiveVisuals.Primitive(PrimitiveType.Cube, transform.position + new Vector3(-1.15f, 1.5f, 0f),
                new Vector3(1.7f, 0.12f, 0.9f), tint, 1.8f, transform);
            ObjectiveVisuals.Primitive(PrimitiveType.Cube, transform.position + new Vector3(1.15f, 1.5f, 0f),
                new Vector3(1.7f, 0.12f, 0.9f), tint, 1.8f, transform);
            ObjectiveVisuals.Primitive(PrimitiveType.Sphere, transform.position + new Vector3(0f, 2.05f, 0.55f),
                Vector3.one * 0.55f, tint, 2.6f, transform);

            _ring = ObjectiveVisuals.Primitive(PrimitiveType.Cylinder, transform.position + new Vector3(0f, 0.05f, 0f),
                new Vector3(7f, 0.03f, 7f), tint, 2.4f, transform);
            _ringBaseWidth = 7f;
        }

        protected override void OnObjectiveTick(float dt)
        {
            if (IsSlain) return;

            _bob += dt;
            _pop = Mathf.Max(0f, _pop - dt * 5f);
            if (_body != null)
            {
                _body.localPosition = Vector3.up * (Mathf.Sin(_bob * 1.6f) * 0.15f);
                _body.localScale = _bodyBaseScale * (1f + _pop * 0.15f);
            }
            if (_ring != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 3f) * 0.05f;
                _ring.transform.localScale = new Vector3(_ringBaseWidth * pulse, 0.03f, _ringBaseWidth * pulse);
            }

            PlayerController player = Director != null ? Director.Player : null;
            if (player == null) return;

            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float distance = to.magnitude;

            if (!_awake && distance <= AggroRadius) _awake = true;
            if (!_awake) return;

            if (distance > 5f)
                transform.position = TerrainField.Snap(transform.position + to.normalized * (1.6f * dt));
            else if (distance < 2.6f)
                transform.position = TerrainField.Snap(transform.position - to.normalized * (1.2f * dt));

            _ringTimer -= dt;
            if (_ringTimer > 0f) return;
            _ringTimer = RingInterval;
            RingAttack();
        }

        void RingAttack()
        {
            Play("explode", 0.6f);
            ObjectiveVisuals.Nova(transform.position, 6f, TintFor(Element));
            if (Director != null) Director.SpawnEnemyRing(transform.position + Vector3.up, RingProjectiles);
        }

        protected override void OnObjectiveHit(Vector3 origin, float radius, float damage)
        {
            if (IsSlain) return;
            Vector3 to = transform.position - origin;
            to.y = 0f;
            float reach = radius + BodyRadius;
            if (to.sqrMagnitude > reach * reach) return;
            TakeDamage(damage, to.normalized);
        }

        /// <summary>Applies damage; wakes the drake and slays it at 0 HP.</summary>
        public void TakeDamage(float damage, Vector3 from)
        {
            if (IsSlain) return;
            Hp -= Mathf.Max(0f, damage);
            _awake = true;
            _pop = 1f;
            ObjectiveVisuals.Impact(transform.position + Vector3.up * 1.5f, TintFor(Element), 1.2f);
            if (Hp > 0f) return;
            Slay();
        }

        void Slay()
        {
            IsSlain = true;
            Hp = 0f;
            Vector3 pos = transform.position;
            Color tint = TintFor(Element);

            Play("explode", 0.9f);
            ObjectiveVisuals.Nova(pos, 5f, tint);

            GameDirector director = Director;
            if (director != null)
            {
                director.AddGold(GoldReward);
                PowerupPickup.Create(pos + Vector3.right * 1.6f, transform.parent, PowerupType.Rage);
            }

            DrakeSlain?.Invoke(Element, pos);
            gameObject.SetActive(false);
        }
    }
}
