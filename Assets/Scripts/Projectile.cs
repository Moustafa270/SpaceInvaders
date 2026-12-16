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
    public Vector2 HalfExtents;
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
        transform.position = position;
        Speed = speed;
        gameObject.SetActive(true);
    }

    public void Deactivate()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!gameObject.activeSelf || manager == null) return;
        if (manager.State != GameManager.StateType.Playing) return;

        float dir = Kind == ProjectileKind.PlayerBullet ? 1f : -1f;

        if (Kind == ProjectileKind.EnemyBomb && model != null)
        {
            model.Rotate(0f, 0f, 260f * Time.deltaTime);
            float pulse = 1f + Mathf.Sin(Time.time * 14f) * 0.12f;
            model.localScale = Vector3.one * pulse;
        }

        // Swept movement: substep so a low-FPS frame can never tunnel past a target.
        float travel = Speed * Time.deltaTime;
        int steps = Mathf.Max(1, Mathf.CeilToInt(travel / 0.15f));
        float step = travel / steps;
        for (int i = 0; i < steps; i++)
        {
            transform.position += Vector3.up * (dir * step);
            if (manager.HandleProjectile(this)) return;
        }

        if (transform.position.y > manager.TopY + 0.7f || transform.position.y < manager.BottomY - 0.4f)
            Deactivate();
    }
}
