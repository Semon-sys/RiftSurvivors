using System.Collections.Generic;
using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// A pot that cracks as it takes hits and bursts into shards when it breaks.
    /// Silver pots are rarer and flag better loot; the director pays out from
    /// <see cref="Broken"/> (gold/XP for normal pots, silver for silver pots).
    /// </summary>
    public sealed class BreakablePot : Interactable
    {
        public const int NormalHits = 2;
        public const int SilverHits = 3;

        public bool IsSilver { get; private set; }

        /// <summary>Hits taken so far; a crack line is added after each one.</summary>
        public int HitsTaken { get; private set; }

        /// <summary>Hits this pot survives before it breaks.</summary>
        public int MaxHits => IsSilver ? SilverHits : NormalHits;

        /// <summary>Raised when a pot breaks. Read IsSilver to decide the payout.</summary>
        public static event System.Action<BreakablePot> Broken;

        struct ShardState
        {
            public GameObject Object;
            public Vector3 Velocity;
            public Vector3 Spin;
            public Vector3 StartScale;
            public float Age;
            public float Life;
        }

        readonly List<ShardState> _shards = new List<ShardState>();

        GameObject _visual;
        Vector3 _visualScale = Vector3.one;
        Transform _crackRoot;
        int _crackIndex;
        float _hitPop;

        public static BreakablePot Create(Vector3 position, Transform parent, bool silver = false)
        {
            var go = new GameObject(silver ? "SilverPot" : "NormalPot");
            go.transform.SetParent(parent, false);
            var pot = go.AddComponent<BreakablePot>();
            pot.IsSilver = silver;
            pot.Type = silver ? InteractableType.SilverPot : InteractableType.NormalPot;
            pot.PlaceAt(position);
            pot.Build();
            return pot;
        }

        void Build()
        {
            _visual = SpawnVisual(IsSilver ? "prop_pot_silver" : "prop_pot_normal", Vector3.zero, 1f, Tint,
                PrimitiveType.Sphere, new Vector3(0.6f, 0.8f, 0.6f), 0.8f);
            if (_visual != null) _visualScale = _visual.transform.localScale;

            var cracks = new GameObject("Cracks");
            cracks.transform.SetParent(transform, false);
            _crackRoot = cracks.transform;
        }

        Color Tint => IsSilver ? new Color(0.8f, 0.9f, 1f) : Palette.Amber;

        protected override void Tick(float dt)
        {
            if (Consumed || !PlayerNear(InteractRadius) || !InteractPressed()) return;
            TakeHit();
        }

        protected override void Update()
        {
            base.Update();
            AnimateShards(Time.deltaTime);
            AnimateHitPop(Time.deltaTime);
        }

        /// <summary>Applies one or more hits. The pot breaks once <see cref="MaxHits"/> is reached.</summary>
        public void TakeHit(int amount = 1)
        {
            if (Consumed || amount <= 0) return;

            HitsTaken = Mathf.Min(MaxHits, HitsTaken + amount);
            AddCracks();
            _hitPop = 1f;

            if (HitsTaken < MaxHits)
            {
                Play("hit", 0.25f);
                return;
            }
            Break();
        }

        void Break()
        {
            MarkConsumed();
            SpawnShards();
            Broken?.Invoke(this);
            Play("hit", 0.5f);
            if (_visual != null) _visual.SetActive(false);
            if (_crackRoot != null) _crackRoot.gameObject.SetActive(false);
        }

        // -------------------------------------------------------------- cracks

        void AddCracks()
        {
            if (_crackRoot == null) return;
            int cracks = IsSilver ? 2 : 3;
            for (int i = 0; i < cracks; i++) SpawnCrack(_crackIndex++);
        }

        void SpawnCrack(int index)
        {
            float yaw = index * 2.39996f; // golden angle spreads cracks around the pot
            Vector3 outward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Color crackColor = IsSilver ? new Color(0.65f, 0.82f, 1f) : new Color(0.12f, 0.07f, 0.04f);
            float emission = IsSilver ? 1.4f : 0.25f;

            for (int i = 0; i < 3; i++)
            {
                float height = 0.2f + i * 0.13f + index % 3 * 0.03f;
                float wobble = Mathf.Sin(index * 1.7f + i * 2.1f) * 0.05f;
                Vector3 position = transform.position + outward * (0.26f + wobble) + Vector3.up * height;
                GameObject segment = PrimitiveFactory.Primitive(PrimitiveType.Cube, position,
                    new Vector3(0.04f, 0.14f, 0.025f), crackColor, emission, _crackRoot);
                segment.transform.localRotation =
                    Quaternion.LookRotation(outward) * Quaternion.Euler(0f, 0f, (i - 1) * 22f);
            }
        }

        // -------------------------------------------------------------- shards

        void SpawnShards()
        {
            int count = IsSilver ? 12 : 9;
            for (int i = 0; i < count; i++)
            {
                float angle = i / (float)count * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 scale = Vector3.one * (0.08f + i % 3 * 0.035f);
                Vector3 position = transform.position + outward * 0.18f + Vector3.up * (0.35f + i % 4 * 0.08f);

                GameObject shard = PrimitiveFactory.Primitive(PrimitiveType.Cube, position, scale, Tint, 1.6f, transform);
                _shards.Add(new ShardState
                {
                    Object = shard,
                    Velocity = outward * (1.6f + i % 4 * 0.4f) + Vector3.up * (2.4f + i % 5 * 0.35f),
                    Spin = new Vector3(i % 5 * 70f - 140f, i % 7 * 55f, i % 3 * 110f),
                    StartScale = scale,
                    Age = 0f,
                    Life = 1.1f
                });
            }
        }

        void AnimateShards(float dt)
        {
            for (int i = _shards.Count - 1; i >= 0; i--)
            {
                ShardState shard = _shards[i];
                shard.Age += dt;
                if (shard.Object == null || shard.Age >= shard.Life)
                {
                    DestroyObject(shard.Object);
                    _shards.RemoveAt(i);
                    continue;
                }

                shard.Velocity += Vector3.down * (10f * dt);
                shard.Object.transform.position += shard.Velocity * dt;
                shard.Object.transform.Rotate(shard.Spin * dt, Space.World);
                float t = shard.Age / shard.Life;
                shard.Object.transform.localScale = Vector3.Lerp(shard.StartScale, Vector3.zero, t * t);
                _shards[i] = shard;
            }
        }

        void AnimateHitPop(float dt)
        {
            if (_hitPop <= 0f) return;
            _hitPop = Mathf.Max(0f, _hitPop - dt * 4f);
            if (_visual != null && _visual.activeSelf)
                _visual.transform.localScale = _visualScale * (1f + _hitPop * 0.18f);
        }

        static void DestroyObject(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        public override void ResetInteractable()
        {
            base.ResetInteractable();
            HitsTaken = 0;
            _crackIndex = 0;
            _hitPop = 0f;

            for (int i = _shards.Count - 1; i >= 0; i--)
            {
                DestroyObject(_shards[i].Object);
                _shards.RemoveAt(i);
            }

            if (_crackRoot != null)
            {
                _crackRoot.gameObject.SetActive(true);
                for (int i = _crackRoot.childCount - 1; i >= 0; i--)
                    DestroyObject(_crackRoot.GetChild(i).gameObject);
            }

            if (_visual != null)
            {
                _visual.SetActive(true);
                _visual.transform.localScale = _visualScale;
            }
        }
    }
}
