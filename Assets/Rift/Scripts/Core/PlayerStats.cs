using UnityEngine;

namespace RiftSurvivors.Core
{
    /// <summary>All player numbers, mutated only through upgrades.</summary>
    public sealed class PlayerStats
    {
        public float Damage = 1.5f;
        public float FireRate = 2.2f; // volleys per second
        public float AbilityHaste; // flat MOBA haste: cooldown x 100 / (100 + haste)
        public float MoveSpeed = 6.5f;
        public float ProjectileSpeed = 22f;
        public int Projectiles = 1;
        public int Pierce;
        public float Magnet = 3.5f;
        public float CritChance = 0.05f;
        public int MaxHp = 5;
        public float RegenInterval; // seconds per 1 hp; 0 = off
        public float DashCooldown = 2.4f;
        public bool Homing;
        public float XpGain = 1f;
        public float ProjectileSize = 1f;
        public int Armor;
        public float Lifesteal;
        public float SilverGain = 1f;
        public int ExplodeOnKill;
        public int ChainOnHit;
        public int Thorns;

        public float ShotInterval => 1f / Mathf.Max(0.2f, FireRate);

        public PlayerStats Clone()
        {
            return (PlayerStats)MemberwiseClone();
        }

        public bool Apply(string id)
        {
            switch (id)
            {
                case "damage": Damage *= 1.3f; return true;
                case "firerate": FireRate *= 1.22f; return true;
                case "multishot": Projectiles++; return true;
                case "pierce": Pierce++; return true;
                case "speed": MoveSpeed *= 1.12f; return true;
                case "projectilespeed": ProjectileSpeed *= 1.25f; return true;
                case "magnet": Magnet *= 1.5f; return true;
                case "crit": CritChance += 0.1f; return true;
                case "maxhp": MaxHp++; return true;
                case "regen": RegenInterval = RegenInterval <= 0f ? 12f : RegenInterval * 0.7f; return true;
                case "dash": DashCooldown *= 0.75f; return true;
                case "homing": Homing = true; return true;
                case "xp": XpGain *= 1.25f; return true;
                case "size": ProjectileSize *= 1.25f; return true;
                default: return false;
            }
        }
    }
}
