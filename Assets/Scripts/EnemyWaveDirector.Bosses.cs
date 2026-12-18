using System.Collections.Generic;
using UnityEngine;

/// <summary>Partial of EnemyWaveDirector (bosses). See EnemyWaveDirector.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class EnemyWaveDirector
{
    // Boss visual scale + hitboxes are linked via ShipCatalog.BossScale (single knob there).

    /// <summary>Loads carrier + mothership prefabs once at startup so spawns never hitch on disk loads.</summary>
    private void PreloadBossAssets()
    {
        carrierPrefab = ShipCatalog.Load(ShipCatalog.Ironhold);
        mothershipPrefabs = new GameObject[ShipCatalog.Motherships.Length];
        for (int i = 0; i < ShipCatalog.Motherships.Length; i++)
            mothershipPrefabs[i] = ShipCatalog.Load(ShipCatalog.Motherships[i]);
    }

    /// <summary>Forces mesh upload + shader variant compilation during the wave intro, invisibly.</summary>
    private System.Collections.IEnumerator WarmupBosses()
    {
        var prefabs = new System.Collections.Generic.List<GameObject>();
        if (carrierPrefab != null) prefabs.Add(carrierPrefab);
        if (mothershipPrefabs != null)
            foreach (GameObject p in mothershipPrefabs) if (p != null) prefabs.Add(p);
        if (prefabs.Count == 0) yield break;

        // Stage far outside the gameplay view (the main camera only spans y in [-TopY, TopY])
        // and render through a temporary camera into a 1x1 texture, so the warm-up frames
        // never appear on screen while still exercising the real mesh/material pipeline.
        Vector3 origin = new(0f, -1000f, 0f);
        RenderTexture warmTarget = RenderTexture.GetTemporary(1, 1, 16);
        GameObject camGo = new("BossWarmupCamera");
        Camera warmCam = camGo.AddComponent<Camera>();
        if (Camera.main != null) warmCam.CopyFrom(Camera.main);
        warmCam.transform.SetPositionAndRotation(origin + new Vector3(0f, 0f, -10f), Quaternion.identity);
        warmCam.clearFlags = CameraClearFlags.SolidColor;
        warmCam.backgroundColor = Color.black;
        warmCam.targetTexture = warmTarget;

        foreach (GameObject prefab in prefabs)
        {
            GameObject warm = Instantiate(prefab);
            warm.transform.position = origin;
            yield return null;
            Destroy(warm);
            yield return null;
        }

        warmCam.targetTexture = null;
        Destroy(camGo);
        RenderTexture.ReleaseTemporary(warmTarget);
    }

    private void SpawnCapital()
    {
        if (capitalRef != null && capitalRef.IsAlive) return;
        if (CarrierActive)
        {
            capitalTimer = 5f;
            return;
        }
        if (manager.Ufo != null && manager.Ufo.IsActive)
        {
            capitalTimer = 5f;
            return;
        }

        float side = Random.value < 0.5f ? -1f : 1f;
        string mothershipName = ShipCatalog.RandomMothership();
        Vector2 halves = ShipCatalog.MothershipHalfExtents(mothershipName);
        // Spawn just outside the view (hull fully off-screen) to avoid pop-in at 2x hull width.
        Vector3 pos = new(side * (manager.HalfWidth + halves.x + 0.4f), 3.8f, 0f);
        Invader inv = SpawnInvader(pos, EnemyType.Capital, EnemyBehavior.Waypoint, 0.75f, shipName: mothershipName,
            archetype: EnemyArchetype.Mothership, health: Mathf.Min(60, 36 + wave * 2));
        inv.transform.localScale = Vector3.one * ShipCatalog.BossScale;
        capitalMaxHealth = inv.MaxHealth;
        inv.HalfExtents = ShipCatalog.MothershipHalfExtents(mothershipName);

        // Nose-down prep + roll toward travel direction (verified in playtest screenshots).
        inv.RollModel(side < 0f ? 90f : -90f);
        Vector3 exit = new(-side * (manager.HalfWidth + halves.x + 0.8f), 3.8f, 0f);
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
        if (CapitalActive) return;
        carrierSpawnedThisWave = true;

        float x = Random.Range(-2f, 2f);
        Vector3 pos = new(x, manager.TopY + 2.4f, 0f);
        Invader inv = SpawnInvader(pos, EnemyType.Carrier, EnemyBehavior.Holder, 1.05f, shipName: ShipCatalog.Ironhold,
            archetype: EnemyArchetype.MotherCarrier, health: Mathf.Min(24, 12 + (wave - 1) * 2));
        inv.transform.localScale = Vector3.one * ShipCatalog.BossScale;
        // Hitbox linked to visual scale via ShipCatalog.BossScale (measured visual bounds x scale).
        inv.HalfExtents = ShipCatalog.CarrierHalfExtents;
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
            Vector3 pos = new(c.x + side * 0.5f, c.y - 1.6f, 0f);
            Invader mini = SpawnInvader(pos, EnemyType.Octopus, EnemyBehavior.Diver, 1.3f, shipName: ShipCatalog.Dustwing,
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
