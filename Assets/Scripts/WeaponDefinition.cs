using UnityEngine;

/// <summary>
/// Single source of truth for weapon display names and colours.
/// `Pickup.ColorFor` and `HUD.SetWeaponDisplay` both read from here so new
/// weapons need exactly one new row (plus their firing code).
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
}
