using System.Collections.Generic;
using UnityEngine;

/// <summary>Partial of EnemyWaveDirector (bosses). See EnemyWaveDirector.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class EnemyWaveDirector
{
    /// <summary>Loads carrier + mothership prefabs once at startup so spawns never hitch on disk loads.</summary>
    private void PreloadBossAssets()
    {
        carrierPrefab = Resources.Load<GameObject>("Ships/Ironhold");
        mothershipPrefabs = new GameObject[MothershipShips.Length];
        for (int i = 0; i < MothershipShips.Length; i++)
            mothershipPrefabs[i] = Resources.Load<GameObject>("Ships/" + MothershipShips[i]);
    }

    /// <summary>Forces mesh upload + shader variant compilation during the wave intro, offscreen.</summary>
    private System.Collections.IEnumerator WarmupBosses()
    {
        var prefabs = new System.Collections.Generic.List<GameObject>();
        if (carrierPrefab != null) prefabs.Add(carrierPrefab);
        if (mothershipPrefabs != null)
            foreach (GameObject p in mothershipPrefabs) if (p != null) prefabs.Add(p);
        foreach (GameObject prefab in prefabs)
        {
            GameObject warm = Instantiate(prefab);
            warm.transform.position = new Vector3(0f, -4.5f, 5f);
            yield return null;
            Destroy(warm);
            yield return null;
        }
    }

    private void SpawnCapital()
    {
        if (capitalRef != null && capitalRef.IsAlive) return;
        if (manager.Ufo != null && manager.Ufo.IsActive)
        {
            capitalTimer = 5f;
            return;
        }

        float side = Random.value < 0.5f ? -1f : 1f;
        // Spawn just outside the view but INSIDE the side-exit despawn threshold (HalfWidth + 2.8).
        Vector3 pos = new Vector3(side * (manager.HalfWidth + 2.4f), 3.8f, 0f);
        string mothershipName = MothershipShips[Random.Range(0, MothershipShips.Length)];
        Invader inv = SpawnInvader(pos, 4, EnemyBehavior.Waypoint, 0.75f, shipName: mothershipName,
            archetype: EnemyArchetype.Mothership, health: Mathf.Min(60, 36 + wave * 2));
        capitalMaxHealth = inv.MaxHealth;
        // Measured post-roll bounds: Meridian 5.00 x 1.77, Sovereign 5.00 x 1.98 (slight pad).
        inv.HalfExtents = mothershipName == "Sovereign"
            ? new Vector2(2.5f, 1.0f)
            : new Vector2(2.5f, 0.9f);

        // Nose-down prep + roll toward travel direction (verified in playtest screenshots).
        inv.RollModel(side < 0f ? 90f : -90f);
        Vector3 exit = new Vector3(-side * (manager.HalfWidth + 3.5f), 3.8f, 0f);
        inv.SetWaypoints(new[] { exit });

        capitalRef = inv;
        capitalBombTimer = 1.2f;
        capitalSmokeTimer = 0.4f;
        capitalTimer = Random.Range(50f, 80f);
    }

    private void DropCapitalBombs(Vector3 center, bool spread)
    {
        float dropY = capitalRef != null ? capitalRef.HalfExtents.y + 0.1f : 0.85f;
        Vector3 origin = center + new Vector3(0f, -dropY, 0f);
        Vector2 shipVel = capitalRef != null ? capitalRef.CurrentVelocity : Vector2.zero;
        manager.LaunchBombAt(origin, shipVel);
        if (!spread) return;
        foreach (float ang in new[] { -12f, 12f })
        {
            Projectile bomb = manager.GetProjectile(ProjectileKind.EnemyBomb);
            float rad = ang * Mathf.Deg2Rad;
            Vector2 vel = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)) * (manager.EnemyBombSpeed * 0.62f);
            bomb.Launch(origin, vel, Vector3.one, 1f, 1, 0, ProjectileStyle.EggBomb, 1f, 0f, 0f,
                shipVel, manager.EnemyBombSpeed);
        }
    }

    private void SpawnCarrier()
    {
        if (carrierSpawnedThisWave) return;
        carrierSpawnedThisWave = true;

        float x = Random.Range(-2f, 2f);
        Vector3 pos = new Vector3(x, manager.TopY + 2.4f, 0f);
        Invader inv = SpawnInvader(pos, 3, EnemyBehavior.Holder, 1.05f, shipName: "Ironhold",
            archetype: EnemyArchetype.MotherCarrier, health: Mathf.Min(24, 12 + (wave - 1) * 2));
        // Measured Ironhold bounds 1.52 x 3.75 (slight pad).
        inv.HalfExtents = new Vector2(0.78f, 1.88f);
        inv.HoldY = 2.3f;
        inv.HoldTime = 14f;
        inv.ShootInterval = 1.6f;
        inv.StrafeAmplitude = 1.1f;
        inv.StrafeFrequency = 0.4f;

        carrierRef = inv;
        carrierMiniTimer = 4f;
    }

    private void SpawnCarrierMinis()
    {
        if (carrierRef == null) return;
        Vector3 c = carrierRef.transform.position;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 pos = new Vector3(c.x + side * 0.5f, c.y - 1.6f, 0f);
            Invader mini = SpawnInvader(pos, 2, EnemyBehavior.Diver, 1.3f, shipName: "Dustwing",
                archetype: EnemyArchetype.Diver);
            Vector3 target = manager.Player != null
                ? manager.Player.transform.position
                : pos + Vector3.down * 5f;
            mini.LaunchDiveAt(target);
        }
    }

    /// <summary>Boss HUD exposure: capital mothership takes priority over the carrier.</summary>
    public string BossName =>
        capitalRef != null && capitalRef.IsAlive ? "MOTHERSHIP" :
        carrierRef != null && carrierRef.IsAlive ? "MOTHER DREADNOUGHT" : "";

    public float BossHealthFraction
    {
        get
        {
            Invader boss = capitalRef != null && capitalRef.IsAlive ? capitalRef :
                           carrierRef != null && carrierRef.IsAlive ? carrierRef : null;
            if (boss == null || boss.MaxHealth <= 0) return 0f;
            return Mathf.Clamp01((float)boss.Health / boss.MaxHealth);
        }
    }
}
