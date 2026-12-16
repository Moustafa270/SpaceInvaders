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
public partial class PlayerController : MonoBehaviour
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
