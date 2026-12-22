using System.Collections.Generic;

namespace RiftSurvivors.Content
{
    /// <summary>Playable character: starting modifiers, a signature weapon and a named ability.</summary>
    public sealed class CharacterDefinition
    {
        public CharacterDefinition(string id, string name, string ability, string description,
            float hpBonus, float speedMult, float damageMult, float fireRateMult, float critBonus,
            string startingWeaponId = "")
        {
            Id = id;
            Name = name;
            Ability = ability;
            Description = description;
            HpBonus = hpBonus;
            SpeedMult = speedMult;
            DamageMult = damageMult;
            FireRateMult = fireRateMult;
            CritBonus = critBonus;
            StartingWeaponId = startingWeaponId;
        }

        public string Id { get; }
        public string Name { get; }
        public string Ability { get; }
        public string Description { get; }
        public float HpBonus { get; }
        public float SpeedMult { get; }
        public float DamageMult { get; }
        public float FireRateMult { get; }
        public float CritBonus { get; }

        /// <summary>Signature weapon id (WeaponDatabase); empty means the menu pick is used.</summary>
        public string StartingWeaponId { get; }
    }

    public static class CharacterDatabase
    {
        public static readonly List<CharacterDefinition> All = new List<CharacterDefinition>
        {
            new CharacterDefinition("knight", "KNIGHT", "BALANCED", "Steady stats, solid all round, starts with the sword.",
                0f, 1f, 1f, 1f, 0f, "blade"),
            new CharacterDefinition("ranger", "RANGER", "SWIFT", "Faster and sharper, but fragile.",
                -1f, 1.12f, 1f, 1f, 0.10f),
            new CharacterDefinition("mage", "MAGE", "ARCANE", "Hits hard, fires slower, fragile.",
                -1f, 1f, 1.25f, 0.9f, 0f),
            new CharacterDefinition("berserker", "BERSERKER", "TANK", "Tougher and meaner, a bit slower.",
                2f, 0.95f, 1.15f, 1f, 0f),
            new CharacterDefinition("cleric", "CLERIC", "MENDING", "Mends wounds and endures hits, but fires slower.",
                2f, 1f, 1f, 0.9f, 0f),
            new CharacterDefinition("ninja", "NINJA", "AMBUSH", "Blazing fast and deadly precise, but frail.",
                -1f, 1.2f, 0.9f, 1f, 0.15f),
            new CharacterDefinition("gunslinger", "GUNSLINGER", "RAPID FIRE", "Fires fast, hits a little lighter.",
                0f, 1f, 0.9f, 1.25f, 0f),
            new CharacterDefinition("druid", "DRUID", "NATURE'S WRATH", "Nature hits hard, but frail and rarely crits.",
                -1f, 1f, 1.2f, 1f, -0.05f),
            new CharacterDefinition("sentinel", "SENTINEL", "BULWARK", "Endures hits and answers with weight, but slow.",
                3f, 0.94f, 0.95f, 0.95f, 0f),
            new CharacterDefinition("warlock", "WARLOCK", "SOUL DRAIN", "Steals life with every strike, but frail.",
                -1f, 1f, 1.15f, 1f, 0.05f)
        };

        public static CharacterDefinition Get(string id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return All[0];
        }
    }
}
