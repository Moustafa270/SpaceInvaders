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
    /// <summary>Share of weapon rolls that grant the player's current weapon (while it
    /// can still level up), so levelling up is reachable instead of a 1-in-5 lottery;
    /// the remainder rolls the other pool weapons so switching stays possible.</summary>
    public const float CurrentWeaponShare = 0.75f;

    private static readonly WeaponType[] WeaponPool =
    {
        WeaponType.MachineGun, WeaponType.LightningGun, WeaponType.NeutronLance,
        WeaponType.Missiles, WeaponType.Laser
    };

    public static bool RollDrop(bool guaranteed) => guaranteed || Random.value < PickupDropChance;

    /// <summary>
    /// Weapon roll biased toward the player's current weapon: when it can still
    /// level up and is in the pool, it drops with <see cref="CurrentWeaponShare"/>
    /// probability; otherwise (Blaster start, or already at the level cap) the
    /// roll is uniform over the pool.
    /// </summary>
    public static WeaponType RollWeapon(WeaponType currentWeapon, bool canLevelUp)
    {
        int currentIndex = -1;
        for (int i = 0; i < WeaponPool.Length; i++)
        {
            if (WeaponPool[i] == currentWeapon) { currentIndex = i; break; }
        }

        if (canLevelUp && currentIndex >= 0)
        {
            if (Random.value < CurrentWeaponShare) return currentWeapon;
            int idx = Random.Range(0, WeaponPool.Length - 1); // uniform among the others
            if (idx >= currentIndex) idx++;
            return WeaponPool[idx];
        }

        return WeaponPool[Random.Range(0, WeaponPool.Length)];
    }
}
