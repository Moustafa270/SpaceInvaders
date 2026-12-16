using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public enum WeaponType
{
    Blaster,
    MachineGun,
    LightningGun,
    NeutronLance,
    Missiles,
    Laser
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
    /// <summary>Smoothed actual lateral velocity (units/s); projectiles inherit a per-style fraction of it.</summary>
    public Vector2 CurrentVelocity { get; private set; }
    public readonly Vector2 HalfExtents = new Vector2(0.80f, 0.42f);

    private GameManager manager;
    private Transform model;
    private Quaternion modelBaseRotation = Quaternion.identity;
    private Vector3 modelBaseScale = Vector3.one;
    private Vector3 modelBaseLocalPosition = Vector3.zero;
    private float recoilOffset;
    private float recoilPitch;
    private int volleyCounter;
    private const string PlayerShipName = "Thresher";
    private Transform flame;
    private InputActionMap actionMap;
    private InputAction moveAction;
    private InputAction fireAction;
    private float fireCooldown;
    private float banking;
    private LightningEffect lightning;
    private BeamEffect beam;
    private bool laserActive;
    private float laserImpactTimer;
    private float laserShakeTimer;
    private readonly System.Collections.Generic.Dictionary<Invader, float> laserDamage =
        new System.Collections.Generic.Dictionary<Invader, float>();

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
        if (beam == null)
        {
            GameObject beamGo = new GameObject("BeamEffect");
            beam = beamGo.AddComponent<BeamEffect>();
            beam.Build();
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
            modelBaseLocalPosition = model.localPosition;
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
        modelBaseLocalPosition = model.localPosition;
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

        float dtMove = Time.deltaTime;
        Vector3 pos = transform.position;
        float prevX = pos.x;
        pos.x += inputX * MoveSpeed * dtMove;
        float limit = manager.HalfWidth - 0.65f;
        pos.x = Mathf.Clamp(pos.x, -limit, limit);
        pos.y = manager.PlayerStartY;
        transform.position = pos;

        if (dtMove > 0f)
        {
            Vector2 instant = new Vector2((pos.x - prevX) / dtMove, 0f);
            CurrentVelocity = Vector2.Lerp(CurrentVelocity, instant, 0.5f);
        }
        else
        {
            CurrentVelocity = Vector2.zero;
        }

        // Recoil decay (position kick down + pitch kick, applied to the model).
        if (recoilOffset > 0.001f || recoilPitch > 0.01f)
        {
            float decay = Mathf.Exp(-10f * dtMove);
            recoilOffset *= decay;
            recoilPitch *= decay;
            if (recoilOffset < 0.001f) recoilOffset = 0f;
            if (recoilPitch < 0.01f) recoilPitch = 0f;
        }
        else
        {
            recoilOffset = 0f;
            recoilPitch = 0f;
        }

        banking = Mathf.Lerp(banking, inputX, Time.deltaTime * 10f);
        if (model != null)
        {
            model.localRotation = modelBaseRotation * Quaternion.Euler(0f, banking * 16f, -banking * 9f + recoilPitch);
            model.localPosition = modelBaseLocalPosition + new Vector3(0f, -recoilOffset, 0f);
        }

        fireCooldown -= Time.deltaTime;
        if (fireAction == null) return;
        if (Time.timeScale <= 0f)
        {
            if (laserActive) StopLaserFx();
            return;
        }
        if (CurrentWeapon == WeaponType.Laser)
        {
            if (fireAction.IsPressed())
                FireLaser(transform.position + new Vector3(0f, 0.78f, -0.1f), Time.deltaTime);
            else if (laserActive)
                StopLaserFx();
        }
        else if (fireCooldown <= 0f && fireAction.WasPressedThisFrame())
        {
            TryFire();
        }
    }

    private void TryFire()
    {
        // Hitscan/beam weapons spawn no projectiles and bypass the bullet cap.
        bool hitscan = CurrentWeapon == WeaponType.LightningGun || CurrentWeapon == WeaponType.Laser;
        if (!hitscan && manager.CountActiveBullets() >= MaxActiveBullets) return;
        Vector3 nose = transform.position + new Vector3(0f, 0.78f, -0.1f);
        int lvl = Mathf.Clamp(ShotLevel, 1, MaxShotLevel);
        switch (CurrentWeapon)
        {
            case WeaponType.MachineGun: FireMachineGun(nose, lvl); break;
            case WeaponType.LightningGun: FireLightning(nose, lvl); break;
            case WeaponType.NeutronLance: FireNeutronLance(nose, lvl); break;
            case WeaponType.Missiles: FireMissiles(nose, lvl); break;
            case WeaponType.Laser: FireLaser(nose, 0f); break;
            default: FireBlaster(nose, lvl); break;
        }
    }

    private void AddRecoil(float amount)
    {
        recoilOffset = Mathf.Min(0.18f, recoilOffset + amount);
        recoilPitch = Mathf.Min(6f, recoilPitch + amount * 30f);
    }

    private static Vector2 RotateDeg(Vector2 v, float deg)
    {
        float rad = deg * Mathf.Deg2Rad;
        float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    private void FireBlaster(Vector3 nose, int lvl)
    {
        float[] angles = FanAngles[lvl - 1];
        Vector3 centerEmit = nose;
        foreach (float angle in angles)
        {
            float t = Mathf.Clamp(angle / 20f, -1f, 1f);
            Vector3 emit = nose + new Vector3(t * 0.62f, -Mathf.Abs(t) * 0.5f, 0f);
            if (Mathf.Approximately(angle, 0f)) centerEmit = emit;
            float spd = manager.PlayerBulletSpeed * (1f + Random.Range(-0.015f, 0.015f));
            Projectile bullet = manager.GetProjectile(ProjectileKind.PlayerBullet);
            bullet.Launch(emit, spd, angle + Random.Range(-0.25f, 0.25f), CurrentVelocity);
        }
        fireCooldown = 0.28f;
        AddRecoil(0.05f);
        if (manager != null)
        {
            manager.SpawnMuzzleFlash(centerEmit, WeaponInfo.ColorFor(WeaponType.Blaster), Vector2.up);
            manager.SpawnMuzzleSmoke(centerEmit, Vector2.up);
        }
        if (manager.Audio != null) manager.Audio.PlayPlayerShoot();
    }

    private void FireMachineGun(Vector3 nose, int lvl)
    {
        volleyCounter++;
        float speed = manager.PlayerBulletSpeed + 2f;
        float[] offsets = lvl <= 1 ? new[] { 0f }
            : lvl <= 3 ? new[] { -0.18f, 0.18f }
            : new[] { -0.24f, 0f, 0.24f };
        Vector3 primaryEmit = nose;
        bool first = true;
        foreach (float offset in offsets)
        {
            Vector3 emit;
            if (Mathf.Approximately(offset, 0f))
                emit = nose + new Vector3(volleyCounter % 2 == 0 ? 0.3f : -0.3f, -0.25f, 0f);
            else
                emit = nose + new Vector3(offset * 2.2f, -0.3f, 0f);
            if (first) { primaryEmit = emit; first = false; }
            float spd = speed * (1f + Random.Range(-0.03f, 0.03f));
            Vector2 vel = RotateDeg(Vector2.up * spd, Random.Range(-0.6f, 0.6f));
            LaunchBullet(emit, vel,
                Vector3.one * 0.85f, 0.85f, 1, 0, ProjectileStyle.Pea, 1f, 0f, 0f);
        }
        fireCooldown = Mathf.Max(0.07f, 0.13f - 0.012f * (lvl - 1));
        AddRecoil(0.018f);
        if (manager != null)
        {
            manager.SpawnMuzzleFlash(primaryEmit, WeaponInfo.ColorFor(WeaponType.MachineGun), Vector2.up);
            if (volleyCounter % 3 == 0) manager.SpawnMuzzleSmoke(primaryEmit, Vector2.up);
        }
        if (manager.Audio != null) manager.Audio.PlayPulseShoot();
    }

    private void FireMissiles(Vector3 nose, int lvl)
    {
        int count = lvl >= 3 ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            float side = count == 1 ? 0f : (i == 0 ? -0.35f : 0.35f);
            float ang = count == 1 ? 0f : (i == 0 ? -10f : 10f);
            float rad = ang * Mathf.Deg2Rad;
            // Soft launch at 5.5 u/s; the Missile motion profile thrusts it to ~13 cruise.
            Vector2 vel = RotateDeg(new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 5.5f, Random.Range(-2f, 2f));
            LaunchBullet(nose + new Vector3(side, -0.1f, 0f), vel,
                Vector3.one, 1f, 2, 0, ProjectileStyle.Missile, 1f, 0f, 1.25f);
        }
        fireCooldown = count == 1 ? 0.60f : 0.75f;
        AddRecoil(0.13f);
        if (manager != null)
        {
            manager.SpawnMuzzleFlash(nose, WeaponInfo.ColorFor(WeaponType.Missiles), Vector2.up);
            manager.SpawnMuzzleSmoke(nose, Vector2.up);
        }
        if (manager.Audio != null) manager.Audio.PlayMissileLaunch();
    }

    private void FireLaser(Vector3 nose, float dt)
    {
        if (beam == null) return;
        if (!laserActive)
        {
            laserActive = true;
            laserImpactTimer = 0f;
            laserShakeTimer = 0f;
            if (manager != null && manager.Audio != null) manager.Audio.StartLaser();
        }
        float endpointTop = manager != null ? manager.TopY + 0.5f : nose.y + 8f;
        bool hitAny = false;
        if (manager != null && manager.Director != null && dt > 0f)
        {
            // Prune accumulator entries for dead/gone invaders.
            var stale = new System.Collections.Generic.List<Invader>();
            foreach (var kv in laserDamage)
                if (kv.Key == null || !kv.Key.IsAlive) stale.Add(kv.Key);
            foreach (Invader s in stale) laserDamage.Remove(s);

            var all = manager.Director.AllInvaders;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Invader inv = all[i];
                if (inv == null || !inv.IsAlive) continue;
                Vector3 ip = inv.transform.position;
                if (ip.y + inv.HalfExtents.y < nose.y) continue;
                if (Mathf.Abs(ip.x - nose.x) > inv.HalfExtents.x + 0.32f) continue;
                hitAny = true;
                endpointTop = Mathf.Max(endpointTop, ip.y + inv.HalfExtents.y);
                if (inv.IsShielded) continue;
                float acc = (laserDamage.TryGetValue(inv, out float v) ? v : 0f) + 7f * dt;
                while (acc >= 1f && inv.IsAlive)
                {
                    acc -= 1f;
                    manager.Director.DamageInvader(inv, ip, 1);
                }
                if (inv.IsAlive) laserDamage[inv] = acc;
                else laserDamage.Remove(inv);
            }
        }
        Vector3 endpoint = new Vector3(nose.x, endpointTop, nose.z);
        beam.SetBeam(nose, endpoint);
        if (hitAny)
        {
            laserImpactTimer -= dt;
            if (laserImpactTimer <= 0f)
            {
                laserImpactTimer = 0.06f;
                if (manager != null) manager.SpawnHitSparks(endpoint, WeaponInfo.ColorFor(WeaponType.Laser), 0.8f);
            }
            laserShakeTimer -= dt;
            if (laserShakeTimer <= 0f && manager != null)
            {
                laserShakeTimer = 0.1f;
                manager.AddCameraShake(0.015f);
            }
        }
    }

    public void StopLaserFx()
    {
        if (beam != null) beam.Hide();
        laserActive = false;
        laserDamage.Clear();
        if (manager != null && manager.Audio != null) manager.Audio.StopLaser();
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
        AddRecoil(0.03f);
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

    private void FireNeutronLance(Vector3 nose, int lvl)
    {
        Vector2 vel = RotateDeg(Vector2.up * (16f * (1f + Random.Range(-0.01f, 0.01f))), Random.Range(-0.3f, 0.3f));
        LaunchBullet(nose, vel, new Vector3(0.7f, 1.6f, 0.7f), 0.6f, 1, lvl,
            ProjectileStyle.Orb, 0.55f, 1.25f, 0f);
        fireCooldown = 0.3f;
        AddRecoil(0.09f);
        if (manager != null)
        {
            manager.SpawnMuzzleFlash(nose, WeaponInfo.ColorFor(WeaponType.NeutronLance), Vector2.up);
            manager.SpawnMuzzleSmoke(nose, Vector2.up);
        }
        if (manager.Audio != null) manager.Audio.PlayNeutronShoot();
    }

    private void LaunchBullet(Vector3 pos, Vector2 velocity, Vector3 modelScale,
        float extentsScale, int damage, int pierce, ProjectileStyle style,
        float slowFactor, float slowDuration, float splashRadius)
    {
        Projectile bullet = manager.GetProjectile(ProjectileKind.PlayerBullet);
        bullet.Launch(pos, velocity, modelScale, extentsScale, damage, pierce,
            style, slowFactor, slowDuration, splashRadius, CurrentVelocity, 0f);
    }

    public void SetWeapon(WeaponType weapon)
    {
        if (weapon != CurrentWeapon && CurrentWeapon == WeaponType.Laser) StopLaserFx();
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
        StopLaserFx();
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
        StopLaserFx();
        StopAllCoroutines(); // cancel any respawn blink still in progress
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        transform.position = new Vector3(0f, manager != null ? manager.PlayerStartY : -3.85f, 0f);
        IsAlive = true;
        ShotLevel = 1;
        CurrentWeapon = WeaponType.Blaster;
        Invulnerable = false;
        CurrentVelocity = Vector2.zero;
        recoilOffset = 0f;
        recoilPitch = 0f;
        volleyCounter = 0;
        if (model != null)
        {
            model.gameObject.SetActive(true);
            model.localPosition = modelBaseLocalPosition;
        }
        gameObject.SetActive(true);
    }

    public void HideForRespawn()
    {
        StopLaserFx();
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
