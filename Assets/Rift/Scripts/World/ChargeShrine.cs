using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// A shrine that fills while the player stands inside it. When full it grants
    /// a reward through <see cref="RiftSurvivors.Gameplay.GameDirector.GrantShrineReward"/>.
    /// Golden shrines are 10% of spawns, bigger and brighter, and are flagged so a
    /// later system can roll the legendary pool.
    /// </summary>
    public sealed class ChargeShrine : Interactable
    {
        public const float GoldenChance = 0.1f;
        public const float ChargeSeconds = 4f;
        public const float ChargeRadius = 1.8f;

        public bool IsGolden { get; private set; }
        public float ChargeProgress { get; private set; }
        public bool IsCharging { get; private set; }

        /// <summary>Raised after the reward is granted; <see cref="IsGolden"/> marks the legendary pool.</summary>
        public static event System.Action<ChargeShrine> Charged;

        Transform _crystal;
        GameObject _ring;
        Vector3 _ringScale;
        float _spin;

        public static ChargeShrine Create(Vector3 position, Transform parent, bool golden = false)
        {
            var go = new GameObject(golden ? "GoldenChargeShrine" : "ChargeShrine");
            go.transform.SetParent(parent, false);
            var shrine = go.AddComponent<ChargeShrine>();
            shrine.IsGolden = golden;
            shrine.Type = golden ? InteractableType.GoldenChargeShrine : InteractableType.ChargeShrine;
            shrine.PlaceAt(position);
            shrine.Build();
            return shrine;
        }

        void Build()
        {
            float scale = IsGolden ? 1.35f : 1f;
            Color color = IsGolden ? Palette.Amber : Palette.Cyan;
            InteractRadius = ChargeRadius + 0.5f;

            SpawnVisual("prop_shrine_charge", Vector3.zero, scale, color,
                PrimitiveType.Cylinder, new Vector3(1.4f, 0.35f, 1.4f) * scale, 1.2f);

            _ring = SpawnGlow(PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f),
                new Vector3(1.8f, 0.025f, 1.8f) * scale, color, IsGolden ? 3f : 2.2f);
            _ringScale = _ring.transform.localScale;

            GameObject crystal = SpawnGlow(PrimitiveType.Cube, new Vector3(0f, 1.6f * scale, 0f),
                Vector3.one * 0.45f * scale, color, IsGolden ? 3.6f : 2.8f);
            crystal.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            _crystal = crystal.transform;

            var trigger = gameObject.AddComponent<CapsuleCollider>();
            trigger.isTrigger = true;
            trigger.radius = ChargeRadius;
            trigger.height = 4f;
            trigger.center = new Vector3(0f, 2f, 0f);
        }

        protected override void Tick(float dt)
        {
            if (Consumed) return;

            _spin += dt * (IsCharging ? 220f : 60f);
            if (_crystal != null) _crystal.localRotation = Quaternion.Euler(0f, _spin, 0f);

            IsCharging = PlayerNear(ChargeRadius);
            if (IsCharging)
            {
                ChargeProgress = Mathf.Min(1f, ChargeProgress + dt / ChargeSeconds);
                if (ChargeProgress >= 1f)
                {
                    Complete();
                    return;
                }
            }
            UpdateRing();
        }

        void UpdateRing()
        {
            if (_ring == null) return;
            float fill = Mathf.Lerp(0.18f, 1f, ChargeProgress);
            float pulse = 1f + Mathf.Sin(Time.time * 8f) * 0.04f * (IsCharging ? 1f : 0.3f);
            _ring.transform.localScale = new Vector3(_ringScale.x * fill * pulse, _ringScale.y, _ringScale.z * fill * pulse);
        }

        void Complete()
        {
            ChargeProgress = 1f;
            IsCharging = false;
            UpdateRing();
            MarkConsumed();
            Director?.GrantShrineReward(transform.position);
            Play("levelup", 0.8f);
            Charged?.Invoke(this);
            gameObject.SetActive(false);
        }

        public override void ResetInteractable()
        {
            base.ResetInteractable();
            ChargeProgress = 0f;
            IsCharging = false;
            UpdateRing();
        }
    }
}
