using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scrolling-wave enemy director. A wave is a queue of squads spawned above
/// the screen in distinct formations (line, V, sine, ...). Enemies fly down,
/// are shot, escape off the bottom (no penalty), or crash into the player.
/// A wave is finished when the queue is empty and no invaders remain alive.
/// </summary>
public class EnemyWaveDirector : MonoBehaviour
{
    private enum FormationKind { Line, Vee, Sine, Dive, Sweep, Hold, Carrier }

    public bool Active { get; set; }
    public List<Invader> AllInvaders { get; } = new List<Invader>();
    public int AliveCount => AllInvaders.Count;
    public bool IsWaveFinished => waveRunning && queue.Count == 0 && AllInvaders.Count == 0;

    private static readonly Color[] TypeColors =
    {
        new Color(0.72f, 0.22f, 0.95f),  // squid (elite) — purple
        new Color(0.15f, 0.65f, 0.95f),  // crab — cyan blue
        new Color(0.15f, 0.85f, 0.35f),  // octopus — green
        new Color(1f, 0.55f, 0.2f),      // carrier (fallback model tint) — orange
        new Color(1f, 0.35f, 0.3f),      // capital ship (fallback model tint) — red
    };

    private GameManager manager;
    private readonly Queue<FormationKind> queue = new Queue<FormationKind>();
    private FormationKind lastKind;
    private bool waveRunning;
    private int wave;
    private float spawnTimer;
    private float bombTimer = 1.5f;
    private Invader carrierRef;
    private float carrierMiniTimer;
    private bool carrierSpawnedThisWave;
    private Invader capitalRef;
    private float capitalTimer = 30f;
    private float capitalBombTimer;
    private float capitalSmokeTimer;
    private int capitalMaxHealth;
    private GameObject carrierPrefab;
    private GameObject[] mothershipPrefabs;
    private bool bossWarmed;
    /// <summary>Jackpot capital hulls used for the Mothership crosser (random pick per appearance).</summary>
    private static readonly string[] MothershipShips = { "Meridian", "Sovereign" };

    /// <summary>Per-kill pickup drop chance (carrier always drops).</summary>
    private const float PickupDropChance = 0.20f;
    /// <summary>Share of drops that are weapon pickups (rest are Life).</summary>
    private const float WeaponDropShare = 0.75f;

    private void Awake()
    {
        manager = FindAnyObjectByType<GameManager>();
        PreloadBossAssets();
    }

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

    private float SpeedScale => Mathf.Min(1.3f, 1f + (wave - 1) * 0.035f);

    // Global descent slowdown for squad patterns; kamikaze divers and the
    // capital-ship crossing keep their full speed.
    private const float DescentSpeedFactor = 0.7f;

    public void StartWave(int waveNumber)
    {
        ClearAll();
        wave = waveNumber;
        BuildQueue();
        waveRunning = true;
        spawnTimer = 0.8f;
        bombTimer = 1.5f;
        carrierRef = null;
        carrierSpawnedThisWave = false;
        carrierMiniTimer = 5f;
        if (wave == 1) capitalTimer = 30f;
        if (wave == 1 && !bossWarmed)
        {
            bossWarmed = true;
            StartCoroutine(WarmupBosses());
        }
    }

    public void ClearAll()
    {
        waveRunning = false;
        capitalRef = null;
        queue.Clear();
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
        AllInvaders.Clear();
    }

    private List<FormationKind> GetUnlockedPatterns()
    {
        var pool = new List<FormationKind> { FormationKind.Line, FormationKind.Vee };
        if (wave >= 2) pool.Add(FormationKind.Sine);
        if (wave >= 3) pool.Add(FormationKind.Dive);
        if (wave >= 4)
        {
            pool.Add(FormationKind.Sweep);
            pool.Add(FormationKind.Hold);
        }
        return pool;
    }

