using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>Moai statue that hands out one random item when used.</summary>
    public sealed class ItemStatue : Interactable
    {
        /// <summary>Raised with the item the statue granted.</summary>
        public static event System.Action<ItemDefinition> ItemGranted;

        public static ItemStatue Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("ItemStatue");
            go.transform.SetParent(parent, false);
            var statue = go.AddComponent<ItemStatue>();
            statue.Type = InteractableType.ItemStatue;
            statue.PlaceAt(position);
            statue.Build();
            return statue;
        }

        void Build()
        {
            SpawnVisual("prop_statue_moai", Vector3.zero, 1f, Palette.Amber,
                PrimitiveType.Cube, new Vector3(1.1f, 2f, 1.1f), 0.9f);
            SpawnGlow(PrimitiveType.Sphere, new Vector3(0f, 2.1f, 0f), Vector3.one * 0.35f, Palette.Amber, 2.5f);
        }

        protected override void Tick(float dt)
        {
            if (Consumed || !PlayerNear(InteractRadius) || !InteractPressed()) return;

            PlayerController player = Director.Player;
            if (player == null || ItemDatabase.All.Count == 0) return;

            ItemDefinition item = ItemDatabase.All[UnityEngine.Random.Range(0, ItemDatabase.All.Count)];
            MarkConsumed();
            player.AddItem(item);
            // AddItem recomputes the pipeline, dropping the run-only layers: rebuild them.
            GameDirector.I?.RebuildRunStats();
            ItemGranted?.Invoke(item);
            Play("levelup", 0.7f);
            gameObject.SetActive(false);
        }
    }
}
