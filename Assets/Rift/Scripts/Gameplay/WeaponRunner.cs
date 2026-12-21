using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using UnityEngine;

namespace RiftSurvivors.Gameplay
{
    /// <summary>
    /// How a weapon fires. GameDirector switches on this when spawning projectiles / hit shapes;
    /// per-behavior tuning lives on <see cref="WeaponDefinition"/> (BounceCount, PierceCount, ...).
    /// </summary>
    public enum WeaponBehavior
    {
        Cleave,
        Bolt,
        Orbit,
        Nova,
        Boomerang,
        Chain,
        Pierce,
        Hammer,
        FrostRing,
        Whirlwind,
        VoidPull,
        ShieldBurst,
        Fireball
    }

    /// <summary>One owned in-run tome and its stack level.</summary>
    public sealed class TomeInstance
    {
        public InRunTomeDefinition Def;
        public int Level;

        public bool IsMax => Def != null && Level >= Def.MaxLevel;
        public string Name => Def != null ? Def.NameAt(Level) : string.Empty;
    }

    /// <summary>
    /// Slot-limited loadout for one run: weapons and in-run tomes.
    /// Pure bookkeeping - firing, UI and stats stay in GameDirector / PlayerController.
    /// </summary>
    public sealed class WeaponRunner : MonoBehaviour
    {
        public int MaxWeaponSlots = 2;
        public int MaxTomeSlots = 2;
        public List<WeaponInstance> Weapons = new List<WeaponInstance>();
        public List<TomeInstance> Tomes = new List<TomeInstance>();

        public bool CanAddWeapon => Weapons.Count < MaxWeaponSlots;
        public bool CanAddTome => Tomes.Count < MaxTomeSlots;
        public int WeaponCount => Weapons.Count;
        public int TomeCount => Tomes.Count;

        public WeaponInstance FindWeapon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Weapons.Count; i++)
                if (Weapons[i].Def.Id == id) return Weapons[i];
            return null;
        }

        public bool HasWeapon(string id) => FindWeapon(id) != null;

        /// <summary>Firing behavior of one owned weapon (Bolt for null/unknown weapons).</summary>
        public WeaponBehavior BehaviorOf(WeaponInstance weapon)
        {
            return weapon?.Def != null ? weapon.Def.Behavior : WeaponBehavior.Bolt;
        }

        /// <summary>Adds a new weapon if a slot is free; upgrades an owned one instead.</summary>
        public bool AddWeapon(WeaponDefinition def)
        {
            if (def == null) return false;
            if (HasWeapon(def.Id)) return UpgradeWeapon(def.Id);
            if (!CanAddWeapon) return false;
            Weapons.Add(new WeaponInstance(def));
            return true;
        }

        public bool UpgradeWeapon(string id)
        {
            WeaponInstance weapon = FindWeapon(id);
            return weapon != null && weapon.LevelUp();
        }

        public bool RemoveWeapon(string id)
        {
            WeaponInstance weapon = FindWeapon(id);
            return weapon != null && Weapons.Remove(weapon);
        }

        public TomeInstance FindTome(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Tomes.Count; i++)
                if (Tomes[i].Def != null && Tomes[i].Def.Id == id) return Tomes[i];
            return null;
        }

        public bool HasTome(string id) => FindTome(id) != null;

        /// <summary>Adds a tome if a slot is free; upgrades an owned one instead.</summary>
        public bool AddTome(InRunTomeDefinition def)
        {
            if (def == null) return false;
            if (HasTome(def.Id)) return UpgradeTome(def.Id);
            if (!CanAddTome) return false;
            Tomes.Add(new TomeInstance { Def = def, Level = 1 });
            return true;
        }

        public bool UpgradeTome(string id)
        {
            TomeInstance tome = FindTome(id);
            if (tome == null || tome.IsMax) return false;
            tome.Level++;
            return true;
        }

        public bool RemoveTome(string id)
        {
            TomeInstance tome = FindTome(id);
            return tome != null && Tomes.Remove(tome);
        }

        /// <summary>Applies every owned tome to a stat block and returns it.</summary>
        public PlayerStats ApplyTomes(PlayerStats stats)
        {
            if (stats == null) return null;
            for (int i = 0; i < Tomes.Count; i++)
            {
                TomeInstance tome = Tomes[i];
                if (tome?.Def != null) tome.Def.Apply(stats, tome.Level);
            }
            return stats;
        }

        public void ResetSlots()
        {
            Weapons.Clear();
            Tomes.Clear();
        }
    }
}
