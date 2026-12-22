using RiftSurvivors.World;
using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Drives the charge aura of one <see cref="ChargeShrine"/> and fires the single release burst
    /// when it completes. Added at runtime by <see cref="RiftVfxBootstrap"/>; the shrine is untouched.
    /// </summary>
    public sealed class ShrineVfxBinder : MonoBehaviour
    {
        ChargeShrine _shrine;
        ChargeFx _aura;

        public static ShrineVfxBinder Attach(ChargeShrine shrine)
        {
            if (shrine == null) return null;
            ShrineVfxBinder binder = shrine.gameObject.GetComponent<ShrineVfxBinder>();
            if (binder == null) binder = shrine.gameObject.AddComponent<ShrineVfxBinder>();
            binder.Bind(shrine);
            return binder;
        }

        void Bind(ChargeShrine shrine)
        {
            _shrine = shrine;
            if (_aura == null)
                _aura = ChargeFx.Create(shrine.transform.position, ColorFor(shrine));
            _aura.transform.SetParent(shrine.transform, true);
        }

        static Color ColorFor(ChargeShrine shrine)
        {
            return shrine.IsGolden ? Palette.Amber : Palette.Cyan;
        }

        void OnEnable()
        {
            ChargeShrine.Charged += OnCharged;
        }

        void OnDisable()
        {
            ChargeShrine.Charged -= OnCharged;
        }

        void OnDestroy()
        {
            if (_aura != null) Destroy(_aura.gameObject);
        }

        void Update()
        {
            if (_shrine == null || _aura == null) return;
            _aura.SetProgress(_shrine.IsCharging ? _shrine.ChargeProgress : 0f);
        }

        void OnCharged(ChargeShrine shrine)
        {
            if (shrine != _shrine) return;
            if (_aura != null) _aura.SetProgress(0f);
            Color color = ColorFor(shrine);
            Vector3 position = shrine.transform.position;
            CombatFx.SpawnNova(position, 2f, color);
            CombatFx.SpawnImpact(position + Vector3.up * 1.6f, color, 1.5f);
        }
    }
}
