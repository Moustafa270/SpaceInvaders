using UnityEngine;

public enum ProjectileKind
{
    PlayerBullet,
    EnemyBomb
}

public enum ProjectileStyle
{
    Bullet,
    Pea,
    Orb,
    Missile,
    EggBomb
}

/// <summary>
/// Pooled projectile on the XY gameplay plane, moved with a believable
/// arcade motion model (gravity/drag/thrust/wobble per style, integrated
/// semi-implicitly inside the swept substeps so nothing tunnels).
/// Hit resolution stays manual AABB in GameManager. Weapon styles are model
/// children toggled at launch; Missile/EggBomb carry attached continuous
/// particle emitters (world-space), the Orb uses distance-spaced pooled
/// trail puffs, and Bullet/Pea use tracer streak meshes.
/// </summary>
public partial class Projectile : MonoBehaviour
{
    public ProjectileKind Kind;
    public ProjectileStyle Style = ProjectileStyle.Bullet;
    public float Speed = 13f;
    public Vector2 Velocity;
    public Vector2 HalfExtents;
    public int Damage = 1;
    /// <summary>Enemies this projectile can pass through (0 = despawn on first hit).</summary>
    public int PierceRemaining;
    /// <summary>Speed multiplier inflicted on hit invaders (1 = none).</summary>
    public float SlowFactor = 1f;
    public float SlowDuration;
    /// <summary>Splash radius applied on impact (0 = none, missiles only).</summary>
    public float SplashRadius;
    /// <summary>Fall terminal speed for drag-driven styles (egg bombs; 0 = profile default).</summary>
    public float TerminalSpeed;

    // Live motion state (reset every launch).
    private float gravity;
    private float linearDrag;
    private float quadDrag;
    private float cruiseSpeed;
    private float thrust;
    private float inheritFactor;
    private float rollRate;
    private float spinRate;
    private float tumbleRate;
    private float wobbleAccel;
    private float wobbleFreq;
    private float age;
    private Vector2 lastHeading = Vector2.up;
    private float trailDistance;

    private Vector2 baseHalfExtents;
    private Vector3 baseModelScale = Vector3.one;
    private readonly System.Collections.Generic.List<Invader> pierceHitSet =
        new();
    public bool IsActive => gameObject.activeSelf;

    private GameManager manager;
    private Transform model;
    private Transform bulletModel;
    private Transform peaModel;
    private Transform orbModel;
    private Transform orbCore;
    private Transform missileModel;
    private Transform missileFlame;
    private Vector3 missileFlameBaseScale = Vector3.one;
    private Transform eggModel;
    private ParticleSystem missileExhaust;
    private ParticleSystem missileSmoke;
    private ParticleSystem eggSmoke;
    private Invader homingTarget;

    public void Initialize(GameManager gameManager, ProjectileKind kind)
    {
        manager = gameManager;
        Kind = kind;
        Style = Kind == ProjectileKind.PlayerBullet ? ProjectileStyle.Bullet : ProjectileStyle.EggBomb;
        HalfExtents = BaseExtentsFor(Style);
        baseHalfExtents = HalfExtents;
        BuildModel();
        gameObject.SetActive(false);
    }

    public void Launch(Vector3 position, float speed)
    {
        Vector2 vel = Kind == ProjectileKind.PlayerBullet
            ? Vector2.up * speed
            : Vector2.down * speed;
        LaunchCore(position, vel, Vector3.one, 1f, 1, 0,
            Kind == ProjectileKind.PlayerBullet ? ProjectileStyle.Bullet : ProjectileStyle.EggBomb, 1f, 0f, 0f, Vector2.zero, 0f);
    }

