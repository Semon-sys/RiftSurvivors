using UnityEngine;

namespace RiftSurvivors.UI
{
    /// <summary>One active powerup shown on the HUD.</summary>
    public struct PowerupStatus
    {
        public string Name;
        public float Remaining;
    }

    /// <summary>One dot on the minimap. Position is world XZ, Size is a world-space radius.</summary>
    public struct MinimapBlip
    {
        public Vector2 Position;
        public Color Color;
        public float Size;
    }

    /// <summary>
    /// Snapshot drawn by the Tab stats overlay. The fields after <see cref="Banished"/> are
    /// optional additions: call sites that only set the originals keep compiling and the
    /// overlay simply hides (or falls back from) values that were never filled in.
    /// </summary>
    public struct TabStatsData
    {
        public float Damage, AttackSpeed, CritChance, Luck, MoveSpeed;
        public int Armor, Difficulty;
        public string Banished;

        /// <summary>Actual movement speed; when 0 the overlay shows <see cref="MoveSpeed"/>.</summary>
        public float Speed;
        /// <summary>Crit damage multiplier (2 = double damage); 0 hides it.</summary>
        public float CritDamage;
        /// <summary>Run counters; 0 hides them.</summary>
        public int Kills;
        public int Wave;
        /// <summary>Biome label shown next to the difficulty; empty hides it.</summary>
        public string Biome;
        /// <summary>Ultimate rank badge (for example "R2"); empty hides the line.</summary>
        public string UltimateRank;
        /// <summary>Equipped keystone name; empty hides the line.</summary>
        public string Keystone;
        /// <summary>Summoner spells (for example "F BLINK  V BULWARK"); empty hides the line.</summary>
        public string Summoners;
        /// <summary>Drake / objective counts line; empty hides the line.</summary>
        public string Drakes;
        /// <summary>Forge status line; empty hides the line.</summary>
        public string Forge;
    }
}