    private void BuildQueue()
    {
        var kinds = new List<FormationKind>();
        if (wave == 1)
        {
            kinds.Add(FormationKind.Line);
            kinds.Add(FormationKind.Vee);
            kinds.Add(FormationKind.Line);
        }
        else
        {
            List<FormationKind> pool = GetUnlockedPatterns();
            int count = Mathf.Min(3 + wave, 8);
            FormationKind prev = lastKind;
            bool hasPrev = kinds.Count > 0;
            for (int i = 0; i < count; i++)
            {
                FormationKind pick;
                int guard = 0;
                do
                {
                    pick = pool[Random.Range(0, pool.Count)];
                    guard++;
                } while (hasPrev && pick == prev && guard < 8);
                kinds.Add(pick);
                prev = pick;
                hasPrev = true;
            }
        }
        if (wave >= 3 && kinds.Count > 0 && !kinds.Contains(FormationKind.Carrier))
            kinds.Insert(kinds.Count / 2, FormationKind.Carrier);

        foreach (FormationKind kind in kinds)
        {
            queue.Enqueue(kind);
            lastKind = kind;
        }
    }

    private void Update()
    {
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        if (manager == null || !Active || manager.State != GameManager.StateType.Playing) return;

        if (waveRunning && queue.Count > 0)
        {
            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnNext();
                spawnTimer = Random.Range(1.6f, 3.2f) * Mathf.Max(0.6f, 1f - (wave - 1) * 0.05f);
            }
        }

        // Despawn invaders that escaped off the bottom (no penalty).
        for (int i = AllInvaders.Count - 1; i >= 0; i--)
        {
            Invader inv = AllInvaders[i];
            if (inv == null || !inv.IsAlive)
            {
                AllInvaders.RemoveAt(i);
                continue;
            }
            Vector3 invPos = inv.transform.position;
            bool escaped = invPos.y < manager.BottomY - 1.3f ||
                           (inv.TypeIndex == 4 && Mathf.Abs(invPos.x) > manager.HalfWidth + 2.8f) ||
                           (inv.IsFleeing && (invPos.y > manager.TopY + 1.3f ||
                                              Mathf.Abs(invPos.x) > manager.HalfWidth + 1.5f));
            if (escaped)
            {
                AllInvaders.RemoveAt(i);
                inv.IsAlive = false;
                if (inv == carrierRef) carrierRef = null;
                if (inv == capitalRef) capitalRef = null;
                Destroy(inv.gameObject);
            }
        }

        if (AllInvaders.Count > 0)
        {
            bombTimer -= Time.deltaTime;
            if (bombTimer <= 0f)
            {
                bombTimer = manager.BombInterval() * Random.Range(0.7f, 1.5f);
                DropBombFront();
            }
        }

        // Carrier launches dive minis from its hatch while holding.
        if (carrierRef != null && carrierRef.IsAlive && carrierRef.IsHolding)
        {
            carrierMiniTimer -= Time.deltaTime;
            if (carrierMiniTimer <= 0f && AllInvaders.Count < 14)
            {
                carrierMiniTimer = 6f;
                SpawnCarrierMinis();
            }
        }

