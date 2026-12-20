using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Paid or gold chest. Paid chests ask the director to spend gold first via
    /// <see cref="SpendGoldRequested"/>; gold chests are free and flagged with
    /// <see cref="IsGold"/> so the director can pay out silver.
    /// </summary>
    public sealed class Chest : Interactable
    {
        public bool IsGold { get; private set; }
        public int Cost { get; private set; }

        /// <summary>Raised when a chest opens. Read IsGold/Cost to decide the payout.</summary>
        public static event System.Action<Chest> Opened;

        /// <summary>
        /// Ask the director to spend <c>Cost</c> gold. Return false to keep the
        /// chest closed. With no subscriber the chest opens for free.
        /// </summary>
        public static event System.Func<int, bool> SpendGoldRequested;

        public static Chest Create(Vector3 position, Transform parent, bool gold, int cost = 10)
        {
            var go = new GameObject(gold ? "GoldChest" : "PaidChest");
            go.transform.SetParent(parent, false);
            var chest = go.AddComponent<Chest>();
            chest.IsGold = gold;
            chest.Cost = gold ? 0 : Mathf.Max(0, cost);
            chest.Type = gold ? InteractableType.GoldChest : InteractableType.PaidChest;
            chest.PlaceAt(position);
            chest.Build();
            return chest;
        }

        void Build()
        {
            Color color = IsGold ? Palette.Amber : Palette.Violet;
            SpawnVisual("prop_chest", Vector3.zero, IsGold ? 1.15f : 1f, color,
                PrimitiveType.Cube, new Vector3(0.9f, 0.6f, 0.7f), 0.9f);
        }

        protected override void Tick(float dt)
        {
            if (Consumed || !PlayerNear(InteractRadius) || !InteractPressed()) return;

            if (Cost > 0 && SpendGoldRequested != null && !SpendGoldRequested(Cost))
            {
                Play("pickup", 0.2f);
                return;
            }

            MarkConsumed();
            Opened?.Invoke(this);
            Play("levelup", 0.6f);
            gameObject.SetActive(false);
        }
    }
}
