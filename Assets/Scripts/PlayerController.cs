using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public enum WeaponType
{
    Blaster,
    Pulse,
    Lightning,
    Pierce
}

/// <summary>
/// Player cannon: New Input System movement (WASD/arrows/gamepad stick) and
/// fire (Space / gamepad button / mouse). Coins the classic half-extents used
/// by GameManager's manual AABB collisions. Banking tilt + thruster flame
/// sell the "3D model on a 2D plane" idea.
/// </summary>
public class PlayerController : MonoBehaviour
{
    public float MoveSpeed = 8f;
    /// <summary>Current fan-volley size (1–5), raised by Weapon pickups, reset to 1 on death.</summary>
    public int ShotLevel { get; private set; } = 1;
    /// <summary>Current weapon; death keeps the type but resets ShotLevel to 1.</summary>
    public WeaponType CurrentWeapon { get; private set; } = WeaponType.Blaster;
    public const int MaxShotLevel = 5;
    private const int MaxActiveBullets = 15;
    private static readonly float[][] FanAngles =
    {
        new[] { 0f },
        new[] { -7f, 7f },
        new[] { -12f, 0f, 12f },
        new[] { -16f, -5f, 5f, 16f },
        new[] { -20f, -10f, 0f, 10f, 20f },
    };
    public bool IsAlive { get; private set; }
    public bool Invulnerable { get; private set; }
    public readonly Vector2 HalfExtents = new Vector2(0.80f, 0.42f);

    private GameManager manager;
    private Transform model;
    private Quaternion modelBaseRotation = Quaternion.identity;
    private Vector3 modelBaseScale = Vector3.one;
    private const string PlayerShipName = "Thresher";
    private Transform flame;
    private InputActionMap actionMap;
    private InputAction moveAction;
    private InputAction fireAction;
    private float fireCooldown;
    private float banking;
    private LightningEffect lightning;

    private void Awake()
    {
        if (Application.isPlaying) BuildModel();
        IsAlive = true;
    }

    private void Start()
    {
        manager = FindAnyObjectByType<GameManager>();
        if (lightning == null)
        {
            GameObject go = new GameObject("LightningEffect");
            lightning = go.AddComponent<LightningEffect>();
            lightning.Build();
        }
    }

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        actionMap = new InputActionMap("Player");
        moveAction = actionMap.AddAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        moveAction.AddBinding("<Gamepad>/leftStick");

