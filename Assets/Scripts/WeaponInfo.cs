using UnityEngine;

/// <summary>
/// Single source of truth for weapon display names, colours and tuning
/// stats (<see cref="StatsFor"/>). `Pickup.ColorFor` and
/// `HUD.SetWeaponDisplay` both read from here so new weapons need exactly
/// one new row (plus their firing code).
/// </summary>
public static class WeaponInfo
{
    public static string NameFor(WeaponType weapon)
    {
        return weapon switch
        {
            WeaponType.MachineGun => "MACHINE GUN",
            WeaponType.LightningGun => "LIGHTNING GUN",
            WeaponType.NeutronLance => "NEUTRON LANCE",
            WeaponType.Missiles => "MISSILES",
            WeaponType.Laser => "LASER",
            _ => "BLASTER",
        };

    }

    public static Color ColorFor(WeaponType weapon)
    {
        return weapon switch
        {
            WeaponType.MachineGun => new Color(0.3f, 0.85f, 1f),
            WeaponType.LightningGun => new Color(1f, 0.98f, 0.75f),
            WeaponType.NeutronLance => new Color(0.75f, 0.4f, 1f),
            WeaponType.Missiles => new Color(1f, 0.45f, 0.2f),
            WeaponType.Laser => new Color(0.55f, 0.95f, 1f),
            _ => new Color(1f, 0.6f, 0.15f),
        };

    }

    /// <summary>
    /// Tuning numbers for one weapon at a given shot level: the single
    /// place to adjust damage / cooldown / splash / slow per weapon,
    /// instead of magic numbers scattered through PlayerController's
    /// Fire* methods. Level-dependent values (MachineGun cooldown,
    /// Lightning damage, NeutronLance pierce, Missiles volley size
    /// cooldown) are computed from <c>lvl</c> here.
    /// </summary>
    public struct Stats
    {
        public int Damage;
        public int Pierce;
        public float Cooldown;
        public float SplashRadius;
        public float SlowFactor;
        public float SlowDuration;
        /// <summary>Damage per second for a sustained weapon (Laser only; 0 for projectile weapons).</summary>
        public float DamagePerSecond;
    }

    public static Stats StatsFor(WeaponType weapon, int lvl)
    {
        return weapon switch
        {
            WeaponType.MachineGun => new Stats
            {
                Damage = 1,
                Pierce = 0,
                SlowFactor = 1f,
                Cooldown = Mathf.Max(0.07f, 0.13f - 0.012f * (lvl - 1)),
            },
            WeaponType.LightningGun => new Stats
            {
                Damage = lvl + 1,
                Pierce = 0,
                SlowFactor = 1f,
                Cooldown = Mathf.Max(0.34f, 0.55f - 0.04f * (lvl - 1)),
            },
            WeaponType.NeutronLance => new Stats
            {
                Damage = 1,
                Pierce = lvl,
                SlowFactor = 0.55f,
                SlowDuration = 1.25f,
                Cooldown = 0.30f,
            },
            WeaponType.Missiles => new Stats
            {
                Damage = 2,
                Pierce = 0,
                SlowFactor = 1f,
                SplashRadius = 1.25f,
                Cooldown = lvl >= 3 ? 0.75f : 0.60f,
            },
            WeaponType.Laser => new Stats
            {
                Damage = 1,
                Pierce = 0,
                SlowFactor = 1f,
                DamagePerSecond = 7f,
            },
            // Blaster
            _ => new Stats
            {
                Damage = 1,
                Pierce = 0,
                SlowFactor = 1f,
                Cooldown = 0.28f,
            },
        };
    }
}
