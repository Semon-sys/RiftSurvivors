namespace RiftSurvivors.Gameplay.Weapons
{
    /// <summary>
    /// Dedicated firing strategy for one <see cref="WeaponBehavior"/>. Handlers touch the world only
    /// through the callbacks on <see cref="WeaponFireContext"/>, so they stay engine-light and testable.
    /// </summary>
    public interface IWeaponHandler
    {
        /// <summary>Fires once for one weapon tick.</summary>
        void Fire(WeaponFireContext context);
    }

    /// <summary>Visual request kinds a handler hands to the presentation layer.</summary>
    public enum WeaponVisualKind
    {
        Muzzle,
        Slash,
        Bolt,
        Impact,
        Nova,
        Orbit,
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
}