        fireAction = actionMap.AddAction("Fire", InputActionType.Button);
        fireAction.AddBinding("<Keyboard>/space");
        fireAction.AddBinding("<Gamepad>/buttonSouth");
        fireAction.AddBinding("<Mouse>/leftButton");
        actionMap.Enable();
    }

    private void OnDisable()
    {
        if (actionMap != null)
        {
            actionMap.Disable();
            actionMap.Dispose();
            actionMap = null;
        }
    }

    /// <summary>Loads the prepared Jackpot hero ship; false if unavailable (missing local-only pack).</summary>
    private bool TryBuildShipModel()
    {
        GameObject prefab = Resources.Load<GameObject>("Ships/" + PlayerShipName);
        if (prefab == null) return false;
        GameObject inst = Object.Instantiate(prefab);
        MeshFilter mf = inst.GetComponentInChildren<MeshFilter>(true);
        if (mf == null || mf.sharedMesh == null)
        {
            Destroy(inst);
            return false;
        }
        inst.name = "Model";
        inst.transform.SetParent(transform, false);
        model = inst.transform;
        return true;
    }

    private void BuildModel()
    {
        if (model != null) return;
        if (TryBuildShipModel())
        {
            modelBaseRotation = model.localRotation;
            modelBaseScale = model.localScale;
            return;
        }
        model = MaterialFactory.Child("Model", transform);
        Material hull = MaterialFactory.Fresnel(new Color(0.25f, 0.80f, 0.92f), emissionIntensity: 0.55f);
        Material darkMetal = MaterialFactory.Plain(new Color(0.16f, 0.22f, 0.30f));
        Material glow = MaterialFactory.Emissive(new Color(0.75f, 1f, 1f), 2.4f);

        MaterialFactory.Part(PrimitiveType.Cube, "Hull", model, Vector3.zero,
            new Vector3(0.95f, 0.30f, 0.55f), hull);
        MaterialFactory.Part(PrimitiveType.Sphere, "Nose", model, new Vector3(0f, 0.10f, -0.05f),
            new Vector3(0.55f, 0.34f, 0.50f), hull);
        MaterialFactory.Part(PrimitiveType.Cube, "WingL", model, new Vector3(-0.68f, -0.06f, 0.02f),
            new Vector3(0.58f, 0.12f, 0.42f), darkMetal, new Vector3(0f, 0f, -16f));
        MaterialFactory.Part(PrimitiveType.Cube, "WingR", model, new Vector3(0.68f, -0.06f, 0.02f),
            new Vector3(0.58f, 0.12f, 0.42f), darkMetal, new Vector3(0f, 0f, 16f));
        MaterialFactory.Part(PrimitiveType.Sphere, "TipL", model, new Vector3(-0.94f, 0.02f, -0.10f),
            Vector3.one * 0.11f, MaterialFactory.Emissive(Color.red, 2.5f));
        MaterialFactory.Part(PrimitiveType.Sphere, "TipR", model, new Vector3(0.94f, 0.02f, -0.10f),
            Vector3.one * 0.11f, MaterialFactory.Emissive(Color.green, 2.5f));
        MaterialFactory.Part(PrimitiveType.Sphere, "Cockpit", model, new Vector3(0f, 0.24f, -0.06f),
            new Vector3(0.44f, 0.30f, 0.44f), glow);
        MaterialFactory.Part(PrimitiveType.Cylinder, "Cannon", model, new Vector3(0f, 0.34f, -0.10f),
            new Vector3(0.10f, 0.55f, 0.10f), darkMetal);
        MaterialFactory.Part(PrimitiveType.Sphere, "Muzzle", model, new Vector3(0f, 0.62f, -0.10f),
            Vector3.one * 0.13f, glow);

        flame = MaterialFactory.ConePart("ThrusterFlame", model,
            new Vector3(0f, -0.34f, 0f), new Vector3(0.30f, 0.45f, 0.30f),
            MaterialFactory.Emissive(new Color(1f, 0.55f, 0.15f), 2.8f), new Vector3(0f, 0f, 180f)).transform;
        model.localScale = Vector3.one * 1.25f;
        modelBaseRotation = model.localRotation;
        modelBaseScale = model.localScale;
    }

    private void Update()
    {
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        if (flame != null)
        {
            float flicker = 0.42f + Mathf.Sin(Time.time * 31f) * 0.08f;
            flame.localScale = new Vector3(0.30f, flicker, 0.30f);
        }
        if (manager == null || !IsAlive || manager.State != GameManager.StateType.Playing) return;

        float inputX = 0f;
        if (moveAction != null) inputX = Mathf.Clamp(moveAction.ReadValue<Vector2>().x, -1f, 1f);

        Vector3 pos = transform.position;
        pos.x += inputX * MoveSpeed * Time.deltaTime;
        float limit = manager.HalfWidth - 0.65f;
        pos.x = Mathf.Clamp(pos.x, -limit, limit);
        pos.y = manager.PlayerStartY;
        transform.position = pos;

        banking = Mathf.Lerp(banking, inputX, Time.deltaTime * 10f);
        if (model != null)
            model.localRotation = modelBaseRotation * Quaternion.Euler(0f, banking * 16f, -banking * 9f);

        fireCooldown -= Time.deltaTime;
        if (fireCooldown <= 0f && fireAction != null && fireAction.WasPressedThisFrame())
            TryFire();
    }

    private void TryFire()
    {
        if (manager.CountActiveBullets() >= MaxActiveBullets) return;
        Vector3 nose = transform.position + new Vector3(0f, 0.78f, -0.1f);
        int lvl = Mathf.Clamp(ShotLevel, 1, MaxShotLevel);
        switch (CurrentWeapon)
        {
            case WeaponType.Pulse: FirePulse(nose, lvl); break;
            case WeaponType.Lightning: FireLightning(nose, lvl); break;
            case WeaponType.Pierce: FirePierce(nose, lvl); break;
            default: FireBlaster(nose, lvl); break;
        }
    }

    private void FireBlaster(Vector3 nose, int lvl)
    {
        float[] angles = FanAngles[lvl - 1];
        foreach (float angle in angles)
        {
            Projectile bullet = manager.GetProjectile(ProjectileKind.PlayerBullet);
            bullet.Launch(nose, manager.PlayerBulletSpeed, angle);
        }
        fireCooldown = 0.28f;
        if (manager.Audio != null) manager.Audio.PlayPlayerShoot();
    }

    private void FirePulse(Vector3 nose, int lvl)
    {
        float speed = manager.PlayerBulletSpeed + 2f;
        float[] offsets = lvl <= 1 ? new[] { 0f }
            : lvl <= 3 ? new[] { -0.18f, 0.18f }
            : new[] { -0.24f, 0f, 0.24f };
        foreach (float offset in offsets)
            LaunchBullet(nose + new Vector3(offset, 0f, 0f), Vector2.up * speed,
                Vector3.one * 0.85f, 0.85f, 1, 0);
        fireCooldown = Mathf.Max(0.07f, 0.13f - 0.012f * (lvl - 1));
        if (manager.Audio != null) manager.Audio.PlayPulseShoot();
    }

    private void FireLightning(Vector3 nose, int lvl)
    {
        Invader primary = FindNearestEnemy(nose, 12f, null);
        if (primary == null)
        {
            if (lightning != null)
            {
                var fizzle = new System.Collections.Generic.List<Vector3>
                {
                    nose,
                    nose + Vector3.up * 1.8f,
                };
                lightning.Strike(fizzle);
            }
            fireCooldown = 0.15f;
            if (manager.Audio != null) manager.Audio.PlayZap();
            return;
        }

        var struck = new System.Collections.Generic.List<Invader>();
        var points = new System.Collections.Generic.List<Vector3> { nose };
        Invader current = primary;
        int damage = lvl + 1;
        int maxChain = lvl + 1;
        while (current != null && struck.Count < maxChain)
        {
            struck.Add(current);
            Vector3 c = current.transform.position;
            points.Add(c);
            manager.Director.DamageInvader(current, c, damage);
            damage = Mathf.Max(1, damage - 1);
            current = FindNearestEnemy(c, 3.2f, struck);
        }

        if (lightning != null) lightning.Strike(points);
        fireCooldown = Mathf.Max(0.34f, 0.55f - 0.04f * (lvl - 1));
        if (manager.Audio != null) manager.Audio.PlayZap();
    }

    private Invader FindNearestEnemy(Vector3 from, float maxDist, System.Collections.Generic.List<Invader> exclude)
    {
        if (manager == null || manager.Director == null) return null;
        Invader best = null;
        float bestSq = maxDist * maxDist;
        foreach (Invader inv in manager.Director.AllInvaders)
        {
            if (!inv.IsAlive) continue;
            if (exclude != null && exclude.Contains(inv)) continue;
            float sq = (inv.transform.position - from).sqrMagnitude;
            if (sq < bestSq)
            {
                bestSq = sq;
                best = inv;
            }
        }
        return best;
    }

    private void FirePierce(Vector3 nose, int lvl)
    {
        LaunchBullet(nose, Vector2.up * 16f, new Vector3(0.7f, 1.6f, 0.7f), 0.85f, 1, lvl);
        fireCooldown = 0.3f;
        if (manager.Audio != null) manager.Audio.PlayPulseShoot();
    }

    private void LaunchBullet(Vector3 pos, Vector2 velocity, Vector3 modelScale,
        float extentsScale, int damage, int pierce)
    {
        Projectile bullet = manager.GetProjectile(ProjectileKind.PlayerBullet);
        bullet.Launch(pos, velocity, modelScale, extentsScale, damage, pierce);
    }

    public void SetWeapon(WeaponType weapon)
    {
        CurrentWeapon = weapon;
    }

    public void SetShotLevel(int level)
    {
        ShotLevel = Mathf.Clamp(level, 1, MaxShotLevel);
    }

    /// <summary>Returns true if the hit was accepted (not invulnerable).</summary>
    public bool Die()
    {
        if (!IsAlive || Invulnerable) return false;
        IsAlive = false;
        ShotLevel = 1;
        if (manager != null)
        {
            manager.SpawnExplosion(transform.position, new Color(1f, 0.6f, 0.2f), 1.8f);
            manager.AddCameraShake(0.7f);
            if (manager.Audio != null) manager.Audio.PlayPlayerDeath();
            manager.OnPlayerDeath();
        }
        gameObject.SetActive(false);
        return true;
    }

    public void Revive()
    {
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        transform.position = new Vector3(0f, manager != null ? manager.PlayerStartY : -3.85f, 0f);
        IsAlive = true;
        gameObject.SetActive(true);
        StartCoroutine(InvulnerabilityBlink(2f));
    }

    /// <summary>
    /// Full reset for a new game (restart key). Restores IsAlive — without
    /// this, restarting after a death left the ship visible but frozen,
    /// because Update() early-returns while !IsAlive.
    /// </summary>
    public void ResetForNewGame()
    {
        StopAllCoroutines(); // cancel any respawn blink still in progress
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        transform.position = new Vector3(0f, manager != null ? manager.PlayerStartY : -3.85f, 0f);
        IsAlive = true;
        ShotLevel = 1;
        CurrentWeapon = WeaponType.Blaster;
        Invulnerable = false;
        if (model != null) model.gameObject.SetActive(true);
        gameObject.SetActive(true);
    }

    public void HideForRespawn()
    {
        IsAlive = false;
        gameObject.SetActive(false);
    }

    private IEnumerator InvulnerabilityBlink(float duration)
    {
        Invulnerable = true;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (model != null) model.gameObject.SetActive(Mathf.FloorToInt(elapsed * 8f) % 2 == 0);
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (model != null) model.gameObject.SetActive(true);
        Invulnerable = false;
    }
}
