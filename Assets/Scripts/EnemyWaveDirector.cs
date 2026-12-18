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

    private GameManager manager;
    private readonly Queue<FormationKind> queue = new();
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

    private void Awake()
    {
        manager = FindAnyObjectByType<GameManager>();
        PreloadBossAssets();
    }

    private float SpeedScale => Mathf.Min(1.3f, 1f + (wave - 1) * 0.035f);

    // Global descent slowdown for squad patterns; kamikaze divers and the
    // capital-ship crossing keep their full speed.
    private const float DescentSpeedFactor = 0.7f;

    // Active-count congestion gate for wave 3+ (counts every alive invader).
    private const int AliveCapFromWave3Plus = 16;

    // Staggered hold rows for regular squads, assigned top-down in this order.
    // Upper band, clear of the capital crossing at y=3.8; tunable in playtest.
    private static readonly float[] HoldRowYs = { 2.70f, 2.25f, 1.80f, 1.35f };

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
        if (manager == null || !Active || manager.State != GameManager.StateType.Playing) return;

        if (waveRunning && queue.Count > 0)
        {
            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f && !IsNextSpawnBlocked())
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
                           (inv.Type == EnemyType.Capital && Mathf.Abs(invPos.x) > manager.HalfWidth + inv.HalfExtents.x + 0.5f) ||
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
                    Vector3 off = new(Random.Range(-1.6f, 1.6f), Random.Range(-0.8f, 0.8f), 0f);
                    manager.SpawnExplosion(cp + off, new Color(0.55f, 0.55f, 0.6f), 0.7f);
                }
            }
        }
    }

    private void SpawnNext()
    {
        // A Carrier deferred behind an active capital is rotated to the back of the
        // queue while regular squads keep spawning ahead of it.
        for (int tries = queue.Count; tries > 0 && queue.Count > 0; tries--)
        {
            FormationKind kind = queue.Dequeue();
            if (kind == FormationKind.Carrier && CapitalActive)
            {
                queue.Enqueue(kind);
                continue;
            }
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
            return;
        }
    }

    private bool CapitalActive => capitalRef != null && capitalRef.IsAlive;
    private bool CarrierActive => carrierRef != null && carrierRef.IsAlive;

    private static bool FormationNeedsHoldRow(FormationKind kind) =>
        kind == FormationKind.Line || kind == FormationKind.Vee ||
        kind == FormationKind.Sine || kind == FormationKind.Dive;

    /// <summary>First free hold-row index (0-based), or -1 if every row is occupied.</summary>
    private int NextFreeHoldRow()
    {
        for (int row = 0; row < HoldRowYs.Length; row++)
        {
            bool used = false;
            for (int i = 0; i < AllInvaders.Count; i++)
            {
                Invader inv = AllInvaders[i];
                if (inv != null && inv.IsAlive && inv.HoldRowIndex == row)
                {
                    used = true;
                    break;
                }
            }
            if (!used) return row;
        }
        return -1;
    }

    private static void AssignHoldRow(Invader inv, int rowIndex)
    {
        inv.HoldRowIndex = rowIndex;
        inv.HasHoldRow = true;
        inv.HoldY = HoldRowYs[rowIndex];
    }

    private bool TryAssignHoldRow(Invader inv)
    {
        int row = NextFreeHoldRow();
        if (row < 0) return false;
        AssignHoldRow(inv, row);
        return true;
    }

    /// <summary>
    /// First queued kind that would actually be dispatched: a Carrier at the head is
    /// skipped while a capital is active (it stays in the queue, not consumed).
    /// </summary>
    private bool TryGetEffectiveNextKind(out FormationKind kind)
    {
        foreach (FormationKind queued in queue)
        {
            if (queued == FormationKind.Carrier && CapitalActive) continue;
            kind = queued;
            return true;
        }
        kind = default;
        return false;
    }

    /// <summary>True while the next formation must wait (empty queue, alive cap, boss deferral, or no hold row).</summary>
    private bool IsNextSpawnBlocked()
    {
        if (queue.Count == 0) return true;
        if (wave >= 3 && AliveCount >= AliveCapFromWave3Plus) return true;
        if (!TryGetEffectiveNextKind(out FormationKind kind)) return true; // only a deferred Carrier remains
        if (kind == FormationKind.Carrier && CapitalActive) return true;
        if (FormationNeedsHoldRow(kind) && NextFreeHoldRow() < 0) return true;
        return false;
    }

    private Invader SpawnInvader(Vector3 worldPos, EnemyType type, EnemyBehavior behavior, float moveSpeed, string shipName = null,
        EnemyArchetype archetype = EnemyArchetype.Standard, int health = 1)
    {
        GameObject go = new("Enemy_" + type + "_" + behavior);
        go.transform.SetParent(transform, false);
        go.transform.position = worldPos;
        Invader inv = go.AddComponent<Invader>();
        inv.ShipPrefabName = shipName;
        inv.Archetype = archetype;
        inv.Initialize(type);
        if (health != 1) inv.SetHealth(health);
        inv.ManagerRef = manager;
        inv.Behavior = behavior;
        float descentFactor = (behavior == EnemyBehavior.Diver || type == EnemyType.Capital) ? 1f : DescentSpeedFactor;
        inv.MoveSpeed = moveSpeed * SpeedScale * descentFactor;
        inv.BaseX = worldPos.x;
        AllInvaders.Add(inv);
        return inv;
    }

}
