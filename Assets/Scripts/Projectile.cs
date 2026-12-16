using UnityEngine;

public enum ProjectileKind
{
    PlayerBullet,
    EnemyBomb
}

/// <summary>
/// Pooled projectile travelling along Y in the 2D gameplay plane.
/// Movement and hit resolution are driven by GameManager (manual AABB),
/// which keeps the classic arcade behaviour deterministic.
/// </summary>
public class Projectile : MonoBehaviour
{
    public ProjectileKind Kind;
    public float Speed = 13f;
    public Vector2 Velocity;
    public Vector2 HalfExtents;
    public int Damage = 1;
    /// <summary>Enemies this projectile can pass through (0 = despawn on first hit).</summary>
    public int PierceRemaining;

    private Vector2 baseHalfExtents;
    private Vector3 baseModelScale = Vector3.one;
    private readonly System.Collections.Generic.List<Invader> pierceHitSet =
        new System.Collections.Generic.List<Invader>();
    public bool IsActive => gameObject.activeSelf;

    private GameManager manager;
    private Transform model;

    public void Initialize(GameManager gameManager, ProjectileKind kind)
    {
        manager = gameManager;
        Kind = kind;
        HalfExtents = kind == ProjectileKind.PlayerBullet
            ? new Vector2(0.07f, 0.34f)
            : new Vector2(0.16f, 0.18f);
        baseHalfExtents = HalfExtents;
        BuildModel();
        gameObject.SetActive(false);
    }

    private void BuildModel()
    {
        if (model != null) return;
        model = MaterialFactory.Child("Model", transform);
        if (Kind == ProjectileKind.PlayerBullet)
        {
            Material mat = MaterialFactory.Emissive(new Color(1f, 0.95f, 0.55f), 3f);
            MaterialFactory.Part(PrimitiveType.Cylinder, "Body", model, Vector3.zero,
                new Vector3(0.09f, 0.55f, 0.09f), mat);
            MaterialFactory.Part(PrimitiveType.Sphere, "Tip", model, new Vector3(0f, 0.28f, 0f),
                Vector3.one * 0.11f, mat);
            MaterialFactory.Part(PrimitiveType.Sphere, "Tail", model, new Vector3(0f, -0.28f, 0f),
                Vector3.one * 0.09f, mat);
        }
        else
        {
            Material mat = MaterialFactory.Emissive(new Color(1f, 0.25f, 0.55f), 2.4f);
            MaterialFactory.Part(PrimitiveType.Sphere, "Core", model, Vector3.zero,
                Vector3.one * 0.30f, mat);
            MaterialFactory.ConePart("Spike", model, new Vector3(0f, -0.22f, 0f),
                new Vector3(0.16f, 0.30f, 0.16f), mat, new Vector3(0f, 0f, 180f));
            MaterialFactory.Part(PrimitiveType.Sphere, "Eye", model, new Vector3(0f, 0.02f, -0.13f),
                Vector3.one * 0.10f, MaterialFactory.Emissive(Color.white, 2f));
        }
    }

    public void Launch(Vector3 position, float speed)
    {
        Vector2 vel = Kind == ProjectileKind.PlayerBullet
            ? Vector2.up * speed
            : Vector2.down * speed;
        LaunchCore(position, vel, Vector3.one, 1f, 1, 0);
    }

    /// <summary>Player bullet launch at an angle (degrees from vertical); all fan bullets spawn at the same centre point.</summary>
    public void Launch(Vector3 position, float speed, float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        Vector2 vel = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * speed;
        LaunchCore(position, vel, Vector3.one, 1f, 1, 0);
        if (model != null) model.localRotation = Quaternion.Euler(0f, 0f, -angleDeg);
    }

    /// <summary>General launch for weapon variants (damage / pierce / scaled shells).</summary>
    public void Launch(Vector3 position, Vector2 velocity, Vector3 modelScale,
        float extentsScale, int damage, int pierce)
    {
        LaunchCore(position, velocity, modelScale, extentsScale, damage, pierce);
    }

    private void LaunchCore(Vector3 position, Vector2 velocity, Vector3 modelScale,
        float extentsScale, int damage, int pierce)
    {
        transform.position = position;
        Speed = velocity.magnitude;
        Velocity = velocity;
        Damage = Mathf.Max(1, damage);
        PierceRemaining = Mathf.Max(0, pierce);
        pierceHitSet.Clear();
        baseModelScale = modelScale;
        HalfExtents = baseHalfExtents * extentsScale;
        ResetModelPose();
        gameObject.SetActive(true);
    }

    public bool HasHitInvader(Invader inv) => pierceHitSet.Contains(inv);

    public void MarkInvaderHit(Invader inv)
    {
        if (!pierceHitSet.Contains(inv)) pierceHitSet.Add(inv);
    }

    private void ResetModelPose()
    {
        if (model == null) return;
        model.localRotation = Quaternion.identity;
        model.localScale = baseModelScale;
    }

    public void Deactivate()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!gameObject.activeSelf || manager == null) return;
        if (manager.State != GameManager.StateType.Playing) return;

        if (Kind == ProjectileKind.EnemyBomb && model != null)
        {
            model.Rotate(0f, 0f, 260f * Time.deltaTime);
            float pulse = 1f + Mathf.Sin(Time.time * 14f) * 0.12f;
            model.localScale = baseModelScale * pulse;
        }

        Vector2 vel = Velocity;
        if (vel == Vector2.zero)
            vel = (Kind == ProjectileKind.PlayerBullet ? Vector2.up : Vector2.down) * Speed;

        // Swept movement: substep so a low-FPS frame can never tunnel past a target.
        float travel = vel.magnitude * Time.deltaTime;
        int steps = Mathf.Max(1, Mathf.CeilToInt(travel / 0.15f));
        float stepDt = Time.deltaTime / steps;
        for (int i = 0; i < steps; i++)
        {
            transform.position += (Vector3)(vel * stepDt);
            if (manager.HandleProjectile(this)) return;
        }

        Vector3 p = transform.position;
        if (p.y > manager.TopY + 0.7f || p.y < manager.BottomY - 0.4f ||
            Mathf.Abs(p.x) > manager.HalfWidth + 1.5f)
            Deactivate();
    }
}
