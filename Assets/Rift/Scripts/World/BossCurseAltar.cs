using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Optional boss curse: every use queues one extra boss copy for the next
    /// boss fight. The director consumes the queue when it spawns the boss.
    /// </summary>
    public sealed class BossCurseAltar : Interactable
    {
        public static int PendingBossCopies { get; private set; }

        /// <summary>Raised with the new pending count whenever it changes.</summary>
        public static event System.Action<int> BossCopiesChanged;

        GameObject _glow;

        public static BossCurseAltar Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("BossCurseAltar");
            go.transform.SetParent(parent, false);
            var altar = go.AddComponent<BossCurseAltar>();
            altar.Type = InteractableType.BossCurseAltar;
            altar.PlaceAt(position);
            altar.Build();
            return altar;
        }

        void Build()
        {
            SpawnVisual("prop_shrine_curse", Vector3.zero, 1f, Palette.Magenta,
                PrimitiveType.Cube, new Vector3(1.2f, 1.4f, 1.2f), 1.1f);
            _glow = SpawnGlow(PrimitiveType.Cube, new Vector3(0f, 1.8f, 0f),
                new Vector3(0.5f, 0.5f, 0.5f), Palette.Magenta, 3f);
        }

        protected override void Tick(float dt)
        {
            if (Consumed) return;
            if (!PlayerNear(InteractRadius) || !InteractPressed()) return;

            MarkConsumed();
            PendingBossCopies++;
            BossCopiesChanged?.Invoke(PendingBossCopies);
            Play("levelup", 0.8f);
            if (_glow != null) _glow.SetActive(false);
        }

        /// <summary>Returns and clears the queued copies when the boss actually spawns.</summary>
        public static int ConsumePendingCopies()
        {
            int copies = PendingBossCopies;
            PendingBossCopies = 0;
            BossCopiesChanged?.Invoke(PendingBossCopies);
            return copies;
        }

        /// <summary>Clears the queue, e.g. when a new run starts.</summary>
        public static void ResetPendingCopies()
        {
            PendingBossCopies = 0;
            BossCopiesChanged?.Invoke(PendingBossCopies);
        }

        public override void ResetInteractable()
        {
            base.ResetInteractable();
            if (_glow != null) _glow.SetActive(true);
        }
    }
}
