using System.Collections.Generic;

namespace RiftSurvivors.Content
{
    /// <summary>The six keystones a run can equip: each one changes a combat proc.</summary>
    public enum KeystoneId
    {
        Warlord,
        SoulHarvest,
        TempoSurge,
        StormProc,
        Windrunner,
        VanguardStrike
    }

    /// <summary>Static keystone data: identity and how the proc reads in the UI.</summary>
    public sealed class KeystoneDefinition
    {
        public KeystoneDefinition(KeystoneId id, string name, string description)
        {
            Id = id;
            Name = name;
            Description = description;
        }

        public KeystoneId Id { get; }
        public string Name { get; }
        public string Description { get; }
    }

    public static class KeystoneDatabase
    {
        public static readonly List<KeystoneDefinition> All = new List<KeystoneDefinition>
        {
            new KeystoneDefinition(KeystoneId.Warlord, "WARLORD",
                "Critical hits mend a sliver of your integrity."),
            new KeystoneDefinition(KeystoneId.SoulHarvest, "SOUL HARVEST",
                "Every kill feeds a stacking damage bonus."),
            new KeystoneDefinition(KeystoneId.TempoSurge, "TEMPO SURGE",
                "A hit streak erupts into a burst of attack speed."),
            new KeystoneDefinition(KeystoneId.StormProc, "STORM PROC",
                "Hits can call down chained lightning on nearby foes."),
            new KeystoneDefinition(KeystoneId.Windrunner, "WINDRUNNER",
                "Kills leave you fleet-footed for a few seconds."),
            new KeystoneDefinition(KeystoneId.VanguardStrike, "VANGUARD STRIKE",
                "Repeated hits sunder enemy plating, adding damage.")
        };

        public static KeystoneDefinition Get(KeystoneId id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }
    }
}
