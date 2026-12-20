using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>A pot that breaks on E. Silver pots are rarer and flag better loot.</summary>
    public sealed class BreakablePot : Interactable
    {
        public bool IsSilver { get; private set; }

        /// <summary>Raised when a pot breaks. Read IsSilver to decide the payout.</summary>
        public static event System.Action<BreakablePot> Broken;

        GameObject _visual;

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
        }

        Color Tint => IsSilver ? new Color(0.8f, 0.9f, 1f) : Palette.Amber;

        protected override void Tick(float dt)
        {
            if (Consumed || !PlayerNear(InteractRadius) || !InteractPressed()) return;

            MarkConsumed();
            SpawnShards();
            Broken?.Invoke(this);
            Play("hit", 0.5f);
            if (_visual != null) _visual.SetActive(false);
        }

        void SpawnShards()
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = new Vector3(((i % 2) * 2 - 1) * 0.25f, 0.3f + i * 0.1f, ((i / 2) * 2 - 1) * 0.25f);
                GameObject shard = PrimitiveFactory.Primitive(PrimitiveType.Cube, transform.position + offset,
                    Vector3.one * 0.12f, Tint, 1.5f, transform);
                Destroy(shard, 1.5f);
            }
        }

        public override void ResetInteractable()
        {
            base.ResetInteractable();
            if (_visual != null) _visual.SetActive(true);
        }
    }
}
