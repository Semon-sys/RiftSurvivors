using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftSurvivors.World
{
    /// <summary>Kinds of world interactables placed by <see cref="WorldSpawner"/>.</summary>
    public enum InteractableType
    {
        ChargeShrine,
        GoldenChargeShrine,
        GreedShrine,
        BossCurseAltar,
        ItemStatue,
        DuplicatorStation,
        PaidChest,
        GoldChest,
        NormalPot,
        SilverPot,
        BossPortal,
        NextStagePortal
    }

    /// <summary>
    /// Shared behaviour for world interactables: only ticks while the game is
    /// simulating, snaps onto the terrain field, uses E to interact and falls
    /// back to primitives when a generated model is missing.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        /// <summary>Contract kind of this object (null for objects the enum does not cover, e.g. powerups).</summary>
        public InteractableType? Type { get; protected set; }

        public float InteractRadius { get; protected set; } = 2.2f;
        public bool Consumed { get; protected set; }

        /// <summary>Raised once when the interactable has been used up.</summary>
        public event System.Action<Interactable> Used;

        protected GameDirector Director => GameDirector.I;
        protected bool IsSimulating => Director != null && Director.Player != null && Director.IsSimulating;
        protected Transform PlayerTransform => Director != null && Director.Player != null ? Director.Player.transform : null;

        protected virtual void Update()
        {
            if (!IsSimulating) return;
            Tick(Time.deltaTime);
        }

        /// <summary>Per-frame logic while a player exists and the game is running.</summary>
        protected virtual void Tick(float dt) { }

        protected float PlayerDistanceSqr()
        {
            Transform player = PlayerTransform;
            if (player == null) return float.MaxValue;
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            return to.sqrMagnitude;
        }

        protected bool PlayerNear(float radius) => PlayerDistanceSqr() <= radius * radius;

        protected static bool InteractPressed()
        {
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.eKey.wasPressedThisFrame;
        }

        protected void MarkConsumed()
        {
            if (Consumed) return;
            Consumed = true;
            Used?.Invoke(this);
        }

        /// <summary>Re-arms the object for a new run.</summary>
        public virtual void ResetInteractable()
        {
            Consumed = false;
            gameObject.SetActive(true);
        }

        protected void PlaceAt(Vector3 position)
        {
            transform.position = TerrainField.Snap(position);
        }

        /// <summary>Spawns a generated model at a local offset, or a primitive when the model is missing.</summary>
        protected GameObject SpawnVisual(string modelName, Vector3 localPosition, float scale, Color tint,
                                         PrimitiveType fallback, Vector3 fallbackScale, float fallbackEmission = 0.8f)
        {
            GameObject model = ModelLibrary.Spawn(modelName, transform, localPosition, scale, tint);
            if (model != null) return model;
            // Model pivots sit at the feet; primitive pivots are centered, so lift them by half their height.
            Vector3 fallbackPosition = transform.position + localPosition + Vector3.up * (fallbackScale.y * 0.5f);
            return PrimitiveFactory.Primitive(fallback, fallbackPosition, fallbackScale, tint, fallbackEmission, transform);
        }

        /// <summary>Emissive primitive used for glows, rings and pillars.</summary>
        protected GameObject SpawnGlow(PrimitiveType type, Vector3 localPosition, Vector3 scale, Color color, float emission)
        {
            return PrimitiveFactory.Primitive(type, transform.position + localPosition, scale, color, emission, transform);
        }

        protected void Play(string audioName, float volume = 0.6f)
        {
            Director?.PlayAudio(audioName, volume);
        }
    }
}
