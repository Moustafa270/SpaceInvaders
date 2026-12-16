using UnityEngine;

/// <summary>Partial of PlayerController (weapons). See PlayerController.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class PlayerController
{
    private void TryFire()
    {
        // Hitscan/beam weapons spawn no projectiles and bypass the bullet cap.
        bool hitscan = CurrentWeapon == WeaponType.LightningGun || CurrentWeapon == WeaponType.Laser;
        if (!hitscan && manager.CountActiveBullets() >= MaxActiveBullets) return;
        Vector3 nose = transform.position + new Vector3(0f, 0.78f, -0.1f);
        int lvl = Mathf.Clamp(ShotLevel, 1, MaxShotLevel);
        switch (CurrentWeapon)
        {
            case WeaponType.MachineGun: FireMachineGun(nose, lvl); break;
            case WeaponType.LightningGun: FireLightning(nose, lvl); break;
            case WeaponType.NeutronLance: FireNeutronLance(nose, lvl); break;
            case WeaponType.Missiles: FireMissiles(nose, lvl); break;
            case WeaponType.Laser: FireLaser(nose, 0f); break;
            default: FireBlaster(nose, lvl); break;
        }
    }

    private void AddRecoil(float amount)
    {
        recoilOffset = Mathf.Min(0.18f, recoilOffset + amount);
        recoilPitch = Mathf.Min(6f, recoilPitch + amount * 30f);
    }

    private void FireBlaster(Vector3 nose, int lvl)
    {
        WeaponInfo.Stats stats = WeaponInfo.StatsFor(WeaponType.Blaster, lvl);
        float[] angles = FanAngles[lvl - 1];
        Vector3 centerEmit = nose;
        foreach (float angle in angles)
        {
            float t = Mathf.Clamp(angle / 20f, -1f, 1f);
            Vector3 emit = nose + new Vector3(t * 0.62f, -Mathf.Abs(t) * 0.5f, 0f);
            if (Mathf.Approximately(angle, 0f)) centerEmit = emit;
            float spd = manager.PlayerBulletSpeed * (1f + Random.Range(-0.015f, 0.015f));
            Projectile bullet = manager.GetProjectile(ProjectileKind.PlayerBullet);
            bullet.Launch(emit, spd, angle + Random.Range(-0.25f, 0.25f), CurrentVelocity);
        }
        fireCooldown = stats.Cooldown;
        AddRecoil(0.05f);
        if (manager != null)
        {
            manager.SpawnMuzzleFlash(centerEmit, WeaponInfo.ColorFor(WeaponType.Blaster), Vector2.up);
            manager.SpawnMuzzleSmoke(centerEmit, Vector2.up);
        }
        if (manager.Audio != null) manager.Audio.PlayPlayerShoot();
    }

    private void FireMachineGun(Vector3 nose, int lvl)
    {
        WeaponInfo.Stats stats = WeaponInfo.StatsFor(WeaponType.MachineGun, lvl);
        volleyCounter++;
        float speed = manager.PlayerBulletSpeed + 2f;
        float[] offsets = lvl <= 1 ? new[] { 0f }
            : lvl <= 3 ? new[] { -0.18f, 0.18f }
            : new[] { -0.24f, 0f, 0.24f };
        Vector3 primaryEmit = nose;
        bool first = true;
        foreach (float offset in offsets)
        {
            Vector3 emit;
            if (Mathf.Approximately(offset, 0f))
                emit = nose + new Vector3(volleyCounter % 2 == 0 ? 0.3f : -0.3f, -0.25f, 0f);
            else
                emit = nose + new Vector3(offset * 2.2f, -0.3f, 0f);
            if (first) { primaryEmit = emit; first = false; }
            float spd = speed * (1f + Random.Range(-0.03f, 0.03f));
            Vector2 vel = GameMath.RotateDeg(Vector2.up * spd, Random.Range(-0.6f, 0.6f));
            LaunchBullet(emit, vel,
                Vector3.one * 0.85f, 0.85f, stats.Damage, stats.Pierce, ProjectileStyle.Pea,
                stats.SlowFactor, stats.SlowDuration, stats.SplashRadius);
        }
        fireCooldown = stats.Cooldown;
        AddRecoil(0.018f);
        if (manager != null)
        {
            manager.SpawnMuzzleFlash(primaryEmit, WeaponInfo.ColorFor(WeaponType.MachineGun), Vector2.up);
            if (volleyCounter % 3 == 0) manager.SpawnMuzzleSmoke(primaryEmit, Vector2.up);
        }
        if (manager.Audio != null) manager.Audio.PlayPulseShoot();
    }

    private void FireMissiles(Vector3 nose, int lvl)
    {
        WeaponInfo.Stats stats = WeaponInfo.StatsFor(WeaponType.Missiles, lvl);
        int count = lvl >= 3 ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            float side = count == 1 ? 0f : (i == 0 ? -0.35f : 0.35f);
            float ang = count == 1 ? 0f : (i == 0 ? -10f : 10f);
            float rad = ang * Mathf.Deg2Rad;
            // Soft launch at 5.5 u/s; the Missile motion profile thrusts it to ~13 cruise.
            Vector2 vel = GameMath.RotateDeg(new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 5.5f, Random.Range(-2f, 2f));
            LaunchBullet(nose + new Vector3(side, -0.1f, 0f), vel,
                Vector3.one, 1f, stats.Damage, stats.Pierce, ProjectileStyle.Missile,
                stats.SlowFactor, stats.SlowDuration, stats.SplashRadius);
        }
        fireCooldown = stats.Cooldown;
        AddRecoil(0.13f);
        if (manager != null)
        {
            manager.SpawnMuzzleFlash(nose, WeaponInfo.ColorFor(WeaponType.Missiles), Vector2.up);
            manager.SpawnMuzzleSmoke(nose, Vector2.up);
        }
        if (manager.Audio != null) manager.Audio.PlayMissileLaunch();
    }

    private void FireLaser(Vector3 nose, float dt)
    {
        if (beam == null) return;
        float dps = WeaponInfo.StatsFor(WeaponType.Laser, 1).DamagePerSecond;
        if (!laserActive)
        {
            laserActive = true;
            laserImpactTimer = 0f;
            laserShakeTimer = 0f;
            if (manager != null && manager.Audio != null) manager.Audio.StartLaser();
        }
        float endpointTop = manager != null ? manager.TopY + 0.5f : nose.y + 8f;
        bool hitAny = false;
        if (manager != null && manager.Director != null && dt > 0f)
        {
            // Prune accumulator entries for dead/gone invaders.
            var stale = new System.Collections.Generic.List<Invader>();
            foreach (var kv in laserDamage)
                if (kv.Key == null || !kv.Key.IsAlive) stale.Add(kv.Key);
            foreach (Invader s in stale) laserDamage.Remove(s);

            var all = manager.Director.AllInvaders;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Invader inv = all[i];
                if (inv == null || !inv.IsAlive) continue;
                Vector3 ip = inv.transform.position;
                if (ip.y + inv.HalfExtents.y < nose.y) continue;
                if (Mathf.Abs(ip.x - nose.x) > inv.HalfExtents.x + 0.32f) continue;
                hitAny = true;
                endpointTop = Mathf.Max(endpointTop, ip.y + inv.HalfExtents.y);
                if (inv.IsShielded) continue;
                float acc = (laserDamage.TryGetValue(inv, out float v) ? v : 0f) + dps * dt;
                while (acc >= 1f && inv.IsAlive)
                {
                    acc -= 1f;
                    manager.Director.DamageInvader(inv, ip, 1);
                }
                if (inv.IsAlive) laserDamage[inv] = acc;
                else laserDamage.Remove(inv);
            }
        }
        Vector3 endpoint = new Vector3(nose.x, endpointTop, nose.z);
        beam.SetBeam(nose, endpoint);
        if (hitAny)
        {
            laserImpactTimer -= dt;
            if (laserImpactTimer <= 0f)
            {
                laserImpactTimer = 0.06f;
                if (manager != null) manager.SpawnHitSparks(endpoint, WeaponInfo.ColorFor(WeaponType.Laser), 0.8f);
            }
            laserShakeTimer -= dt;
            if (laserShakeTimer <= 0f && manager != null)
            {
                laserShakeTimer = 0.1f;
                manager.AddCameraShake(0.015f);
            }
        }
    }

    public void StopLaserFx()
    {
        if (beam != null) beam.Hide();
        laserActive = false;
        laserDamage.Clear();
        if (manager != null && manager.Audio != null) manager.Audio.StopLaser();
    }

    private void FireLightning(Vector3 nose, int lvl)
    {
        WeaponInfo.Stats stats = WeaponInfo.StatsFor(WeaponType.LightningGun, lvl);
        Invader primary = FindNearestEnemy(nose, 12f, null);
        if (primary == null)
        {
            if (lightning != null)
            {
                var fizzle = new System.Collections.Generic.List<Vector3>
                {
                    nose,
                    nose + Vector3.up * 1.8f,
                };
                lightning.Strike(fizzle);
            }
            fireCooldown = 0.15f; // fizzle (no target) recharges faster than a landed chain
            if (manager.Audio != null) manager.Audio.PlayZap();
            return;
        }

        var struck = new System.Collections.Generic.List<Invader>();
        var points = new System.Collections.Generic.List<Vector3> { nose };
        Invader current = primary;
        int damage = stats.Damage;
        int maxChain = lvl + 1;
        while (current != null && struck.Count < maxChain)
        {
            struck.Add(current);
            Vector3 c = current.transform.position;
            points.Add(c);
            manager.Director.DamageInvader(current, c, damage);
            damage = Mathf.Max(1, damage - 1);
            current = FindNearestEnemy(c, 3.2f, struck);
        }

        if (lightning != null) lightning.Strike(points);
        AddRecoil(0.03f);
        fireCooldown = stats.Cooldown;
        if (manager.Audio != null) manager.Audio.PlayZap();
    }

    private Invader FindNearestEnemy(Vector3 from, float maxDist, System.Collections.Generic.List<Invader> exclude)
    {
        if (manager == null || manager.Director == null) return null;
        Invader best = null;
        float bestSq = maxDist * maxDist;
        foreach (Invader inv in manager.Director.AllInvaders)
        {
            if (!inv.IsAlive) continue;
            if (exclude != null && exclude.Contains(inv)) continue;
            float sq = (inv.transform.position - from).sqrMagnitude;
            if (sq < bestSq)
            {
                bestSq = sq;
                best = inv;
            }
        }
        return best;
    }

    private void FireNeutronLance(Vector3 nose, int lvl)
    {
        WeaponInfo.Stats stats = WeaponInfo.StatsFor(WeaponType.NeutronLance, lvl);
        Vector2 vel = GameMath.RotateDeg(Vector2.up * (16f * (1f + Random.Range(-0.01f, 0.01f))), Random.Range(-0.3f, 0.3f));
        LaunchBullet(nose, vel, new Vector3(0.7f, 1.6f, 0.7f), 0.6f, stats.Damage, stats.Pierce,
            ProjectileStyle.Orb, stats.SlowFactor, stats.SlowDuration, stats.SplashRadius);
        fireCooldown = stats.Cooldown;
        AddRecoil(0.09f);
        if (manager != null)
        {
            manager.SpawnMuzzleFlash(nose, WeaponInfo.ColorFor(WeaponType.NeutronLance), Vector2.up);
            manager.SpawnMuzzleSmoke(nose, Vector2.up);
        }
        if (manager.Audio != null) manager.Audio.PlayNeutronShoot();
    }

    private void LaunchBullet(Vector3 pos, Vector2 velocity, Vector3 modelScale,
        float extentsScale, int damage, int pierce, ProjectileStyle style,
        float slowFactor, float slowDuration, float splashRadius)
    {
        Projectile bullet = manager.GetProjectile(ProjectileKind.PlayerBullet);
        bullet.Launch(pos, velocity, modelScale, extentsScale, damage, pierce,
            style, slowFactor, slowDuration, splashRadius, CurrentVelocity, 0f);
    }
}
