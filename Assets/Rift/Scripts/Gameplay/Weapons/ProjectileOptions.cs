using UnityEngine;

namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>
    /// Engine-light description of one projectile: the runtime adapter turns it into a real
    /// projectile with speed, pierce, bounce, chain, homing, explosion and lift.
    /// </summary>
    public struct ProjectileOptions
    {
        public float Damage;
        public float Speed;
        public float Size;
        public float Life;
        public int Pierce;
        public int Bounce;
        public int Chain;
        public bool Homing;
        public bool Crit;
        public float CritChance;
        /// <summary>Non-zero makes the projectile explode with this radius on its first hit.</summary>
        public float ExplodeRadius;
        public float ExplodeDamage;
        /// <summary>Upward drift per second while the projectile travels (whirlwind lift).</summary>
        public float Lift;
        public Color Color;
    }
}
