using System.Collections.Generic;
using UnityEngine;

/// <summary>Partial of GameManager (collisions). See GameManager.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class GameManager
{
    /// <summary>
    /// Enemy touched the player: the enemy explodes (no points) and the
    /// player dies through the normal lives/respawn flow.
    /// </summary>
    public bool CheckEnemyPlayerCollision(Invader inv)
    {
        if (Player == null || !Player.IsAlive || Player.Invulnerable) return false;
        if (inv == null || !inv.IsAlive) return false;
        if (!GameMath.Overlaps(inv.transform.position, inv.HalfExtents * 0.85f, Player.transform.position, Player.HalfExtents))
            return false;
        if (Director != null) Director.ExplodeInvader(inv, false);
        Player.Die();
        return true;
    }

    /// <returns>True if the pickup was collected (and despawned).</returns>
    public bool CheckPickupCollect(Pickup pickup)
    {
        if (Player == null || !Player.IsAlive) return false;
        if (pickup == null || !pickup.gameObject.activeSelf) return false;
        if (!GameMath.Overlaps(pickup.transform.position, pickup.HalfExtents, Player.transform.position, Player.HalfExtents))
            return false;

        ApplyPickup(pickup);
        pickup.Deactivate();
        return true;
    }

    private void ApplyPickup(Pickup pickup)
    {
        Vector3 position = pickup.transform.position;
        if (pickup.Type == PickupType.Life)
        {
            lives++;
            SpawnExplosion(position, new Color(0.3f, 1f, 0.45f), 0.9f);
            if (Audio != null) Audio.PlayPickupLife();
        }
        else if (Player != null && Player.CurrentWeapon == pickup.Weapon &&
                 Player.ShotLevel < PlayerController.MaxShotLevel)
        {
            Player.SetShotLevel(Player.ShotLevel + 1);
            SpawnExplosion(position, Pickup.ColorFor(pickup.Weapon), 0.9f);
            if (Audio != null) Audio.PlayPickupWeapon();
        }
        else if (Player != null && Player.CurrentWeapon == pickup.Weapon)
        {
            AddScore(200);
            SpawnFloatingScore(position, 200, new Color(1f, 0.85f, 0.3f));
            SpawnExplosion(position, new Color(1f, 0.85f, 0.3f), 0.9f);
            if (Audio != null) Audio.PlayPickupWeapon();
        }
        else if (Player != null)
        {
            Player.SetWeapon(pickup.Weapon);
            SpawnExplosion(position, Pickup.ColorFor(pickup.Weapon), 0.9f);
            if (Audio != null) Audio.PlayPickupWeapon();
        }
        UpdateHud();
    }

    // ---------- collision resolution (manual AABB on the XY plane; GameMath.Overlaps) ----------

    /// <returns>True if the projectile was consumed by a hit.</returns>
    public bool HandleProjectile(Projectile proj)
    {
        Vector3 pos = proj.transform.position;

        if (proj.Kind == ProjectileKind.PlayerBullet)
        {
            if (Ufo != null && Ufo.IsActive && GameMath.Overlaps(pos, proj.HalfExtents, Ufo.transform.position, Ufo.HalfExtents))
            {
                Ufo.KillByBullet();
                if (proj.SplashRadius > 0f && Director != null)
                    Director.DamageInvaderSplash(pos, proj.SplashRadius, 1, null);
                proj.Deactivate();
                return true;
            }

            foreach (Invader inv in Director.AllInvaders)
            {
                if (!inv.IsAlive || !GameMath.Overlaps(pos, proj.HalfExtents, inv.transform.position, inv.HalfExtents))
                    continue;
                if (proj.PierceRemaining > 0)
                {
                    if (proj.HasHitInvader(inv)) continue;
                    Director.DamageInvader(inv, pos, proj.Damage, proj.SlowFactor, proj.SlowDuration, proj.Velocity);
                    proj.MarkInvaderHit(inv);
                    proj.PierceRemaining--;
                    if (proj.PierceRemaining <= 0)
                    {
                        proj.Deactivate();
                        return true;
                    }
                    return false;
                }
                Director.DamageInvader(inv, pos, proj.Damage, proj.SlowFactor, proj.SlowDuration, proj.Velocity);
                if (proj.SplashRadius > 0f)
                    Director.DamageInvaderSplash(pos, proj.SplashRadius, 1, inv);
                proj.Deactivate();
                return true;
            }

            foreach (Projectile bomb in bombPool)
            {
                if (bomb.gameObject.activeSelf &&
                    GameMath.Overlaps(pos, proj.HalfExtents, bomb.transform.position, bomb.HalfExtents + Vector2.one * 0.04f))
                {
                    SpawnExplosion((pos + bomb.transform.position) * 0.5f, Color.white, 0.7f);
                    if (proj.SplashRadius > 0f && Director != null)
                        Director.DamageInvaderSplash(pos, proj.SplashRadius, 1, null);
                    bomb.Deactivate();
                    proj.Deactivate();
                    return true;
                }
            }
        }
        else
        {
            if (Player != null && Player.IsAlive && !Player.Invulnerable &&
                GameMath.Overlaps(pos, proj.HalfExtents, Player.transform.position, Player.HalfExtents))
            {
                Player.Die();
                proj.Deactivate();
                return true;
            }

            if (pos.y <= GroundY)
            {
                SpawnExplosion(new Vector3(pos.x, GroundY, 0f), new Color(1f, 0.4f, 0.3f), 0.6f);
                proj.Deactivate();
                return true;
            }
        }
        return false;
    }
}
