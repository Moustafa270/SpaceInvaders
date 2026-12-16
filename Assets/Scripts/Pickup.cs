using UnityEngine;

public enum PickupType
{
    Life,
    Weapon
}

/// <summary>
/// Falling power-up dropped by killed enemies. Drifts down with a sway and
/// spin; collected by touching the player (resolved by GameManager).
/// Life = green cross (+1 life). Weapon = orange chevron (+1 shot level,
/// or +200 points at the level cap).
/// </summary>
public class Pickup : MonoBehaviour
{
    public PickupType Type;
    /// <summary>Which weapon this pickup grants (valid when Type == Weapon).</summary>
    public WeaponType Weapon;
    public bool IsActivePickup => gameObject.activeSelf;

    public static Color ColorFor(WeaponType weapon) => WeaponInfo.ColorFor(weapon);
    public readonly Vector2 HalfExtents = new Vector2(0.35f, 0.35f);

    private GameManager manager;
    private Transform model;
    private GameObject halo;
    private float age;
    private float baseX;

    public void Initialize(GameManager gameManager, PickupType type, WeaponType weapon = WeaponType.Blaster)
    {
        manager = gameManager;
        Type = type;
        Weapon = weapon;
        BuildModel();
        gameObject.SetActive(false);
    }

    private void BuildModel()
    {
        if (model != null) return;
        model = MaterialFactory.Child("Model", transform);
        if (Type == PickupType.Life)
        {
            Material green = MaterialFactory.Emissive(new Color(0.3f, 1f, 0.45f), 1.8f);
            Material coreMat = MaterialFactory.Emissive(Color.white, 2.4f);
            MaterialFactory.Part(PrimitiveType.Cube, "CrossV", model, Vector3.zero,
                new Vector3(0.18f, 0.58f, 0.18f), green);
            MaterialFactory.Part(PrimitiveType.Cube, "CrossH", model, Vector3.zero,
                new Vector3(0.58f, 0.18f, 0.18f), green);
            MaterialFactory.Part(PrimitiveType.Sphere, "Core", model, new Vector3(0f, 0f, -0.12f),
                Vector3.one * 0.20f, coreMat);
        }
        else
        {
            Material weaponMat = MaterialFactory.Emissive(ColorFor(Weapon), 2f);
            Material coreMat = MaterialFactory.Emissive(new Color(1f, 0.95f, 0.6f), 3f);
            MaterialFactory.Part(PrimitiveType.Cube, "ChevronL", model, new Vector3(-0.20f, 0.05f, 0f),
                new Vector3(0.14f, 0.5f, 0.14f), weaponMat, new Vector3(0f, 0f, -35f));
            MaterialFactory.Part(PrimitiveType.Cube, "ChevronR", model, new Vector3(0.20f, 0.05f, 0f),
                new Vector3(0.14f, 0.5f, 0.14f), weaponMat, new Vector3(0f, 0f, 35f));
            MaterialFactory.Part(PrimitiveType.Cylinder, "Barrel", model, new Vector3(0f, 0.02f, 0f),
                new Vector3(0.09f, 0.42f, 0.09f), weaponMat);
            MaterialFactory.Part(PrimitiveType.Sphere, "Core", model, new Vector3(0f, 0.16f, -0.08f),
                Vector3.one * 0.16f, coreMat);
        }
        BuildHalo();
    }

    private void BuildHalo()
    {
        if (halo != null) return;
        Texture2D tex = FxTextures.Get("light_01");
        if (tex == null) return;
        GameObject go = new GameObject("Halo");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.25f);
        go.transform.localScale = Vector3.one * 0.55f;
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f), 128f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        Color tint = Type == PickupType.Life ? new Color(0.3f, 1f, 0.45f, 0.35f) : ColorFor(Weapon) * new Color(1f, 1f, 1f, 0.4f);
        sr.color = tint;
        sr.sortingOrder = 4;
        halo = go;
    }

    public void DropFrom(Vector3 position)
    {
        transform.position = position;
        baseX = position.x;
        age = 0f;
        if (model != null) model.localRotation = Quaternion.identity;
        gameObject.SetActive(true);
    }

    public void Deactivate()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!gameObject.activeSelf) return;
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        if (manager == null) return;
        if (manager.State != GameManager.StateType.Playing) return;

        float dt = Time.deltaTime;
        age += dt;

        Vector3 pos = transform.position;
        pos.y -= 2.2f * dt;
        pos.x = baseX + Mathf.Sin(age * 2.2f) * 0.4f;
        float limit = manager.HalfWidth - 0.4f;
        pos.x = Mathf.Clamp(pos.x, -limit, limit);
        transform.position = pos;

        if (model != null)
        {
            float spinSpeed = Type == PickupType.Weapon ? 130f : 70f;
            model.Rotate(0f, 0f, spinSpeed * dt);
            float pulse = 1f + Mathf.Sin(age * 6f) * 0.08f;
            model.localScale = Vector3.one * pulse;
        }
        if (halo != null)
        {
            float hp = 0.55f * (1f + Mathf.Sin(age * 6f) * 0.12f);
            halo.transform.localScale = Vector3.one * hp;
        }

        if (manager.CheckPickupCollect(this)) return;

        if (pos.y < manager.BottomY - 1f) Deactivate();
    }
}
