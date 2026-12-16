using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The 11x5 invader grid. The whole formation marches sideways, steps down at
/// the playfield edges, accelerates as invaders die, and drops bombs from the
/// bottom-most alive invader of a random column (classic rules).
/// </summary>
public class InvaderFormation : MonoBehaviour
{
    public const int Columns = 11;
    public const int Rows = 5;

    public bool Active { get; set; }
    public List<Invader> Invaders { get; } = new List<Invader>();

    private GameManager manager;
    private float direction = 1f;
    private float stepDistance = 0.25f;
    private float dropDistance = 0.44f;
    private float rowSpacing = 1.12f;
    private float stepTimer;
    private float bombTimer = 1.2f;
    private int marchStep;
    private bool secondFrame;
    private int wave = 1;
    private float spacingX = 1.35f;

    private static readonly Color[] TypeColors =
    {
        new Color(0.72f, 0.22f, 0.95f),  // squid (top) — purple
        new Color(0.15f, 0.65f, 0.95f),  // crab — cyan blue
        new Color(0.15f, 0.85f, 0.35f),  // octopus — green
    };

    private void Awake()
    {
        manager = FindAnyObjectByType<GameManager>();
    }

    public int AliveCount
    {
        get
        {
            int count = 0;
            foreach (Invader inv in Invaders) if (inv.IsAlive) count++;
            return count;
        }
    }

    public float LowestAliveY
    {
        get
        {
            float lowest = float.MaxValue;
            foreach (Invader inv in Invaders)
                if (inv.IsAlive) lowest = Mathf.Min(lowest, inv.transform.position.y);
            return lowest == float.MaxValue ? float.MaxValue : lowest;
        }
    }

    public void ResetFormation(int waveNumber)
    {
        wave = waveNumber;
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        spacingX = manager != null ? manager.FormationSpacingX() : 1.35f;

        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
        Invaders.Clear();

        float startY = 3.55f - (waveNumber - 1) * 0.32f;
        startY = Mathf.Max(startY, 1.55f);
        transform.position = new Vector3(0f, startY, 0f);
        direction = 1f;
        marchStep = 0;
        secondFrame = false;
        stepTimer = 0f;
        bombTimer = 1.4f;

        for (int row = 0; row < Rows; row++)
        {
            int type = row == 0 ? 0 : (row <= 2 ? 1 : 2);
            int points = row == 0 ? 30 : (row <= 2 ? 20 : 10);
            for (int col = 0; col < Columns; col++)
            {
                GameObject go = new GameObject($"Invader_r{row}_c{col}");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(
                    (col - (Columns - 1) * 0.5f) * spacingX, -row * rowSpacing, 0f);
                Invader inv = go.AddComponent<Invader>();
                inv.Initialize(col, row, type, points, TypeColors[type]);
                Invaders.Add(inv);
            }
        }
    }

    private float CurrentStepInterval()
    {
        float aliveFraction = (float)AliveCount / (Columns * Rows);
        float waveFactor = Mathf.Max(0.55f, 1f - (wave - 1) * 0.07f);
        return Mathf.Lerp(0.07f, 0.85f, aliveFraction) * waveFactor;
    }

    private void Update()
    {
        if (!Active || manager == null || manager.State != GameManager.StateType.Playing) return;
        if (AliveCount == 0) return;

        stepTimer += Time.deltaTime;
        if (stepTimer >= CurrentStepInterval())
        {
            stepTimer = 0f;
            Step();
        }

        bombTimer -= Time.deltaTime;
        if (bombTimer <= 0f)
        {
            bombTimer = manager.BombInterval() * Random.Range(0.6f, 1.4f);
            DropBomb();
        }
    }

    private void Step()
    {
        float minX = float.MaxValue, maxX = float.MinValue;
        foreach (Invader inv in Invaders)
        {
            if (!inv.IsAlive) continue;
            float x = inv.transform.position.x;
            minX = Mathf.Min(minX, x);
            maxX = Mathf.Max(maxX, x);
        }

        float edge = manager.HalfWidth - 0.55f;
        if (direction > 0f && maxX + stepDistance > edge)
        {
            direction = -1f;
            transform.position += Vector3.down * dropDistance;
        }
        else if (direction < 0f && minX - stepDistance < -edge)
        {
            direction = 1f;
            transform.position += Vector3.down * dropDistance;
        }
        else
        {
            transform.position += Vector3.right * (direction * stepDistance);
        }

        marchStep++;
        secondFrame = !secondFrame;
        foreach (Invader inv in Invaders)
            if (inv.IsAlive) inv.SetAnimationFrame(secondFrame);

        if (manager.Audio != null) manager.Audio.PlayMarchBeat(marchStep % 4);
        manager.ClearShieldsOverlapping(this);
    }

    private void DropBomb()
    {
        var columnsWithAlive = new List<int>();
        foreach (Invader inv in Invaders)
            if (inv.IsAlive && !columnsWithAlive.Contains(inv.Column))
                columnsWithAlive.Add(inv.Column);
        if (columnsWithAlive.Count == 0) return;

        int chosenColumn = columnsWithAlive[Random.Range(0, columnsWithAlive.Count)];
        Invader shooter = null;
        foreach (Invader inv in Invaders)
            if (inv.IsAlive && inv.Column == chosenColumn && (shooter == null || inv.Row > shooter.Row))
                shooter = inv;
        if (shooter == null) return;

        Projectile bomb = manager.GetProjectile(ProjectileKind.EnemyBomb);
        Vector3 pos = shooter.transform.position + Vector3.down * 0.55f;
        bomb.Launch(pos, manager.EnemyBombSpeed);
        if (manager.Audio != null) manager.Audio.PlayEnemyShoot();
    }

    /// <summary>Called by GameManager when a bullet kills this invader.</summary>
    public void KillInvader(Invader inv)
    {
        if (!inv.IsAlive) return;
        inv.IsAlive = false;
        manager.SpawnExplosion(inv.transform.position, inv.DisplayColor, 1f);
        if (manager.Audio != null) manager.Audio.PlayInvaderHit();
        manager.AddScore(inv.Points);
        inv.gameObject.SetActive(false);
    }
}
