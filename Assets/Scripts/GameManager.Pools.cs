using System.Collections.Generic;
using UnityEngine;

/// <summary>Partial of GameManager (pools). See GameManager.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class GameManager
{
    /// <summary>Drops a plasma egg: starts at 62% of terminal speed (plus inherited shooter velocity), then gravity/drag settles it to EnemyBombSpeed.</summary>
    public void LaunchBombAt(Vector3 position, Vector2 shooterVelocity = default)
    {
        Projectile bomb = GetProjectile(ProjectileKind.EnemyBomb);
        Vector2 vel = Vector2.down * (EnemyBombSpeed * 0.62f);
        bomb.Launch(position, vel, Vector3.one, 1f, 1, 0, ProjectileStyle.EggBomb, 1f, 0f, 0f,
            shooterVelocity, EnemyBombSpeed);
        if (Audio != null) Audio.PlayEnemyShoot();
    }

    private const float WeaponDropShare = 0.75f;

    /// <summary>Gift roll shared by enemy drops and the bonus saucer: 75% weapon, else Life.</summary>
    public void RollGiftDrop(Vector3 position)
    {
        if (Random.value < WeaponDropShare)
        {
            WeaponType[] weaponPool =
            {
                WeaponType.MachineGun, WeaponType.LightningGun, WeaponType.NeutronLance,
                WeaponType.Missiles, WeaponType.Laser
            };
            WeaponType dropWeapon = weaponPool[Random.Range(0, weaponPool.Length)];
            SpawnPickup(position, PickupType.Weapon, dropWeapon);
        }
        else
        {
            SpawnPickup(position, PickupType.Life);
        }
    }

    public Projectile GetProjectile(ProjectileKind kind)
    {
        ObjectPool<Projectile> pool = kind == ProjectileKind.PlayerBullet ? bulletPool : bombPool;
        return pool.GetOrCreate(p => !p.gameObject.activeSelf, () =>
        {
            GameObject go = new GameObject(kind == ProjectileKind.PlayerBullet ? "PlayerBullet" : "EnemyBomb");
            go.transform.SetParent(poolRoot, false);
            Projectile proj = go.AddComponent<Projectile>();
            proj.Initialize(this, kind);
            return proj;
        });
    }

    public void SpawnPickup(Vector3 position, PickupType type, WeaponType weapon = WeaponType.Blaster)
    {
        pickupPool.GetOrCreate(
            pickup => !pickup.gameObject.activeSelf && pickup.Type == type &&
                      (type != PickupType.Weapon || pickup.Weapon == weapon),
            () =>
            {
                GameObject go = new GameObject("Pickup_" + type + "_" + weapon);
                go.transform.SetParent(poolRoot, false);
                Pickup created = go.AddComponent<Pickup>();
                created.Initialize(this, type, weapon);
                return created;
            }).DropFrom(position);
    }

    public int CountActiveBullets() => bulletPool.CountWhere(p => p.gameObject.activeSelf);

    private void DeactivateAllProjectiles()
    {
        foreach (Projectile p in bulletPool) p.Deactivate();
        foreach (Projectile p in bombPool) p.Deactivate();
        if (Player != null) Player.StopLaserFx();
    }
}
