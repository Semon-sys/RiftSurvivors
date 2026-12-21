using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Visuals;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Buff dropped by a cleared <see cref="JungleCamp"/>: a bobbing orb that pays
    /// gold and raises <see cref="JungleCamp.BuffGranted"/> when the player walks
    /// over it.
    /// </summary>
    public sealed class JungleBuffPickup : MonoBehaviour
    {
        public const float PickupRadius = 1.4f;
        public const float Lifetime = 45f;

        Transform _orb;
        Vector3 _orbBase;
        float _bob;
        float _age;
        bool _collected;

        public static JungleBuffPickup Create(Vector3 position, Transform parent)
        {
            var go = new GameObject("JungleBuff");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = TerrainField.Snap(position);
            var pickup = go.AddComponent<JungleBuffPickup>();
            pickup.Build();
            return pickup;
        }

        void Build()
        {
            GameObject orb = ObjectiveVisuals.Spawn(transform, "pickup_powerup_orb", new Vector3(0f, 0.6f, 0f),
                1f, Palette.Lime, PrimitiveType.Sphere, Vector3.one * 0.5f, 2.4f);
            _orb = orb.transform;
            _orbBase = _orb.localPosition;
        }

        void Update()
        {
            GameDirector director = GameDirector.I;
            if (director == null || !director.IsSimulating) return;

            _age += Time.deltaTime;
            if (_age >= Lifetime)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            _bob += Time.deltaTime;
            if (_orb != null)
            {
                _orb.localPosition = _orbBase + Vector3.up * (Mathf.Sin(_bob * 3f) * 0.15f);
                _orb.Rotate(Vector3.up, 120f * Time.deltaTime, Space.World);
            }

            PlayerController player = director.Player;
            if (player == null) return;
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude <= PickupRadius * PickupRadius) Collect();
        }

        /// <summary>Pays the camp reward and raises <see cref="JungleCamp.BuffGranted"/> once.</summary>
        public void Collect()
        {
            if (_collected) return;
            _collected = true;

            GameDirector director = GameDirector.I;
            if (director != null)
            {
                director.AddGold(JungleCamp.ClearGold);
                director.PlayAudio("pickup", 0.8f);
            }

            JungleCamp.RaiseBuffGranted(JungleCamp.BuffDamageMultiplier, JungleCamp.BuffDuration);
            ObjectiveVisuals.Nova(transform.position, 2f, Palette.Lime);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
    }
}
