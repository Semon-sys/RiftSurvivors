using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Trade shrine: using it asks for more difficulty and pays gold. The
    /// director owns the numbers, so both requests are raised as events.
    /// </summary>
    public sealed class GreedShrine : Interactable
    {
        public const float DifficultyStep = 0.05f;
        public const int SilverReward = 12;
        public const int GoldReward = 12;
        public const int GoldPerStage = 6;

        /// <summary>
        /// Extra stages cleared, used to scale the gold payout. The director can
        /// raise it as stages advance; it stays 0 until something does.
        /// </summary>
        public static int StageScale;

        /// <summary>Raised when the player accepts the bargain; subscribe to call GameDirector.AddDifficulty.</summary>
        public static event System.Action<float> DifficultyRequested;

        /// <summary>Legacy silver request, kept for compatibility. The shrine pays gold now and never raises it.</summary>
        public static event System.Action<Vector3, int> SilverRequested;

        /// <summary>Raised with the gold amount the player earned from the bargain.</summary>
        public static event System.Action<int> GoldRequested;

        /// <summary>Legacy silver value, kept for compatibility.</summary>
        public int Silver => SilverReward;

        /// <summary>Gold paid by this shrine: base reward plus stage scaling.</summary>
        public int Gold => GoldReward + Mathf.Max(0, StageScale) * GoldPerStage;

        Transform _crystal;
        GameObject _glow;

        public static GreedShrine Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("GreedShrine");
            go.transform.SetParent(parent, false);
            var shrine = go.AddComponent<GreedShrine>();
            shrine.Type = InteractableType.GreedShrine;
            shrine.PlaceAt(position);
            shrine.Build();
            return shrine;
        }

        void Build()
        {
            SpawnVisual("prop_shrine_greed", Vector3.zero, 1f, Palette.Lime,
                PrimitiveType.Cylinder, new Vector3(1.4f, 0.35f, 1.4f), 1.1f);
            _glow = SpawnGlow(PrimitiveType.Sphere, new Vector3(0f, 1.2f, 0f), Vector3.one * 0.9f, Palette.Lime, 2.4f);
            _crystal = _glow.transform;
        }

        protected override void Tick(float dt)
        {
            if (Consumed) return;
            if (_crystal != null) _crystal.Rotate(Vector3.up, 90f * dt, Space.World);
            if (!PlayerNear(InteractRadius) || !InteractPressed()) return;

            MarkConsumed();
            DifficultyRequested?.Invoke(DifficultyStep);
            GoldRequested?.Invoke(Gold);
            SpawnGold();
            Play("pickup", 0.7f);
            if (_glow != null) _glow.SetActive(false);
        }

        void SpawnGold()
        {
            Color gold = new Color(1f, 0.78f, 0.2f);
            for (int i = 0; i < 5; i++)
            {
                float angle = i / 5f * Mathf.PI * 2f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0.4f + i * 0.15f, Mathf.Sin(angle)) * 0.8f;
                GameObject shard = PrimitiveFactory.Primitive(PrimitiveType.Sphere, transform.position + offset,
                    Vector3.one * 0.16f, gold, 2.5f, transform);
                Destroy(shard, 2.5f);
            }
        }

        public override void ResetInteractable()
        {
            base.ResetInteractable();
            if (_glow != null) _glow.SetActive(true);
        }
    }
}
