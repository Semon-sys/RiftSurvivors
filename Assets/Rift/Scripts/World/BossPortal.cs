using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Boss gate. Pressing E activates it and raises a tall emissive pillar that
    /// is visible from across the arena. The director listens to
    /// <see cref="Activated"/> to start the boss encounter.
    /// </summary>
    public sealed class BossPortal : Interactable
    {
        public bool IsActive { get; private set; }

        /// <summary>Raised once when the portal is activated.</summary>
        public static event System.Action<BossPortal> Activated;

        GameObject _pillar;
        Transform _ring;

        public static BossPortal Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("BossPortal");
            go.transform.SetParent(parent, false);
            var portal = go.AddComponent<BossPortal>();
            portal.Type = InteractableType.BossPortal;
            portal.PlaceAt(position);
            portal.Build();
            return portal;
        }

        void Build()
        {
            InteractRadius = 2.6f;

            SpawnVisual("prop_boss_portal", Vector3.zero, 1f, Palette.Magenta,
                PrimitiveType.Cylinder, new Vector3(2f, 0.15f, 2f), 1.4f);

            GameObject ring = SpawnGlow(PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f),
                new Vector3(2.4f, 0.05f, 2.4f), Palette.Magenta, 2.6f);
            _ring = ring.transform;

            _pillar = SpawnGlow(PrimitiveType.Cylinder, new Vector3(0f, 18f, 0f),
                new Vector3(1.6f, 18f, 1.6f), Palette.Magenta, 2.2f);
            _pillar.SetActive(false);
        }

        protected override void Tick(float dt)
        {
            if (_ring != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.06f;
                Vector3 scale = _ring.localScale;
                _ring.localScale = new Vector3(2.4f * pulse, scale.y, 2.4f * pulse);
            }

            if (Consumed || !PlayerNear(InteractRadius) || !InteractPressed()) return;
            Activate();
        }

        void Activate()
        {
            MarkConsumed();
            IsActive = true;
            if (_pillar != null) _pillar.SetActive(true);
            Play("levelup", 0.8f);
            Activated?.Invoke(this);
        }

        public override void ResetInteractable()
        {
            base.ResetInteractable();
            IsActive = false;
            if (_pillar != null) _pillar.SetActive(false);
        }
    }
}
