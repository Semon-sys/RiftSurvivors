using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>The eight powerup kinds.</summary>
    public enum PowerupType
    {
        Heart,
        Magnet,
        SpeedBoost,
        Rage,
        GoldRush,
        Shield,
        Stopwatch,
        Nuke
    }

    /// <summary>
    /// Touching a powerup applies what the current public APIs allow (heal,
    /// launch) and raises <see cref="PowerupCollected"/> for everything the
    /// director still has to implement (magnet, rage, gold rush, shield,
    /// stopwatch, nuke).
    /// </summary>
    public sealed class PowerupPickup : Interactable
    {
        public PowerupType Powerup { get; private set; }

        /// <summary>Raised with the collected type after the built-in effect is applied.</summary>
        public static event System.Action<PowerupType> PowerupCollected;

        Transform _orb;
        float _bob;

        public static PowerupPickup Create(Vector3 position, Transform parent, PowerupType type)
        {
            var go = new GameObject("Powerup_" + type);
            go.transform.SetParent(parent, false);
            var pickup = go.AddComponent<PowerupPickup>();
            pickup.Powerup = type;
            pickup.InteractRadius = 1.1f;
            pickup.PlaceAt(position);
            pickup.Build();
            return pickup;
        }

        void Build()
        {
            Color tint = TintFor(Powerup);
            SpawnVisual("pickup_powerup_orb", new Vector3(0f, 0.55f, 0f), 1f, tint,
                PrimitiveType.Sphere, Vector3.one * 0.45f, 1.6f);
            GameObject halo = SpawnGlow(PrimitiveType.Sphere, new Vector3(0f, 0.65f, 0f),
                Vector3.one * 0.55f, tint, 2.2f);
            _orb = halo.transform;
        }

        protected override void Tick(float dt)
        {
            if (Consumed) return;

            _bob += dt;
            if (_orb != null)
            {
                _orb.localPosition = new Vector3(0f, 0.65f + Mathf.Sin(_bob * 3f) * 0.12f, 0f);
                _orb.Rotate(Vector3.up, 120f * dt, Space.World);
            }

            if (PlayerNear(InteractRadius)) Collect();
        }

        void Collect()
        {
            MarkConsumed();
            PlayerController player = Director.Player;
            if (player != null)
            {
                switch (Powerup)
                {
                    case PowerupType.Heart:
                        player.Heal(2);
                        break;
                    case PowerupType.SpeedBoost:
                        player.Launch(Vector3.up * 6f + player.transform.forward * 4f);
                        break;
                }
            }

            Play(Powerup == PowerupType.Nuke ? "explode" : "pickup", 0.7f);
            PowerupCollected?.Invoke(Powerup);
            gameObject.SetActive(false);
        }

        public static Color TintFor(PowerupType type) => type switch
        {
            PowerupType.Heart => Palette.Red,
            PowerupType.Magnet => Palette.Cyan,
            PowerupType.SpeedBoost => Palette.Lime,
            PowerupType.Rage => Palette.Magenta,
            PowerupType.GoldRush => Palette.Amber,
            PowerupType.Shield => Palette.Violet,
            PowerupType.Stopwatch => new Color(0.8f, 0.95f, 1f),
            PowerupType.Nuke => new Color(1f, 0.45f, 0.1f),
            _ => Color.white
        };
    }
}
