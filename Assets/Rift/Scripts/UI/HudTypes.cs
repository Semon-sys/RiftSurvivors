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

    /// <summary>Snapshot drawn by the Tab stats overlay.</summary>
    public struct TabStatsData
    {
        public float Damage, AttackSpeed, CritChance, Luck, MoveSpeed;
        public int Armor, Difficulty;
        public string Banished;
    }
}
