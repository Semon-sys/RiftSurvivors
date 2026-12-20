using System.Collections.Generic;
using System.Linq;

namespace RiftSurvivors.Core
{
    public enum UpgradeRarity
    {
        Common,
        Rare,
        Epic
    }

    public sealed class Upgrade
    {
        public Upgrade(string id, string name, string description, UpgradeRarity rarity)
        {
            Id = id;
            Name = name;
            Description = description;
            Rarity = rarity;
        }

        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public UpgradeRarity Rarity { get; }

        public int Weight => Rarity switch
        {
            UpgradeRarity.Common => 10,
            UpgradeRarity.Rare => 4,
            _ => 2
        };
    }

    /// <summary>Weighted, non-duplicating upgrade rolls. Pure logic, unit-testable.</summary>
    public sealed class UpgradePool
    {
        readonly List<Upgrade> _all;

        public UpgradePool(IEnumerable<Upgrade> upgrades)
        {
            _all = upgrades.ToList();
        }

        public IReadOnlyList<Upgrade> All => _all;

        public static UpgradePool CreateDefault()
        {
            return new UpgradePool(new[]
            {
                new Upgrade("damage", "OVERCHARGED ROUNDS", "Weapon damage +30%", UpgradeRarity.Common),
                new Upgrade("firerate", "RAPID CYCLER", "Fire rate +22%", UpgradeRarity.Common),
                new Upgrade("multishot", "SPLIT BARREL", "+1 projectile per volley", UpgradeRarity.Rare),
                new Upgrade("pierce", "PHASE SLUG", "Projectiles pierce +1 enemy", UpgradeRarity.Rare),
                new Upgrade("speed", "SERVO BOOST", "Move speed +12%", UpgradeRarity.Common),
                new Upgrade("projectilespeed", "RAIL ACCELERATOR", "Projectile speed +25%", UpgradeRarity.Common),
                new Upgrade("magnet", "GRAVITON COIL", "Pickup radius +50%", UpgradeRarity.Common),
                new Upgrade("crit", "CRITICAL CORE", "Crit chance +10% (3x damage)", UpgradeRarity.Rare),
                new Upgrade("maxhp", "REINFORCED PLATING", "+1 max integrity and heal 1", UpgradeRarity.Rare),
                new Upgrade("regen", "REPAIR NANITES", "Regenerate 1 integrity every 12s", UpgradeRarity.Epic),
                new Upgrade("dash", "PHASE DRIVE", "Dash cooldown -25%", UpgradeRarity.Common),
                new Upgrade("homing", "SMART SEEKER", "Projectiles curve toward enemies", UpgradeRarity.Epic),
                new Upgrade("xp", "DATA SIPHON", "XP gain +25%", UpgradeRarity.Common),
                new Upgrade("size", "HEAVY SLUG", "Projectiles 25% bigger", UpgradeRarity.Common)
            });
        }

        /// <summary>Rolls distinct upgrades, skipping excluded ids, weighted by rarity.</summary>
        public List<Upgrade> Roll(System.Random rng, int count, ICollection<string> excluded = null)
        {
            var candidates = _all.Where(u => excluded == null || !excluded.Contains(u.Id)).ToList();
            var result = new List<Upgrade>();
            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                var pick = PickWeighted(rng, candidates);
                result.Add(pick);
                candidates.Remove(pick);
            }
            return result;
        }

        static Upgrade PickWeighted(System.Random rng, List<Upgrade> candidates)
        {
            int total = candidates.Sum(c => c.Weight);
            int roll = rng.Next(total);
            foreach (var c in candidates)
            {
                roll -= c.Weight;
                if (roll < 0) return c;
            }
            return candidates[candidates.Count - 1];
        }
    }
}
