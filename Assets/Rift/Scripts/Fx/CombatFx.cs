using UnityEngine;

namespace RiftSurvivors.Fx
{
    /// <summary>
    /// Public FX entry point used by gameplay code. The original signatures are kept exactly;
    /// the effects behind them are pooled, textured and layered (see SlashFx / ImpactFx / NovaFx).
    /// New optional effects are additive and documented in Docs/CONTRACTS.md.
    /// </summary>
    public static class CombatFx
    {
        static int _arcVariant;

        // ----------------------------------------------------------------- arc
        /// <summary>A sword arc in the swing plane in front of the player.</summary>
        public static void SpawnArc(Vector3 position, Vector3 forward, float radius, Color color)
        {
            SlashFx.Spawn(position, forward, radius, color, _arcVariant++);
        }

        // ---------------------------------------------------------------- nova
        /// <summary>An expanding shockwave ring lying on the ground that fades out.</summary>
        public static void SpawnNova(Vector3 position, float radius, Color color)
        {
            NovaFx.Spawn(position, radius, color);
        }

        // -------------------------------------------------------------- impact
        /// <summary>Small impact flash at a point.</summary>
        public static void SpawnImpact(Vector3 position, Color color, float scale = 1f)
        {
            ImpactFx.Spawn(position, color, scale);
        }

        // --------------------------------------------------------------- orbit
        /// <summary>Spawns 'count' blades orbiting 'owner' and returns the root GameObject. The caller owns the result.</summary>
        public static GameObject CreateOrbitBlades(Transform owner, int count, Color color)
        {
            return OrbitFx.Create(owner, count, color);
        }

        // ------------------------------------------------------------ optional
        /// <summary>Dash / invulnerability shield around a point.</summary>
        public static void SpawnShield(Vector3 position, float radius, Color color)
        {
            ShieldFx.Spawn(position, radius, color);
        }

        /// <summary>Heal effect at the player's feet (large for big heals).</summary>
        public static void SpawnHeal(Vector3 position, bool large)
        {
            HealFx.Spawn(position, large);
        }

        /// <summary>Red rim flash when the player takes damage.</summary>
        public static void SpawnPlayerHit(Vector3 position)
        {
            ShieldFx.Spawn(position, 0.55f, Palette.Red);
        }

        /// <summary>Death burst for the player.</summary>
        public static void SpawnDeath(Vector3 position)
        {
            NovaFx.Spawn(position, 1.6f, Palette.Red);
            ImpactFx.Spawn(position, Palette.Red, 1.6f);
        }

        /// <summary>Long-lived charge aura driven by a shrine's progress (caller owns/disposes it).</summary>
        public static ChargeFx SpawnChargeAura(Vector3 position, Color color)
        {
            return ChargeFx.Create(position, color);
        }
    }
}
