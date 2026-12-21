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

    /// <summary>
    /// Legacy ability-bar snapshot kept for API compatibility: the ability bar itself is no
    /// longer part of the HUD, so <see cref="Hud.SetAbilityBar"/> ignores it.
    /// </summary>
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
        /// <summary>Equipped keystone name; empty hides the keystone badge.</summary>
        public string Keystone;
        /// <summary>Current keystone stacks; 0 hides the count.</summary>
        public int KeystoneStacks;
        /// <summary>Remaining Smite charges drawn as pips under the F/V slots; 0 hides them.</summary>
        public int SmiteCharges;
    }
}
