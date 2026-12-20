using UnityEngine;

namespace RiftSurvivors.Core
{
    /// <summary>XP and level curve. Pure logic, unit-testable.</summary>
    public sealed class XpSystem
    {
        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int TotalXp { get; private set; }
        public int PendingLevelUps { get; private set; }

        public int XpToNext => 8 + 7 * (Level - 1) + Mathf.FloorToInt(0.6f * Mathf.Pow(Mathf.Max(0, Level - 10), 2));
        public float Progress => XpToNext <= 0 ? 0f : (float)Xp / XpToNext;

        /// <summary>Adds XP. Returns true when at least one level was gained.</summary>
        public bool Add(int amount)
        {
            if (amount <= 0) return false;
            Xp += amount;
            TotalXp += amount;
            bool leveled = false;
            while (Xp >= XpToNext)
            {
                Xp -= XpToNext;
                Level++;
                PendingLevelUps++;
                leveled = true;
            }
            return leveled;
        }

        public void ConsumeLevelUp()
        {
            if (PendingLevelUps > 0) PendingLevelUps--;
        }

        public void Reset()
        {
            Level = 1;
            Xp = 0;
            TotalXp = 0;
            PendingLevelUps = 0;
        }
    }
}
