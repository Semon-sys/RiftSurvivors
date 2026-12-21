using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.Content
{
    /// <summary>Which champion kit a playable character brings into a run.</summary>
    public enum ChampionKitId
    {
        IronExecutioner,
        PrismArcanist,
        BountyGunner,
        ShadowBlade
    }

    /// <summary>Ability bar slots, in bar order. The enum values index AbilityRunner's slot arrays.</summary>
    public enum AbilitySlot
    {
        Primary,
        Secondary,
        Ultimate
    }

    /// <summary>Static data for one ability: cooldown, damage, shape and rank cap.</summary>
    public sealed class AbilityDefinition
    {
        public AbilityDefinition(string name, string description, float baseCooldown, float baseDamage,
            float range, float radius, int maxRank = 5)
        {
            Name = name;
            Description = description;
            BaseCooldown = Mathf.Max(0.05f, baseCooldown);
            BaseDamage = Mathf.Max(0f, baseDamage);
            Range = Mathf.Max(0f, range);
            Radius = Mathf.Max(0f, radius);
            MaxRank = Mathf.Max(1, maxRank);
        }

        public string Name { get; }
        public string Description { get; }
        public float BaseCooldown { get; }
        public float BaseDamage { get; }
        public float Range { get; }
        public float Radius { get; }
        public int MaxRank { get; }
    }

    /// <summary>One champion kit: a passive plus the three ability bar entries.</summary>
    public sealed class ChampionKitDefinition
    {
        public ChampionKitDefinition(ChampionKitId id, string name, string passive,
            AbilityDefinition primary, AbilityDefinition secondary, AbilityDefinition ultimate)
        {
            Id = id;
            Name = name;
            Passive = passive;
            Primary = primary;
            Secondary = secondary;
            Ultimate = ultimate;
        }

        public ChampionKitId Id { get; }
        public string Name { get; }
        public string Passive { get; }
        public AbilityDefinition Primary { get; }
        public AbilityDefinition Secondary { get; }
        public AbilityDefinition Ultimate { get; }

        /// <summary>Ability for a bar slot (null for an invalid slot).</summary>
        public AbilityDefinition Ability(AbilitySlot slot)
        {
            switch (slot)
            {
                case AbilitySlot.Primary: return Primary;
                case AbilitySlot.Secondary: return Secondary;
                case AbilitySlot.Ultimate: return Ultimate;
                default: return null;
            }
        }
    }

    /// <summary>All four original champion kits and the character-to-kit mapping.</summary>
    public static class ChampionKitDatabase
    {
        public static readonly List<ChampionKitDefinition> All = new List<ChampionKitDefinition>
        {
            new ChampionKitDefinition(ChampionKitId.IronExecutioner, "IRON EXECUTIONER",
                "Rend: every strike stacks bleeding on the target.",
                new AbilityDefinition("CLEAVING VERDICT", "A wide, heavy slash that leaves enemies bleeding.",
                    0.9f, 3.2f, 3.4f, 2.4f),
                new AbilityDefinition("IRON LUNGE", "Drive forward and impale the first victim, closing the gap.",
                    5.5f, 2.8f, 7.5f, 1.6f),
                new AbilityDefinition("GUILLOTINE SLAM", "Leap up and crush the ground, finishing wounded enemies.",
                    24f, 9f, 4.5f, 3.6f, 3)),

            new ChampionKitDefinition(ChampionKitId.PrismArcanist, "PRISM ARCANIST",
                "Refraction: spells leave a lingering prism shard.",
                new AbilityDefinition("PRISM BOLT", "Fire a shard of light that splinters on contact.",
                    0.65f, 2.4f, 22f, 0.8f),
                new AbilityDefinition("BLINK NOVA", "Blink toward the aim point and release a ring of force.",
                    7f, 3.2f, 8f, 3.2f),
                new AbilityDefinition("PRISM BEAM", "Channel a piercing beam of refracted light.",
                    22f, 8.5f, 28f, 1.2f, 3)),

            new ChampionKitDefinition(ChampionKitId.BountyGunner, "BOUNTY GUNNER",
                "Bounty: every kill loads a bonus round.",
                new AbilityDefinition("RAPID SHOTS", "Quick twin shots at the nearest target.",
                    0.35f, 1.2f, 20f, 0.5f),
                new AbilityDefinition("COMBAT ROLL", "Roll clear and spray a burst from the new angle.",
                    6f, 2.2f, 5f, 2.2f),
                new AbilityDefinition("MARKSMAN VOLLEY", "Fan a full volley across the field.",
                    20f, 7f, 30f, 2.8f, 3)),

            new ChampionKitDefinition(ChampionKitId.ShadowBlade, "SHADOW BLADE",
                "Ambush: strikes from behind deal bonus damage.",
                new AbilityDefinition("SHADOW STAB", "Blink a short step and stab through the target.",
                    0.75f, 2.8f, 3f, 1.1f),
                new AbilityDefinition("SMOKE VEIL", "Vanish in a smoke burst that chokes nearby enemies.",
                    8f, 1.4f, 4.5f, 3.4f),
                new AbilityDefinition("SHADOW FLURRY", "Tear through the area in a storm of phantom cuts.",
                    21f, 7.5f, 6f, 3f, 3))
        };

        // Every playable character owns exactly one kit.
        static readonly Dictionary<string, ChampionKitId> CharacterKits = new Dictionary<string, ChampionKitId>
        {
            { "knight", ChampionKitId.IronExecutioner },
            { "berserker", ChampionKitId.IronExecutioner },
            { "sentinel", ChampionKitId.IronExecutioner },
            { "mage", ChampionKitId.PrismArcanist },
            { "cleric", ChampionKitId.PrismArcanist },
            { "druid", ChampionKitId.PrismArcanist },
            { "ranger", ChampionKitId.BountyGunner },
            { "gunslinger", ChampionKitId.BountyGunner },
            { "ninja", ChampionKitId.ShadowBlade },
            { "warlock", ChampionKitId.ShadowBlade }
        };

        public static ChampionKitDefinition Get(ChampionKitId id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return All[0];
        }

        public static ChampionKitDefinition ForCharacter(string characterId)
        {
            if (!string.IsNullOrEmpty(characterId) && CharacterKits.TryGetValue(characterId, out ChampionKitId kit))
                return Get(kit);
            return Get(ChampionKitId.IronExecutioner);
        }
    }
}
