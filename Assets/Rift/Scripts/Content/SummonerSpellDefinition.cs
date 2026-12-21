using System.Collections.Generic;

namespace RiftSurvivors.Content
{
    /// <summary>The six summoner spells that can sit in the F/V slots.</summary>
    public enum SummonerSpellId
    {
        Blink,
        Phantom,
        Smite,
        Scorch,
        Bulwark,
        Enfeeble
    }

    /// <summary>
    /// Static summoner spell data. Magnitude is the spell's headline number:
    /// meters for Blink, seconds for Phantom, damage for Smite and Scorch,
    /// shield strength for Bulwark and radius for Enfeeble.
    /// </summary>
    public sealed class SummonerSpellDefinition
    {
        public SummonerSpellDefinition(SummonerSpellId id, string name, string description, float cooldown, float magnitude)
        {
            Id = id;
            Name = name;
            Description = description;
            Cooldown = cooldown;
            Magnitude = magnitude;
        }

        public SummonerSpellId Id { get; }
        public string Name { get; }
        public string Description { get; }
        public float Cooldown { get; }
        public float Magnitude { get; }
    }

    public static class SummonerSpellDatabase
    {
        public static readonly List<SummonerSpellDefinition> All = new List<SummonerSpellDefinition>
        {
            new SummonerSpellDefinition(SummonerSpellId.Blink, "BLINK",
                "Step through the rift a short distance toward your aim.", 20f, 6f),
            new SummonerSpellDefinition(SummonerSpellId.Phantom, "PHANTOM",
                "Fade out of phase: briefly untouchable and much faster.", 30f, 2f),
            new SummonerSpellDefinition(SummonerSpellId.Smite, "SMITE",
                "Call down a burst of force on the nearest enemy.", 14f, 30f),
            new SummonerSpellDefinition(SummonerSpellId.Scorch, "SCORCH",
                "Ignite the ground around you, searing everything nearby.", 18f, 16f),
            new SummonerSpellDefinition(SummonerSpellId.Bulwark, "BULWARK",
                "Raise a temporary shield that hardens your plating.", 26f, 3f),
            new SummonerSpellDefinition(SummonerSpellId.Enfeeble, "ENFEEBLE",
                "Sap the strength and speed of enemies around you.", 22f, 5f)
        };

        public static SummonerSpellDefinition Get(SummonerSpellId id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }
    }
}
