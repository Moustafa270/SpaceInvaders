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

    /// <summary>Kill-drop roll: bosses always drop, everyone else at <see cref="LootTable.PickupDropChance"/>.</summary>
    public void TryDropPickup(Vector3 position, bool guaranteed = false)
    {
        if (LootTable.RollDrop(guaranteed)) RollGiftDrop(position);
    }

    /// <summary>Gift roll shared by enemy drops and the bonus saucer: 75% weapon, else Life.
    /// Weapon rolls favour the player's current weapon while it can still level up
    /// (see <see cref="LootTable.RollWeapon(WeaponType, bool)"/>).</summary>
    public void RollGiftDrop(Vector3 position)
    {
        if (Random.value < LootTable.WeaponDropShare)
        {
            WeaponType current = Player != null ? Player.CurrentWeapon : WeaponType.Blaster;
            bool canLevelUp = Player != null && Player.ShotLevel < PlayerController.MaxShotLevel;
            SpawnPickup(position, PickupType.Weapon, LootTable.RollWeapon(current, canLevelUp));
        }
        else
            SpawnPickup(position, PickupType.Life);
    }

    public Projectile GetProjectile(ProjectileKind kind)
    {
        ObjectPool<Projectile> pool = kind == ProjectileKind.PlayerBullet ? bulletPool : bombPool;
        return pool.GetOrCreate(p => !p.gameObject.activeSelf, () =>
        {
            GameObject go = new(kind == ProjectileKind.PlayerBullet ? "PlayerBullet" : "EnemyBomb");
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
                GameObject go = new("Pickup_" + type + "_" + weapon);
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
