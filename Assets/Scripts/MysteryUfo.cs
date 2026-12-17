using UnityEngine;

/// <summary>Bonus saucer that crosses the top of the screen. Worth a random 50–300 pts.</summary>
public class MysteryUfo : MonoBehaviour
{
    public bool IsActive => gameObject.activeSelf;
    public int Points { get; private set; }
    public float Speed = 2.8f;
    public readonly Vector2 HalfExtents = new(0.80f, 0.32f);

    private GameManager manager;
    private Transform model;
    private float direction = 1f;
    private float beepTimer;
    private bool beepHigh;

    private void Awake()
    {
        if (Application.isPlaying) BuildModel();
    }

    private void Start()
    {
        manager = FindAnyObjectByType<GameManager>();
        gameObject.SetActive(false);
    }

    private void BuildModel()
    {
        if (model != null) return;
        model = MaterialFactory.Child("Model", transform);
        Material hull = MaterialFactory.Emissive(new Color(0.85f, 0.30f, 0.35f), 1.1f, 0.2f);
        Material dome = MaterialFactory.Emissive(new Color(0.55f, 0.95f, 1f), 2f);
        MaterialFactory.Part(PrimitiveType.Sphere, "Saucer", model, Vector3.zero,
            new Vector3(1.65f, 0.48f, 0.95f), hull);
        MaterialFactory.Part(PrimitiveType.Sphere, "Dome", model, new Vector3(0f, 0.28f, 0f),
            new Vector3(0.72f, 0.46f, 0.62f), dome);
        for (int i = -2; i <= 2; i++)
        {
            MaterialFactory.Part(PrimitiveType.Sphere, "Light" + i, model,
                new Vector3(i * 0.32f, -0.14f, -0.34f), Vector3.one * 0.12f,
                MaterialFactory.Emissive(new Color(1f, 0.85f, 0.35f), 2.6f));
        }
        model.localScale = Vector3.one * 0.75f;
    }

    public void Spawn(float halfWidth, int points)
    {
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        Points = points;
        bool fromLeft = Random.value < 0.5f;
        direction = fromLeft ? 1f : -1f;
        float x = fromLeft ? -halfWidth - 1.2f : halfWidth + 1.2f;
        transform.position = new Vector3(x, 4.42f, -0.4f);
        beepTimer = 0f;
        beepHigh = false;
        gameObject.SetActive(true);
    }

    public void KillByBullet()
    {
        if (manager != null)
        {
            manager.SpawnExplosion(transform.position, new Color(1f, 0.45f, 0.45f), 1.4f);
            manager.AddCameraShake(0.3f);
            manager.AddScore(Points);
            manager.SpawnFloatingScore(transform.position, Points, new Color(1f, 0.85f, 0.35f));
            manager.RollGiftDrop(transform.position);
            if (manager.Audio != null) manager.Audio.PlayExplosion();
        }
        Deactivate();
    }

    public void Deactivate()
    {
        gameObject.SetActive(false);
        if (manager != null) manager.ScheduleUfo();
    }

    private void Update()
    {
        if (!gameObject.activeSelf) return;
        if (manager != null && manager.State != GameManager.StateType.Playing) return;

        transform.position += Vector3.right * (direction * Speed * Time.deltaTime);
        if (model != null) model.Rotate(0f, 130f * Time.deltaTime, 0f);

        beepTimer -= Time.deltaTime;
        if (beepTimer <= 0f)
        {
            beepTimer = 0.20f;
            beepHigh = !beepHigh;
            if (manager != null && manager.Audio != null) manager.Audio.PlayUfoBeep(beepHigh);
        }

        float limit = (manager != null ? manager.HalfWidth : 8f) + 1.6f;
        if (Mathf.Abs(transform.position.x) > limit) Deactivate();
    }
}
