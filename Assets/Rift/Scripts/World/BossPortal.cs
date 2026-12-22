using RiftSurvivors.Fx;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Boss gate. Pressing E activates it and raises a tall emissive pillar that
    /// is visible from across the arena. The director listens to
    /// <see cref="Activated"/> to start the boss encounter. Once every registered
    /// stage boss is dead a glowing Next-Stage Portal ring opens: standing inside
    /// it for <see cref="NextStageHold"/> seconds (or pressing E) raises
    /// <see cref="NextStageRequested"/>.
    /// </summary>
    public sealed class BossPortal : Interactable
    {
        public const float NextStageHold = 2f;
        public const float NextStageRadius = 3.4f;

        static readonly Color NextStageColor = new Color(1f, 0.78f, 0.15f);

        public bool IsActive { get; private set; }

        /// <summary>True once the Next-Stage Portal ring is visible and usable.</summary>
        public bool NextStageOpen => _nextStageOpen;

        /// <summary>Bosses registered for this stage fight.</summary>
        public int RegisteredBosses => _registeredBosses;

        /// <summary>Bosses reported dead through <see cref="NotifyStageBossDefeated"/>.</summary>
        public int DefeatedBosses => _defeatedBosses;

        /// <summary>Raised once when the portal is activated.</summary>
        public static event System.Action<BossPortal> Activated;

        /// <summary>Raised when the player leaves through the Next-Stage Portal.</summary>
        public static event System.Action NextStageRequested;

        GameObject _pillar;
        GameObject _beacon;
        Transform _ring;
        GameObject _nextRing;
        GameObject _nextPillar;
        int _registeredBosses = 1;
        int _defeatedBosses;
        bool _nextStageOpen;
        bool _nextStageRaised;
        float _insideTime;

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

            // Permanent sky beacon: a thin light column tall enough to read from
            // 300+ units away, so the boss plaza is a landmark on the 480 map.
            _beacon = SpawnGlow(PrimitiveType.Cylinder, new Vector3(0f, 26f, 0f),
                new Vector3(0.55f, 26f, 0.55f), Palette.Magenta, 2.8f);

            BuildNextStageVisuals();
        }

        void BuildNextStageVisuals()
        {
            _nextRing = SpawnGlow(PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0f),
                new Vector3(NextStageRadius * 2f, 0.06f, NextStageRadius * 2f), NextStageColor, 3.6f);
            _nextPillar = SpawnGlow(PrimitiveType.Cylinder, new Vector3(0f, 9f, 0f),
                new Vector3(1.1f, 9f, 1.1f), NextStageColor, 2.8f);
            _nextRing.SetActive(false);
            _nextPillar.SetActive(false);
        }

        /// <summary>Registers bosses that must die before the Next-Stage Portal opens (default one).</summary>
        public void RegisterStageBoss(int count = 1)
        {
            _registeredBosses += Mathf.Max(0, count);
        }

        /// <summary>Called by the director each time a stage boss dies.</summary>
        public void NotifyStageBossDefeated()
        {
            _defeatedBosses++;
            if (!_nextStageOpen && _defeatedBosses >= Mathf.Max(1, _registeredBosses))
                OpenNextStage();
        }

        void OpenNextStage()
        {
            _nextStageOpen = true;
            _insideTime = 0f;
            if (_nextRing != null) _nextRing.SetActive(true);
            if (_nextPillar != null) _nextPillar.SetActive(true);
            Play("sfx_portal_activate", 0.9f);
        }

        protected override void Tick(float dt)
        {
            PulseVisuals();

            if (_nextStageOpen && !_nextStageRaised && PlayerNear(NextStageRadius))
            {
                if (InteractPressed())
                {
                    RaiseNextStage();
                    return;
                }

                _insideTime += dt;
                if (_insideTime >= NextStageHold) RaiseNextStage();
            }
            else if (_insideTime > 0f)
            {
                _insideTime = 0f;
            }

            if (Consumed || !PlayerNear(InteractRadius) || !InteractPressed()) return;
            Activate();
        }

        void PulseVisuals()
        {
            if (_ring != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.06f;
                Vector3 scale = _ring.localScale;
                _ring.localScale = new Vector3(2.4f * pulse, scale.y, 2.4f * pulse);
            }

            if (_beacon != null)
            {
                float beaconPulse = 1f + Mathf.Sin(Time.time * 2.2f) * 0.10f;
                _beacon.transform.localScale = new Vector3(0.55f * beaconPulse, 26f, 0.55f * beaconPulse);
            }

            if (!_nextStageOpen || _nextRing == null) return;
            float nextPulse = 1f + Mathf.Sin(Time.time * 6f) * 0.08f;
            Vector3 nextScale = _nextRing.transform.localScale;
            _nextRing.transform.localScale = new Vector3(NextStageRadius * 2f * nextPulse, nextScale.y, NextStageRadius * 2f * nextPulse);
            if (_nextPillar != null) _nextPillar.transform.Rotate(Vector3.up, 60f * Time.deltaTime, Space.World);
        }

        void RaiseNextStage()
        {
            _nextStageRaised = true;
            _insideTime = 0f;
            Play("levelup", 0.9f);
            NextStageRequested?.Invoke();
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
            _registeredBosses = 1;
            _defeatedBosses = 0;
            _nextStageOpen = false;
            _nextStageRaised = false;
            _insideTime = 0f;
            if (_pillar != null) _pillar.SetActive(false);
            if (_nextRing != null) _nextRing.SetActive(false);
            if (_nextPillar != null) _nextPillar.SetActive(false);
        }
    }
}
