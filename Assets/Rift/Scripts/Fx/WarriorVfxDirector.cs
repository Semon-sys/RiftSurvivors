using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Watches the player's public state and fires the warrior's personal effects: hurt rim,
    /// dash shield, heals and the death burst. Attached at runtime by <see cref="RiftVfxBootstrap"/>
    /// so no gameplay file is edited.
    /// </summary>
    public sealed class WarriorVfxDirector : MonoBehaviour
    {
        PlayerController _player;
        int _lastHp;
        bool _wasInvulnerable;

        void Awake()
        {
            _player = GetComponent<PlayerController>();
            if (_player != null) _lastHp = _player.Hp;
        }

        void OnEnable()
        {
            if (_player == null) return;
            _player.HpChanged += OnHpChanged;
            _player.Died += OnDied;
        }

        void OnDisable()
        {
            if (_player == null) return;
            _player.HpChanged -= OnHpChanged;
            _player.Died -= OnDied;
        }

        void OnHpChanged(int hp, int max)
        {
            int delta = hp - _lastHp;
            _lastHp = hp;
            if (delta < 0) CombatFx.SpawnPlayerHit(transform.position + Vector3.up * 0.9f);
            else if (delta > 0) CombatFx.SpawnHeal(transform.position, delta > 3);
        }

        void OnDied()
        {
            CombatFx.SpawnDeath(transform.position + Vector3.up * 0.8f);
        }

        void Update()
        {
            if (_player == null) return;
            bool invulnerable = _player.IsInvulnerable;
            // Dash sets 0.35 s of i-frames at dash speed; hurt sets 1.2 s. Speed tells them apart.
            if (invulnerable && !_wasInvulnerable && _player.CurrentHorizontalSpeed > 8f)
                CombatFx.SpawnShield(transform.position + Vector3.up * 0.9f, 1.05f, Palette.Cyan);
            _wasInvulnerable = invulnerable;
        }
    }
}
