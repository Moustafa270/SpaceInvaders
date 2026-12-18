using UnityEngine;

/// <summary>
/// Single source of truth for kill drops and gift contents, shared by enemy
/// kills (EnemyWaveDirector -> GameManager) and the bonus saucer. Bosses
/// always drop; everything else rolls <see cref="PickupDropChance"/>.
/// </summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class LootTable
{
    /// <summary>Chance that a non-boss kill drops a pickup.</summary>
    public const float PickupDropChance = 0.20f;
    /// <summary>Share of gifts that are weapon pickups (the rest are lives).</summary>
    public const float WeaponDropShare = 0.75f;

    private static readonly WeaponType[] WeaponPool =
    {
        WeaponType.MachineGun, WeaponType.LightningGun, WeaponType.NeutronLance,
        WeaponType.Missiles, WeaponType.Laser
    };

    public static bool RollDrop(bool guaranteed) => guaranteed || Random.value < PickupDropChance;

    public static WeaponType RollWeapon() => WeaponPool[Random.Range(0, WeaponPool.Length)];
}
