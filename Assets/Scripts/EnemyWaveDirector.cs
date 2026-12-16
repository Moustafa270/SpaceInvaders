using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scrolling-wave enemy director. A wave is a queue of squads spawned above
/// the screen in distinct formations (line, V, sine, ...). Enemies fly down,
/// are shot, escape off the bottom (no penalty), or crash into the player.
/// A wave is finished when the queue is empty and no invaders remain alive.
/// </summary>
public partial class EnemyWaveDirector : MonoBehaviour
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

}
