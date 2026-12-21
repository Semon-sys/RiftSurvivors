using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Base for neutral world objectives. Adds a per-frame tick on top of
    /// <see cref="Interactable"/> and a shared hit entry point that subclasses use for
    /// player damage (weapon hits call each subclass's public TakeDamage later).
    /// </summary>
    public abstract class WorldObjective : Interactable
    {
        protected override void Tick(float dt)
        {
            OnObjectiveTick(dt);
        }

        /// <summary>Per-frame logic; the run is live while this ticks.</summary>
        protected virtual void OnObjectiveTick(float dt) { }

        /// <summary>
        /// A nearby player hit. <paramref name="origin"/> is world space,
        /// <paramref name="radius"/> is the effect area and <paramref name="damage"/> the hit damage.
        /// </summary>
        protected virtual void OnObjectiveHit(Vector3 origin, float radius, float damage) { }
    }

    /// <summary>
    /// Spawns a generated model at a local offset, or a primitive when the model
    /// is missing. Mirrors <see cref="Interactable"/>'s protected helper for
    /// child objects (creeps, pickups) that are not interactables themselves.
    /// </summary>
    public static class ObjectiveVisuals
    {
        public static GameObject Spawn(Transform parent, string modelName, Vector3 localPosition, float scale,
                                       Color tint, PrimitiveType fallback, Vector3 fallbackScale,
                                       float fallbackEmission = 0.8f)
        {
            GameObject model = ModelLibrary.Spawn(modelName, parent, localPosition, scale, tint);
            if (model != null) return model;
            // Model pivots sit at the feet; primitive pivots are centered, so lift them by half their height.
            Vector3 origin = parent != null ? parent.position : Vector3.zero;
            Vector3 fallbackPosition = origin + localPosition + Vector3.up * (fallbackScale.y * 0.5f);
            return Primitive(fallback, fallbackPosition, fallbackScale, tint, fallbackEmission, parent);
        }

        /// <summary>
        /// Emissive primitive whose collider is removed with the right API for
        /// play and edit mode (the shared factory always calls Destroy).
        /// </summary>
        public static GameObject Primitive(PrimitiveType type, Vector3 position, Vector3 scale, Color color,
                                           float emission = 0f, Transform parent = null)
        {
            GameObject go = PrimitiveFactory.Primitive(type, position, scale, color, emission, parent, keepCollider: true);
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Object.Destroy(collider);
                else Object.DestroyImmediate(collider);
            }
            return go;
        }

        /// <summary>Short-lived nova; effects only run while playing so EditMode tests stay log-clean.</summary>
        public static void Nova(Vector3 position, float radius, Color color)
        {
            if (Application.isPlaying) CombatFx.SpawnNova(position, radius, color);
        }

        /// <summary>Short-lived impact flash; effects only run while playing.</summary>
        public static void Impact(Vector3 position, Color color, float scale = 1f)
        {
            if (Application.isPlaying) CombatFx.SpawnImpact(position, color, scale);
        }
    }
}
