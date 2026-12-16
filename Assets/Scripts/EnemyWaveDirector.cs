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
    private GameObject capitalPrefab;
    private Material[] capitalMats;
    private bool capitalWarmed;
    private static readonly string[] CapitalColors = { "Red", "Grey", "Green", "Yellow" };

    /// <summary>Per-kill pickup drop chance (carrier always drops).</summary>
    private const float PickupDropChance = 0.20f;
    /// <summary>Share of drops that are weapon pickups (rest are Life).</summary>
    private const float WeaponDropShare = 0.75f;

    private void Awake()
    {
        manager = FindAnyObjectByType<GameManager>();
        PreloadCapitalAssets();
    }

    /// <summary>Loads corvette prefab + colour materials once at startup so spawns never hitch on disk loads.</summary>
    private void PreloadCapitalAssets()
    {
        capitalPrefab = Resources.Load<GameObject>("Ships/F3Corvette");
        capitalMats = new Material[CapitalColors.Length];
        for (int i = 0; i < CapitalColors.Length; i++)
            capitalMats[i] = Resources.Load<Material>("Ships/Materials/F3_" + CapitalColors[i] + "_URP");
    }

    /// <summary>Forces mesh upload + shader variant compilation during the wave intro, offscreen.</summary>
    private System.Collections.IEnumerator WarmupCapital()
    {
        if (capitalPrefab == null) yield break;
        GameObject warm = Instantiate(capitalPrefab);
        warm.transform.position = new Vector3(0f, -4.5f, 5f);
        Renderer[] rends = warm.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < capitalMats.Length; i++)
        {
            if (capitalMats[i] != null)
                foreach (Renderer rend in rends) rend.sharedMaterial = capitalMats[i];
            yield return null;
        }
        Destroy(warm);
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
        if (wave == 1 && !capitalWarmed)
        {
            capitalWarmed = true;
            StartCoroutine(WarmupCapital());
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
                           (inv.TypeIndex == 4 && Mathf.Abs(invPos.x) > manager.HalfWidth + 2.8f);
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

    private Invader SpawnInvader(Vector3 worldPos, int type, EnemyBehavior behavior, float moveSpeed, bool dropship = false, string shipName = null)
    {
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        GameObject go = new GameObject("Enemy_t" + type + "_" + behavior);
        go.transform.SetParent(transform, false);
        go.transform.position = worldPos;
        Invader inv = go.AddComponent<Invader>();
        inv.UseDropshipModel = dropship;
        inv.ShipPrefabName = shipName;
        inv.Initialize(0, 0, type, PointsForType(type), TypeColors[type]);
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
            SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Descend, 1.15f, shipName: type == 0 ? "Kestrel" : "Azurite");
        }
    }

    private void SpawnVee()
    {
        float centerX = Random.Range(-3f, 3f);
        centerX = Mathf.Clamp(centerX, -(manager.HalfWidth - 3.5f), manager.HalfWidth - 3.5f);
        float leaderY = manager.TopY + 0.8f;

        Invader leader = SpawnInvader(new Vector3(centerX, leaderY, 0f), 0, EnemyBehavior.Sine, 1.25f, shipName: "Kestrel");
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
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Sine, 1.05f, shipName: "Starling");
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
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.DiveColumn, 1.35f, shipName: type == 0 ? "Hornet" : "Lancer");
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
        Invader inv = SpawnInvader(pos, 4, EnemyBehavior.Waypoint, 0.75f, shipName: "F3Corvette");
        inv.Health = Mathf.Min(60, 36 + wave * 2);
        capitalMaxHealth = inv.Health;
        inv.HalfExtents = new Vector2(2.0f, 1.2f);

        int colorIndex = Random.Range(0, CapitalColors.Length);
        Material mat = capitalMats != null && colorIndex < capitalMats.Length ? capitalMats[colorIndex] : null;
        if (mat == null) mat = Resources.Load<Material>("Ships/Materials/F3_" + CapitalColors[colorIndex] + "_URP");
        if (mat != null)
        {
            foreach (Renderer rend in inv.GetComponentsInChildren<Renderer>(true))
                rend.sharedMaterial = mat;
        }

        inv.RollModel(side < 0f ? -90f : 90f);
        Vector3 exit = new Vector3(-side * (manager.HalfWidth + 3.5f), 3.8f, 0f);
        inv.SetWaypoints(new[] { exit });

        capitalRef = inv;
        capitalBombTimer = 1.2f;
        capitalSmokeTimer = 0.4f;
        capitalTimer = Random.Range(50f, 80f);
    }

    private void DropCapitalBombs(Vector3 center, bool spread)
    {
        Vector3 origin = center + new Vector3(0f, -1.2f, 0f);
        manager.LaunchBombAt(origin);
        if (!spread) return;
        foreach (float ang in new[] { -12f, 12f })
        {
            Projectile bomb = manager.GetProjectile(ProjectileKind.EnemyBomb);
            float rad = ang * Mathf.Deg2Rad;
            Vector2 vel = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)) * manager.EnemyBombSpeed;
            bomb.Launch(origin, vel, Vector3.one, 1f, 1, 0);
        }
    }

    private void SpawnCarrier()
    {
        if (carrierSpawnedThisWave) return;
        carrierSpawnedThisWave = true;

        float x = Random.Range(-2f, 2f);
        Vector3 pos = new Vector3(x, manager.TopY + 2.4f, 0f);
        Invader inv = SpawnInvader(pos, 3, EnemyBehavior.Holder, 1.05f, dropship: true);
        inv.Health = Mathf.Min(24, 12 + (wave - 1) * 2);
        inv.HalfExtents = new Vector2(1.25f, 1.5f);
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
            Vector3 pos = new Vector3(c.x + side * 0.7f, c.y - 1.4f, 0f);
            Invader mini = SpawnInvader(pos, 2, EnemyBehavior.Diver, 1.3f, shipName: "Dustwing");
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
            Invader inv = SpawnInvader(new Vector3(x, manager.TopY + 1.0f, 0f), types[i], EnemyBehavior.Holder, 1.45f, shipName: types[i] == 0 ? "Bulwark" : "Sentry");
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
            if (inv.Behavior == EnemyBehavior.Diver || inv.Behavior == EnemyBehavior.Holder) continue;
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
        manager.LaunchBombAt(new Vector3(sp.x, sp.y - 0.55f, sp.z));
    }

    /// <summary>Applies one bullet hit. Returns true if the invader died.</summary>
    public bool DamageInvader(Invader inv, Vector3 hitPos, int damage = 1)
    {
        if (inv == null || !inv.IsAlive) return true;
        bool wasCarrier = inv.TypeIndex == 3;
        Vector3 center = inv.transform.position;
        bool died = inv.TakeDamage(hitPos, damage);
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
                manager.AddScore(inv.Points);

                bool guaranteed = inv.TypeIndex == 3 || inv.TypeIndex == 4; // carrier + capital always drop
                if (guaranteed || Random.value < PickupDropChance)
                {
                    if (Random.value < WeaponDropShare)
                    {
                        WeaponType[] weaponPool = { WeaponType.Pulse, WeaponType.Lightning, WeaponType.Pierce };
                        WeaponType dropWeapon = weaponPool[Random.Range(0, weaponPool.Length)];
                        manager.SpawnPickup(inv.transform.position, PickupType.Weapon, dropWeapon);
                    }
                    else
                    {
                        manager.SpawnPickup(inv.transform.position, PickupType.Life);
                    }
                }
            }
            else if (manager.Audio != null)
            {
                manager.Audio.PlayExplosion();
            }
        }
        Destroy(inv.gameObject);
    }
}
