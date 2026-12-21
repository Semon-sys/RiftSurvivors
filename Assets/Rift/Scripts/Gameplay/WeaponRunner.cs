using System;
using System.Collections.Generic;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Gameplay.Weapons;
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
        // Built eagerly (not in Awake) so EditMode tests see the full registry without entering Play Mode.
        readonly Dictionary<WeaponBehavior, IWeaponHandler> _handlers = CreateHandlerRegistry();
        readonly Dictionary<WeaponBehavior, int> _handlerCounts = new Dictionary<WeaponBehavior, int>();
        readonly Dictionary<WeaponBehavior, int> _fireCounts = new Dictionary<WeaponBehavior, int>();

        public int MaxWeaponSlots = 2;
        public int MaxTomeSlots = 2;
        public List<WeaponInstance> Weapons = new List<WeaponInstance>();
        public List<TomeInstance> Tomes = new List<TomeInstance>();

        public bool CanAddWeapon => Weapons.Count < MaxWeaponSlots;
        public bool CanAddTome => Tomes.Count < MaxTomeSlots;
        public int WeaponCount => Weapons.Count;
        public int TomeCount => Tomes.Count;

        /// <summary>Dedicated handler per behavior; every one of the 13 behaviors has exactly one.</summary>
        public IReadOnlyDictionary<WeaponBehavior, IWeaponHandler> Handlers => _handlers;

        /// <summary>Registry diagnostics: handlers registered per behavior (1 when present, 0 when missing).</summary>
        public IReadOnlyDictionary<WeaponBehavior, int> HandlerCounts
        {
            get
            {
                foreach (KeyValuePair<WeaponBehavior, IWeaponHandler> pair in _handlers)
                    _handlerCounts[pair.Key] = pair.Value != null ? 1 : 0;
                return _handlerCounts;
            }
        }

        /// <summary>Runtime diagnostics: how often each behavior has fired through the registry.</summary>
        public IReadOnlyDictionary<WeaponBehavior, int> FireCounts => _fireCounts;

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

        // ------------------------------------------------------- weapon dispatch

        /// <summary>True when a dedicated handler exists for a behavior name ("Bolt") or a weapon id ("bolter").</summary>
        public bool HasDedicatedHandler(string behaviorId)
        {
            return GetHandler(behaviorId) != null;
        }

        /// <summary>True when a dedicated handler exists for the behavior.</summary>
        public bool HasDedicatedHandler(WeaponBehavior behavior)
        {
            return _handlers.TryGetValue(behavior, out IWeaponHandler handler) && handler != null;
        }

        public IWeaponHandler GetHandler(WeaponBehavior behavior)
        {
            _handlers.TryGetValue(behavior, out IWeaponHandler handler);
            return handler;
        }

        public IWeaponHandler GetHandler(string behaviorId)
        {
            if (string.IsNullOrWhiteSpace(behaviorId)) return null;
            if (Enum.TryParse(behaviorId, true, out WeaponBehavior behavior) && HasDedicatedHandler(behavior))
                return _handlers[behavior];
            WeaponDefinition def = WeaponDatabase.Get(behaviorId);
            return def != null ? GetHandler(def.Behavior) : null;
        }

        /// <summary>
        /// Runs the dedicated handler for a weapon, filling in anything the context left at zero.
        /// Returns false only when the weapon is null or its behavior has no handler.
        /// </summary>
        public bool TryFire(WeaponInstance weapon, WeaponFireContext context)
        {
            if (weapon?.Def == null || context == null) return false;
            IWeaponHandler handler = GetHandler(weapon.Def.Behavior);
            if (handler == null) return false;

            context.Behavior = weapon.Def.Behavior;
            context.WeaponId = weapon.Def.Id;
            context.Level = weapon.Level;
            if (context.Damage <= 0f) context.Damage = weapon.Damage;
            if (context.Cooldown <= 0f) context.Cooldown = weapon.Cooldown;
            if (context.Area <= 0f) context.Area = weapon.Def.BehaviorRadius;
            if (context.Size <= 0f) context.Size = 1f;
            if (context.ProjectileCount <= 0) context.ProjectileCount = weapon.Def.OrbitCount > 0 ? weapon.Def.OrbitCount : 1;
            if (context.Pierce <= 0) context.Pierce = weapon.Def.PierceCount;
            if (context.Bounce <= 0) context.Bounce = weapon.Def.BounceCount;
            if (context.ChainCount <= 0) context.ChainCount = weapon.Def.ChainCount;
            if (context.PullStrength <= 0f) context.PullStrength = weapon.Def.PullStrength;
            if (context.Color.a <= 0f) context.Color = weapon.Def.Color;

            handler.Fire(context);
            _fireCounts.TryGetValue(context.Behavior, out int fired);
            _fireCounts[context.Behavior] = fired + 1;
            return true;
        }

        public void Fire(WeaponInstance weapon, WeaponFireContext context)
        {
            TryFire(weapon, context);
        }

        /// <summary>Builds the registry consumed by dispatch: all 13 behaviors, one handler each.</summary>
        public static Dictionary<WeaponBehavior, IWeaponHandler> CreateHandlerRegistry()
        {
            return new Dictionary<WeaponBehavior, IWeaponHandler>
            {
                { WeaponBehavior.Cleave, new CleaveHandler() },
                { WeaponBehavior.Bolt, new BoltHandler() },
                { WeaponBehavior.Orbit, new OrbitHandler() },
                { WeaponBehavior.Nova, new NovaHandler() },
                { WeaponBehavior.Boomerang, new BoomerangHandler() },
                { WeaponBehavior.Chain, new ChainHandler() },
                { WeaponBehavior.Pierce, new PierceHandler() },
                { WeaponBehavior.Hammer, new HammerHandler() },
                { WeaponBehavior.FrostRing, new FrostRingHandler() },
                { WeaponBehavior.Whirlwind, new WhirlwindHandler() },
                { WeaponBehavior.VoidPull, new VoidPullHandler() },
                { WeaponBehavior.ShieldBurst, new ShieldBurstHandler() },
                { WeaponBehavior.Fireball, new FireballHandler() }
            };
        }

        public void ResetSlots()
        {
            Weapons.Clear();
            Tomes.Clear();
        }
    }
}
