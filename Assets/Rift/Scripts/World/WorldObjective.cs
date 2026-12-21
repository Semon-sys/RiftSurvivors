using RiftSurvivors.Content;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Gameplay.Abilities;
using UnityEngine;

namespace RiftSurvivors.World
{
    /// <summary>
    /// Base for the neutral world objectives (jungle camps, elemental drakes,
    /// stealth brush, rift pit). Adds two things on top of <see cref="Interactable"/>:
    /// terrain snapping is inherited, and player damage is routed through the
    /// player's public ability/summoner events. The director's weapon loop only
    /// knows the enemies it spawned itself, so objectives listen to
    /// <see cref="AbilityRunner.AbilityResolved"/> and
    /// <see cref="SummonerRunner.SpellCast"/> - both public - and turn nearby casts
    /// into <see cref="OnObjectiveHit"/> calls. Subclasses expose their own
    /// public damage entry points as well, so the director can integrate weapon
    /// hits later without touching this folder.
    /// </summary>
    public abstract class WorldObjective : Interactable
    {
        AbilityRunner _abilities;
        SummonerRunner _summoners;
        PlayerController _boundPlayer;
        bool _bound;

        protected override void Tick(float dt)
        {
            EnsurePlayerBinding();
            OnObjectiveTick(dt);
        }

        /// <summary>Per-frame logic; the owning player exists and the run is live.</summary>
        protected virtual void OnObjectiveTick(float dt) { }

        /// <summary>
        /// A nearby player cast. <paramref name="origin"/> is world space,
        /// <paramref name="radius"/> already includes the ability area and
        /// <paramref name="damage"/> is the resolved hit damage.
        /// </summary>
        protected virtual void OnObjectiveHit(Vector3 origin, float radius, float damage) { }

        protected virtual void OnDisable()
        {
            Unbind();
        }

        void EnsurePlayerBinding()
        {
            PlayerController player = Director != null ? Director.Player : null;
            if (_bound && _boundPlayer == player) return;

            Unbind();
            _boundPlayer = player;
            _bound = true;
            if (player == null) return;

            _abilities = player.GetComponent<AbilityRunner>();
            if (_abilities != null) _abilities.AbilityResolved += HandleAbilityResolved;

            _summoners = player.GetComponent<SummonerRunner>();
            if (_summoners != null) _summoners.SpellCast += HandleSpellCast;
        }

        void Unbind()
        {
            if (_abilities != null) _abilities.AbilityResolved -= HandleAbilityResolved;
            if (_summoners != null) _summoners.SpellCast -= HandleSpellCast;
            _abilities = null;
            _summoners = null;
            _boundPlayer = null;
            _bound = false;
        }

        void HandleAbilityResolved(AbilitySlot slot, AbilityCastResult result)
        {
            if (result == null) return;
            OnObjectiveHit(result.Origin, Mathf.Max(0.5f, result.Radius), Mathf.Max(1f, result.Damage));
        }

        void HandleSpellCast(SummonerSpellId spell, Vector3 origin)
        {
            switch (spell)
            {
                case SummonerSpellId.Smite:
                    OnObjectiveHit(origin, 3f, 8f);
                    break;
                case SummonerSpellId.Scorch:
                    OnObjectiveHit(origin, SummonerRunner.ScorchRadius, SummonerRunner.ScorchDamagePerTick * 2f);
                    break;
                case SummonerSpellId.Enfeeble:
                    OnObjectiveHit(origin, SummonerRunner.EnfeebleRadius, 2f);
                    break;
                case SummonerSpellId.Bulwark:
                    OnObjectiveHit(origin, SummonerRunner.BulwarkRadius, 2f);
                    break;
            }
        }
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
