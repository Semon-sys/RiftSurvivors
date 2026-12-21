namespace RiftSurvivors.UI
{
    /// <summary>One ability or summoner slot on the in-run ability bar.</summary>
    public struct AbilitySlotStatus
    {
        /// <summary>Keybind label shown under the box: "Q", "RMB", "R", "F" or "V".</summary>
        public string Key;
        /// <summary>Ability or spell display name.</summary>
        public string Name;
        /// <summary>Seconds left on cooldown; 0 (or Total 0) means ready.</summary>
        public float Remaining;
        /// <summary>Full cooldown length; 0 hides the sweep and the timer.</summary>
        public float Total;
        /// <summary>False greys the slot out; the ultimate shows a lock icon while false.</summary>
        public bool Unlocked;
    }

    /// <summary>Snapshot drawn by <see cref="AbilityBarView"/>. Default struct values render an empty bar.</summary>
    public struct AbilityBarData
    {
        public AbilitySlotStatus Primary;
        public AbilitySlotStatus Secondary;
        public AbilitySlotStatus Ultimate;
        /// <summary>Name of the summoner spell bound to F.</summary>
        public string Spell1;
        /// <summary>Name of the summoner spell bound to V.</summary>
        public string Spell2;
        /// <summary>Player level, used for the ultimate lock / rank badge (ranks at 6, 11 and 16).</summary>
        public int Level;
    }
}
