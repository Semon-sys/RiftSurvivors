using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>Copies the last item the player picked up. One use per station.</summary>
    public sealed class DuplicatorStation : Interactable
    {
        /// <summary>Raised with the item that was duplicated.</summary>
        public static event System.Action<ItemDefinition> ItemDuplicated;

        public static DuplicatorStation Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("DuplicatorStation");
            go.transform.SetParent(parent, false);
            var station = go.AddComponent<DuplicatorStation>();
            station.Type = InteractableType.DuplicatorStation;
            station.PlaceAt(position);
            station.Build();
            return station;
        }

        void Build()
        {
            SpawnVisual("prop_duplicator", Vector3.zero, 1f, Palette.Violet,
                PrimitiveType.Cylinder, new Vector3(1.6f, 0.3f, 1.6f), 1.2f);
            SpawnGlow(PrimitiveType.Cube, new Vector3(0f, 1.1f, 0f), Vector3.one * 0.7f, Palette.Violet, 2.4f);
        }

        protected override void Tick(float dt)
        {
            if (Consumed || !PlayerNear(InteractRadius) || !InteractPressed()) return;

            PlayerController player = Director.Player;
            if (player == null || player.Items.Count == 0) return;

            ItemDefinition item = player.Items[player.Items.Count - 1];
            MarkConsumed();
            player.AddItem(item);
            // AddItem recomputes the pipeline, dropping the run-only layers: rebuild them.
            GameDirector.I?.RebuildRunStats();
            ItemDuplicated?.Invoke(item);
            Play("levelup", 0.7f);
            gameObject.SetActive(false);
        }
    }
}
