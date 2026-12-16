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
    private enum FormationKind { Line, Vee, Sine, Dive, Sweep, Hold }

    public bool Active { get; set; }
    public List<Invader> AllInvaders { get; } = new List<Invader>();
    public int AliveCount => AllInvaders.Count;
    public bool IsWaveFinished => waveRunning && queue.Count == 0 && AllInvaders.Count == 0;

    private static readonly Color[] TypeColors =
    {
        new Color(0.72f, 0.22f, 0.95f),  // squid (elite) — purple
        new Color(0.15f, 0.65f, 0.95f),  // crab — cyan blue
        new Color(0.15f, 0.85f, 0.35f),  // octopus — green
    };

    private GameManager manager;
    private readonly Queue<FormationKind> queue = new Queue<FormationKind>();
    private FormationKind lastKind;
    private bool waveRunning;
    private int wave;
    private float spawnTimer;
    private float bombTimer = 1.5f;

    private void Awake()
    {
        manager = FindAnyObjectByType<GameManager>();
    }

    private float SpeedScale => Mathf.Min(1.5f, 1f + (wave - 1) * 0.07f);

    public void StartWave(int waveNumber)
    {
        ClearAll();
        wave = waveNumber;
        BuildQueue();
        waveRunning = true;
        spawnTimer = 1.0f;
        bombTimer = 1.5f;
    }

    public void ClearAll()
    {
        waveRunning = false;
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
            if (inv.transform.position.y < manager.BottomY - 1.3f)
            {
                AllInvaders.RemoveAt(i);
                inv.IsAlive = false;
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
            default: SpawnLine(); break;
        }
    }

    private static int PointsForType(int type) => type == 0 ? 30 : (type == 1 ? 20 : 10);

    private Invader SpawnInvader(Vector3 worldPos, int type, EnemyBehavior behavior, float moveSpeed)
    {
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        GameObject go = new GameObject("Enemy_t" + type + "_" + behavior);
        go.transform.SetParent(transform, false);
        go.transform.position = worldPos;
        Invader inv = go.AddComponent<Invader>();
        inv.Initialize(0, 0, type, PointsForType(type), TypeColors[type]);
        inv.ManagerRef = manager;
        inv.Behavior = behavior;
        inv.MoveSpeed = moveSpeed * SpeedScale;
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
            SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Descend, 1.15f);
        }
    }

    private void SpawnVee()
    {
        float centerX = Random.Range(-3f, 3f);
        centerX = Mathf.Clamp(centerX, -(manager.HalfWidth - 3.5f), manager.HalfWidth - 3.5f);
        float leaderY = manager.TopY + 0.8f;

        Invader leader = SpawnInvader(new Vector3(centerX, leaderY, 0f), 0, EnemyBehavior.Sine, 1.25f);
        leader.SineAmplitude = 0.35f;
        leader.SineFrequency = 0.8f;
        leader.SinePhase = 0f;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 1; i <= 2; i++)
            {
                Vector3 pos = new Vector3(centerX + side * i * 1.05f, leaderY + i * 0.75f, 0f);
                Invader wing = SpawnInvader(pos, 1, EnemyBehavior.Sine, 1.25f);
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
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Sine, 1.05f);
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
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.DiveColumn, 1.35f);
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
            Invader inv = SpawnInvader(new Vector3(spawnX, spawnY, 0f), 1, EnemyBehavior.Waypoint, 1.7f);
            Vector3 mid = new Vector3(spawnX * 0.45f, 2.0f, 0f);
            Vector3 exit = new Vector3(mid.x, manager.BottomY - 2.5f, 0f);
            inv.SetWaypoints(new[] { mid, exit });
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
            Invader inv = SpawnInvader(new Vector3(x, manager.TopY + 1.0f, 0f), types[i], EnemyBehavior.Holder, 1.45f);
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

    public void KillInvader(Invader inv)
    {
        ExplodeInvader(inv, true);
    }

    public void ExplodeInvader(Invader inv, bool awardPoints)
    {
        if (inv == null || !inv.IsAlive) return;
        inv.IsAlive = false;
        AllInvaders.Remove(inv);
        if (manager != null)
        {
            manager.SpawnExplosion(inv.transform.position, inv.DisplayColor, 1f);
            if (awardPoints)
            {
                if (manager.Audio != null) manager.Audio.PlayInvaderHit();
                manager.AddScore(inv.Points);
            }
            else if (manager.Audio != null)
            {
                manager.Audio.PlayExplosion();
            }
        }
        Destroy(inv.gameObject);
    }
}