        // F3 Corvette capital ship: periodic hostile crossing at the top.
        if (capitalRef == null)
        {
            capitalTimer -= Time.deltaTime;
            if (capitalTimer <= 0f && wave >= 2) SpawnCapital();
        }
        else
        {
            Vector3 cp = capitalRef.transform.position;
            capitalBombTimer -= Time.deltaTime;
            if (capitalBombTimer <= 0f)
            {
                capitalBombTimer = Random.Range(1.6f, 2.4f);
                bool spread = capitalRef.Health * 2 <= capitalMaxHealth;
                DropCapitalBombs(cp, spread);
            }
            if (capitalRef.Health * 2 <= capitalMaxHealth)
            {
                capitalSmokeTimer -= Time.deltaTime;
                if (capitalSmokeTimer <= 0f)
                {
                    capitalSmokeTimer = 0.35f;
                    Vector3 off = new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(-0.8f, 0.8f), 0f);
                    manager.SpawnExplosion(cp + off, new Color(0.55f, 0.55f, 0.6f), 0.7f);
                }
            }
        }
    }

    private void SpawnNext()
    {
        FormationKind kind = queue.Dequeue();
        lastKind = kind;
        switch (kind)
        {
            case FormationKind.Vee: SpawnVee(); break;
            case FormationKind.Sine: SpawnSine(); break;
            case FormationKind.Dive: SpawnDiveColumn(); break;
            case FormationKind.Sweep: SpawnSweep(); break;
            case FormationKind.Hold: SpawnHolders(); break;
            case FormationKind.Carrier: SpawnCarrier(); break;
            default: SpawnLine(); break;
        }
    }

    private static int PointsForType(int type) => type == 0 ? 30 : (type == 1 ? 20 : (type == 4 ? 500 : (type == 3 ? 300 : 10)));

    private Invader SpawnInvader(Vector3 worldPos, int type, EnemyBehavior behavior, float moveSpeed, string shipName = null,
        EnemyArchetype archetype = EnemyArchetype.Standard, int health = 1)
    {
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        GameObject go = new GameObject("Enemy_t" + type + "_" + behavior);
        go.transform.SetParent(transform, false);
        go.transform.position = worldPos;
        Invader inv = go.AddComponent<Invader>();
        inv.ShipPrefabName = shipName;
        inv.Archetype = archetype;
        inv.Initialize(0, 0, type, PointsForType(type), TypeColors[type]);
        if (health != 1) inv.SetHealth(health);
        inv.ManagerRef = manager;
        inv.Behavior = behavior;
        float descentFactor = (behavior == EnemyBehavior.Diver || type == 4) ? 1f : DescentSpeedFactor;
        inv.MoveSpeed = moveSpeed * SpeedScale * descentFactor;
        inv.BaseX = worldPos.x;
        AllInvaders.Add(inv);
        return inv;
    }

    private float RandomCenterX(float span, float extraMargin)
    {
        float limit = manager.HalfWidth - 1.0f - span * 0.5f - extraMargin;
        limit = Mathf.Max(0f, limit);
        return Random.Range(-limit, limit);
    }

    private void SpawnLine()
    {
        int count = Random.Range(5, 8);
        if (wave >= 5) count = Mathf.Min(count + 1, 9);
        const float spacing = 1.05f;
        float span = (count - 1) * spacing;
        float centerX = RandomCenterX(span, 0f);
        float y = manager.TopY + 0.9f;
        for (int i = 0; i < count; i++)
        {
            int type = (i == count / 2) ? 0 : 1;
            float x = centerX + (i - (count - 1) * 0.5f) * spacing;
            bool isCenter = type == 0;
            SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Descend, 1.15f, shipName: type == 0 ? "Kestrel" : "Azurite",
                archetype: isCenter ? EnemyArchetype.ArmoredElite : EnemyArchetype.Standard,
                health: isCenter ? (wave == 1 ? 2 : 3) : 1);
        }
    }

    private void SpawnVee()
    {
        float centerX = Random.Range(-3f, 3f);
        centerX = Mathf.Clamp(centerX, -(manager.HalfWidth - 3.5f), manager.HalfWidth - 3.5f);
        float leaderY = manager.TopY + 0.8f;

        Invader leader = SpawnInvader(new Vector3(centerX, leaderY, 0f), 0, EnemyBehavior.Sine, 1.25f, shipName: "Kestrel",
            archetype: EnemyArchetype.ArmoredElite, health: 3);
        leader.SineAmplitude = 0.35f;
        leader.SineFrequency = 0.8f;
        leader.SinePhase = 0f;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 1; i <= 2; i++)
            {
                Vector3 pos = new Vector3(centerX + side * i * 1.05f, leaderY + i * 0.75f, 0f);
                Invader wing = SpawnInvader(pos, 1, EnemyBehavior.Sine, 1.25f, shipName: "Azurite");
                wing.SineAmplitude = 0.35f;
                wing.SineFrequency = 0.8f;
                wing.SinePhase = 0f;
            }
        }
    }

    private void SpawnSine()
    {
        int count = 6;
        const float spacing = 1.05f;
        const float amp = 1.4f;
        float span = (count - 1) * spacing;
        float centerX = RandomCenterX(span, amp);
        float y = manager.TopY + 0.9f;
        for (int i = 0; i < count; i++)
        {
            int type = (i == count / 2 || i == count / 2 - 1) ? 1 : 2;
            float x = centerX + (i - (count - 1) * 0.5f) * spacing;
            bool shielded = wave >= 4 && Random.value < 0.25f;
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Sine, 1.05f, shipName: "Starling",
                archetype: shielded ? EnemyArchetype.Shielded : EnemyArchetype.Standard);
            inv.SineAmplitude = amp;
            inv.SineFrequency = 1.6f;
            inv.SinePhase = i * 0.6f;
        }
    }

    private void SpawnDiveColumn()
    {
        int count = Random.Range(4, 7);
        float x = Random.Range(-(manager.HalfWidth - 2f), manager.HalfWidth - 2f);
        for (int i = 0; i < count; i++)
        {
            float y = manager.TopY + 0.9f + i * 1.15f;
            int type = i == 0 ? 1 : (i == count - 1 ? 0 : 2);
            bool isTailCoward = wave >= 3 && count > 1 && i == count - 1;
            if (isTailCoward) type = 2;
            string ship = isTailCoward ? "Dustwing" : (type == 0 ? "Hornet" : "Lancer");
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.DiveColumn, 1.35f, shipName: ship,
                archetype: isTailCoward ? EnemyArchetype.Coward : EnemyArchetype.Standard,
                health: isTailCoward ? 2 : 1);
            inv.WillDive = (i == 0);
            inv.DiveTriggerY = 2.2f;
        }
    }

    private void SpawnSweep()
    {
        float side = Random.value < 0.5f ? -1f : 1f;
        float anchorX = side * (manager.HalfWidth - 1.6f);
        float y0 = manager.TopY + 0.9f;
        for (int i = 0; i < 4; i++)
        {
            float spawnX = anchorX - side * i * 1.05f;
            float spawnY = y0 + i * 0.25f;
            Invader inv = SpawnInvader(new Vector3(spawnX, spawnY, 0f), 1, EnemyBehavior.Waypoint, 1.7f, shipName: "Nightjar");
            Vector3 mid = new Vector3(spawnX * 0.45f, 2.0f, 0f);
            Vector3 exit = new Vector3(mid.x, manager.BottomY - 2.5f, 0f);
            inv.SetWaypoints(new[] { mid, exit });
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

    private void SpawnHolders()
    {
        const float spacing = 1.3f;
        float centerX = RandomCenterX((3 - 1) * spacing, 1.0f);
        float[] holdYs = { 1.7f, 2.1f, 1.4f };
        int[] types = { 1, 0, 1 };
        for (int i = 0; i < 3; i++)
        {
            float x = centerX + (i - 1) * spacing;
            bool isCenter = i == 1;
            EnemyArchetype arch = EnemyArchetype.Gunner;
            int hp = 1;
            if (isCenter)
            {
                if (wave % 2 == 1) { arch = EnemyArchetype.ArmoredElite; hp = 3; }
                else arch = EnemyArchetype.Shielded;
            }
            Invader inv = SpawnInvader(new Vector3(x, manager.TopY + 1.0f, 0f), types[i], EnemyBehavior.Holder, 1.45f,
                shipName: types[i] == 0 ? "Bulwark" : "Sentry", archetype: arch, health: hp);
            inv.HoldY = holdYs[i];
            inv.HoldTime = Random.Range(7f, 10f);
            inv.ShootInterval = Random.Range(1.5f, 2.2f);
            inv.StrafeAmplitude = 0.9f;
            inv.StrafeFrequency = 0.55f;
        }
    }

    /// <summary>Front-most shooter selection: lowest invader in its x-neighbourhood.</summary>
    private void DropBombFront()
    {
        if (manager == null || AllInvaders.Count == 0) return;
        var candidates = new List<Invader>();
        foreach (Invader inv in AllInvaders)
        {
            if (inv.Behavior == EnemyBehavior.Diver || inv.Behavior == EnemyBehavior.Holder ||
                inv.Behavior == EnemyBehavior.Flee) continue;
            Vector3 p = inv.transform.position;
            if (p.y > manager.TopY) continue;
            bool blocked = false;
            foreach (Invader other in AllInvaders)
            {
                if (other == inv) continue;
                Vector3 op = other.transform.position;
                if (Mathf.Abs(op.x - p.x) < 0.55f && op.y < p.y - 0.1f)
                {
                    blocked = true;
                    break;
                }
            }
            if (!blocked) candidates.Add(inv);
        }
        if (candidates.Count == 0) return;
        Invader shooter = candidates[Random.Range(0, candidates.Count)];
        Vector3 sp = shooter.transform.position;
        manager.LaunchBombAt(new Vector3(sp.x, sp.y - 0.55f, sp.z), shooter.CurrentVelocity);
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

    /// <summary>Applies one bullet hit. Returns true if the invader died.</summary>
    public bool DamageInvader(Invader inv, Vector3 hitPos, int damage = 1,
        float slowFactor = 1f, float slowDuration = 0f, Vector2 impactDir = default)
    {
        if (inv == null || !inv.IsAlive) return true;
        bool wasCarrier = inv.TypeIndex == 3;
        Vector3 center = inv.transform.position;
        bool died = inv.TakeDamage(hitPos, damage, slowFactor, slowDuration, impactDir);
        if (!died) return false;

        ExplodeInvader(inv, true);
        if (wasCarrier && manager != null)
        {
            manager.SpawnExplosion(center + new Vector3(-0.8f, 0.4f, 0f), inv.DisplayColor, 1.6f);
            manager.SpawnExplosion(center + new Vector3(0.8f, -0.3f, 0f), inv.DisplayColor, 1.6f);
            manager.AddCameraShake(0.6f);
            if (manager.Audio != null) manager.Audio.PlayExplosion();
        }
        return true;
    }

    /// <summary>Radial splash damage around a point (missile impacts). Iterates a copy because kills mutate AllInvaders.</summary>
    public void DamageInvaderSplash(Vector3 center, float radius, int damage, Invader exclude)
    {
        if (radius <= 0f || manager == null) return;
        var copy = new List<Invader>(AllInvaders);
        foreach (Invader inv in copy)
        {
            if (inv == null || !inv.IsAlive || inv == exclude) continue;
            Vector2 delta = (Vector2)(inv.transform.position - center);
            if (delta.sqrMagnitude > radius * radius) continue;
            DamageInvader(inv, inv.transform.position, damage);
        }
    }

    public void ExplodeInvader(Invader inv, bool awardPoints)
    {
        if (inv == null || !inv.IsAlive) return;
        inv.IsAlive = false;
        if (inv == carrierRef) carrierRef = null;
        if (inv == capitalRef) capitalRef = null;
        AllInvaders.Remove(inv);
        if (manager != null)
        {
            manager.SpawnExplosion(inv.transform.position, inv.DisplayColor, 1f);
            if (awardPoints)
            {
                if (manager.Audio != null) manager.Audio.PlayInvaderHit();
                int totalPoints = inv.Points + (inv.Archetype == EnemyArchetype.Coward && inv.IsFleeing ? 20 : 0);
                manager.AddScore(totalPoints);
                manager.SpawnFloatingScore(inv.transform.position, totalPoints, inv.DisplayColor);

                bool guaranteed = inv.TypeIndex == 3 || inv.TypeIndex == 4; // carrier + capital always drop
                if (guaranteed || Random.value < PickupDropChance)
                    manager.RollGiftDrop(inv.transform.position);
            }
            else if (manager.Audio != null)
            {
                manager.Audio.PlayExplosion();
            }
        }
        Destroy(inv.gameObject);
    }
}
