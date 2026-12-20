using UnityEngine;

namespace RiftSurvivors.Content
{
    /// <summary>One owned weapon: its definition, level and live cooldown state.</summary>
    public sealed class WeaponInstance
    {
        public WeaponInstance(WeaponDefinition definition)
        {
            Def = definition;
            Level = 1;
        }

        public WeaponDefinition Def { get; }
        public int Level { get; private set; }
        public float Timer;
        public GameObject OrbitRoot;

        public bool IsMax => Level >= Def.MaxLevel;
        public float Damage => Def.DamageAt(Level);
        public float Cooldown => Def.CooldownAt(Level);

        public bool LevelUp()
        {
            if (IsMax) return false;
            Level++;
            return true;
        }
    }
}