    /// <summary>Player bullet launch at an angle (degrees from vertical). Shooter velocity is inherited at a per-style fraction.</summary>
    public void Launch(Vector3 position, float speed, float angleDeg, Vector2 shooterVelocity = default)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        Vector2 vel = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * speed;
        LaunchCore(position, vel, Vector3.one, 1f, 1, 0, ProjectileStyle.Bullet, 1f, 0f, 0f, shooterVelocity, 0f);
    }

    /// <summary>General launch for weapon variants (damage / pierce / scaled shells).</summary>
    public void Launch(Vector3 position, Vector2 velocity, Vector3 modelScale,
        float extentsScale, int damage, int pierce)
    {
        ProjectileStyle style = Kind == ProjectileKind.PlayerBullet ? ProjectileStyle.Bullet : ProjectileStyle.EggBomb;
        LaunchCore(position, velocity, modelScale, extentsScale, damage, pierce, style, 1f, 0f, 0f, Vector2.zero, 0f);
    }

    /// <summary>Full launch: style, status effect, splash, shooter-velocity inheritance and terminal speed per weapon.</summary>
    public void Launch(Vector3 position, Vector2 velocity, Vector3 modelScale,
        float extentsScale, int damage, int pierce, ProjectileStyle style,
        float slowFactor, float slowDuration, float splashRadius,
        Vector2 shooterVelocity = default, float terminalSpeed = 0f)
    {
        LaunchCore(position, velocity, modelScale, extentsScale, damage, pierce,
            style, slowFactor, slowDuration, splashRadius, shooterVelocity, terminalSpeed);
    }

    private void LaunchCore(Vector3 position, Vector2 velocity, Vector3 modelScale,
        float extentsScale, int damage, int pierce, ProjectileStyle style,
        float slowFactor, float slowDuration, float splashRadius,
        Vector2 shooterVelocity, float terminalSpeed)
    {
        MotionProfile p = MotionFor(style, terminalSpeed);
        gravity = p.Gravity;
        linearDrag = p.LinearDrag;
        quadDrag = p.QuadDrag;
        cruiseSpeed = p.CruiseSpeed;
        thrust = p.Thrust;
        inheritFactor = p.InheritFactor;
        rollRate = p.RollRate;
        spinRate = p.SpinRate;
        tumbleRate = p.TumbleRate;
        wobbleAccel = p.WobbleAccel;
        wobbleFreq = p.WobbleFreq;
        TerminalSpeed = terminalSpeed;

        transform.position = position;
        Velocity = velocity + shooterVelocity * inheritFactor;
        Speed = Velocity.magnitude;
        lastHeading = Velocity.sqrMagnitude > 0.001f ? Velocity.normalized : Vector2.up;
        Damage = Mathf.Max(1, damage);
        PierceRemaining = Mathf.Max(0, pierce);
        Style = style;
        SlowFactor = slowFactor;
        SlowDuration = slowDuration;
        SplashRadius = splashRadius;
        homingTarget = null;
        age = 0f;
        trailDistance = 0f;
        pierceHitSet.Clear();
        // Visual-only shrink: extents below stay unscaled so hit resolution is unchanged.
        baseModelScale = modelScale * 0.75f;
        baseHalfExtents = BaseExtentsFor(style);
        HalfExtents = baseHalfExtents * extentsScale;
        ActivateStyle(style);
        ResetModelPose();
        OrientToVelocity(Velocity);
        gameObject.SetActive(true);
        RestartAttachedEmitters();
    }

    public bool HasHitInvader(Invader inv) => pierceHitSet.Contains(inv);

    public void MarkInvaderHit(Invader inv)
    {
        if (!pierceHitSet.Contains(inv)) pierceHitSet.Add(inv);
    }

    public void Deactivate()
    {
        homingTarget = null;
        StopAttachedEmitters();
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!gameObject.activeSelf || manager == null) return;
        if (manager.State != GameManager.StateType.Playing) return;

        float dt = Time.deltaTime;
        if (Velocity.sqrMagnitude < 0.0001f)
            Velocity = lastHeading * Speed;

        if (Style == ProjectileStyle.Missile) AcquireHomingTarget();

        Vector3 frameStart = transform.position;

        // Swept semi-implicit integration: accelerate, then move a substep, then hit-test.
        float travel = Velocity.magnitude * dt;
        int steps = Mathf.Clamp(Mathf.CeilToInt(travel / 0.15f), 1, 80);
        float stepDt = dt / steps;
        float stepAge = age;
        for (int i = 0; i < steps; i++)
        {
            if (Style == ProjectileStyle.Missile) SteerHoming(stepDt, stepAge);
            Velocity += ComputeAcceleration(stepAge) * stepDt;
            if (Velocity.sqrMagnitude > 0.001f) lastHeading = Velocity.normalized;
            transform.position += (Vector3)(Velocity * stepDt);
            stepAge += stepDt;
            if (manager.HandleProjectile(this)) return;
        }
        age = stepAge;
        Speed = Velocity.magnitude;
        OrientToVelocity(Velocity);
        UpdateVisuals(dt);

        // Orb trail: distance-spaced pooled puffs drifting backward from the tail.
        if (Style == ProjectileStyle.Orb)
        {
            trailDistance += (transform.position - frameStart).magnitude;
            while (trailDistance >= 0.18f)
            {
                trailDistance -= 0.18f;
                Vector3 tail = transform.position - (Vector3)(lastHeading * 0.35f);
                Vector2 perp = new(-lastHeading.y, lastHeading.x);
                Vector2 tVel = -lastHeading * 1.1f + perp * Random.Range(-0.3f, 0.3f);
                float rot = Mathf.Atan2(lastHeading.y, lastHeading.x) - Mathf.PI * 0.5f;
                manager.SpawnTrailPuff(tail, new Color(0.75f, 0.45f, 1f), rot,
                    Random.Range(0.45f, 0.65f), 0.45f, tVel);
            }
        }

        Vector3 p = transform.position;
        if (p.y > manager.TopY + 0.7f || p.y < manager.BottomY - 0.4f ||
            Mathf.Abs(p.x) > manager.HalfWidth + 1.5f)
            Deactivate();
    }
}
