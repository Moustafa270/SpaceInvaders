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
public class Projectile : MonoBehaviour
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

    private struct MotionProfile
    {
        public float Gravity;
        public float LinearDrag;
        public float QuadDrag;
        public float CruiseSpeed;
        public float Thrust;
        public float InheritFactor;
        public float RollRate;
        public float SpinRate;
        public float TumbleRate;
        public float WobbleAccel;
        public float WobbleFreq;
    }

    private static MotionProfile MotionFor(ProjectileStyle style, float terminalSpeed)
    {
        MotionProfile p = new MotionProfile();
        switch (style)
        {
            case ProjectileStyle.Pea:
                p.LinearDrag = 0.04f; p.InheritFactor = 0.08f; p.RollRate = 900f;
                break;
            case ProjectileStyle.Orb:
                p.LinearDrag = 0.06f; p.InheritFactor = 0.15f; p.SpinRate = 180f;
                p.WobbleAccel = 7f; p.WobbleFreq = 1.3f;
                break;
            case ProjectileStyle.Missile:
                p.Gravity = 1.0f; p.LinearDrag = 0.02f; p.CruiseSpeed = 13f; p.Thrust = 16f;
                p.InheritFactor = 0.35f; p.RollRate = 360f;
                break;
            case ProjectileStyle.EggBomb:
                p.Gravity = 7.5f; p.InheritFactor = 0.85f; p.TumbleRate = 150f;
                float term = terminalSpeed > 0.1f ? terminalSpeed : 6f;
                p.QuadDrag = p.Gravity / (term * term);
                break;
            default: // Bullet
                p.LinearDrag = 0.02f; p.InheritFactor = 0.10f; p.RollRate = 720f;
                break;
        }
        return p;
    }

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
        new System.Collections.Generic.List<Invader>();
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

    private static Vector2 BaseExtentsFor(ProjectileStyle style)
    {
        switch (style)
        {
            case ProjectileStyle.Pea: return new Vector2(0.06f, 0.22f);
            case ProjectileStyle.Orb: return new Vector2(0.16f, 0.30f);
            case ProjectileStyle.Missile: return new Vector2(0.16f, 0.20f);
            case ProjectileStyle.EggBomb: return new Vector2(0.16f, 0.18f);
            default: return new Vector2(0.07f, 0.34f);
        }
    }

    private void BuildModel()
    {
        if (model != null) return;
        model = MaterialFactory.Child("Model", transform);
        if (Kind == ProjectileKind.PlayerBullet)
        {
            bulletModel = BuildBulletModel();
            peaModel = BuildPeaModel();
            orbModel = BuildOrbModel();
            missileModel = BuildMissileModel();
        }
        else
        {
            eggModel = BuildEggModel();
        }
        ActivateStyle(Style);
    }

    private Transform StyleChild(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(model, false);
        return go.transform;
    }

    private Transform BuildBulletModel()
    {
        Transform root = StyleChild("Bullet");
        Material mat = MaterialFactory.Emissive(new Color(1f, 0.95f, 0.55f), 3f);
        Material dark = MaterialFactory.Plain(new Color(0.45f, 0.4f, 0.2f));
        MaterialFactory.Part(PrimitiveType.Cylinder, "Body", root, Vector3.zero,
            new Vector3(0.09f, 0.55f, 0.09f), mat);
        MaterialFactory.Part(PrimitiveType.Sphere, "Tip", root, new Vector3(0f, 0.28f, 0f),
            Vector3.one * 0.11f, mat);
        MaterialFactory.Part(PrimitiveType.Sphere, "Tail", root, new Vector3(0f, -0.28f, 0f),
            Vector3.one * 0.09f, mat);
        // Off-axis stripe so longitudinal roll is visible.
        MaterialFactory.Part(PrimitiveType.Cube, "Stripe", root, new Vector3(0.045f, 0f, 0f),
            new Vector3(0.02f, 0.5f, 0.02f), dark);
        // Additive tracer streak behind the body (texture fades along its length).
        Material streak = MaterialFactory.Fx(FxTextures.Get("trace_01"), true, 1.8f, new Color(1f, 0.9f, 0.5f));
        MaterialFactory.Part(PrimitiveType.Quad, "Streak", root, new Vector3(0f, -0.62f, 0.06f),
            new Vector3(0.16f, 1.15f, 1f), streak);
        return root;
    }

    private Transform BuildPeaModel()
    {
        Transform root = StyleChild("Pea");
        Material mat = MaterialFactory.Emissive(new Color(0.55f, 0.95f, 1f), 3f);
        Material dark = MaterialFactory.Plain(new Color(0.2f, 0.45f, 0.55f));
        MaterialFactory.Part(PrimitiveType.Cylinder, "Body", root, Vector3.zero,
            new Vector3(0.07f, 0.42f, 0.07f), mat);
        MaterialFactory.Part(PrimitiveType.Sphere, "Tip", root, new Vector3(0f, 0.22f, 0f),
            Vector3.one * 0.09f, mat);
        MaterialFactory.Part(PrimitiveType.Cube, "Stripe", root, new Vector3(0.035f, 0f, 0f),
            new Vector3(0.018f, 0.38f, 0.018f), dark);
        Material streak = MaterialFactory.Fx(FxTextures.Get("trace_02"), true, 1.8f, new Color(0.5f, 0.9f, 1f));
        MaterialFactory.Part(PrimitiveType.Quad, "Streak", root, new Vector3(0f, -0.48f, 0.06f),
            new Vector3(0.12f, 0.85f, 1f), streak);
        return root;
    }

    private Transform BuildOrbModel()
    {
        Transform root = StyleChild("Orb");
        Material mat = MaterialFactory.Emissive(new Color(0.72f, 0.4f, 1f), 2.8f);
        Material core = MaterialFactory.Emissive(new Color(0.95f, 0.85f, 1f), 3.2f);
        MaterialFactory.Part(PrimitiveType.Sphere, "Body", root, Vector3.zero,
            new Vector3(0.34f, 0.62f, 0.34f), mat);
        GameObject coreGo = MaterialFactory.Part(PrimitiveType.Sphere, "Core", root, new Vector3(0f, 0.1f, -0.12f),
            Vector3.one * 0.18f, core);
        orbCore = coreGo.transform;
        Material halo = MaterialFactory.Fx(FxTextures.Get("light_01"), true, 1.5f, new Color(0.72f, 0.4f, 1f));
        MaterialFactory.Part(PrimitiveType.Quad, "Halo", root, new Vector3(0f, 0f, 0.18f),
            new Vector3(0.95f, 0.95f, 1f), halo);
        return root;
    }

    private Transform BuildMissileModel()
    {
        Transform root = StyleChild("Missile");
        Material body = MaterialFactory.Emissive(new Color(0.85f, 0.87f, 0.9f), 0.7f);
        Material tip = MaterialFactory.Emissive(new Color(1f, 0.4f, 0.15f), 2.4f);
        Material fin = MaterialFactory.Emissive(new Color(0.9f, 0.3f, 0.2f), 1.2f);
        MaterialFactory.Part(PrimitiveType.Cylinder, "Body", root, Vector3.zero,
            new Vector3(0.16f, 0.5f, 0.16f), body);
        MaterialFactory.ConePart("Nose", root, new Vector3(0f, 0.38f, 0f),
            new Vector3(0.17f, 0.3f, 0.17f), tip);
        GameObject flameGo = MaterialFactory.ConePart("Flame", root, new Vector3(0f, -0.36f, 0f),
            new Vector3(0.13f, 0.26f, 0.13f), tip, new Vector3(0f, 0f, 180f));
        missileFlame = flameGo.transform;
        missileFlameBaseScale = flameGo.transform.localScale;
        for (int i = 0; i < 4; i++)
        {
            float ang = i * 90f;
            Vector3 off = Quaternion.Euler(0f, 0f, ang) * Vector3.up * 0.16f;
            MaterialFactory.Part(PrimitiveType.Cube, "Fin" + i, root,
                new Vector3(off.x, -0.24f, off.y), new Vector3(0.16f, 0.24f, 0.05f), fin,
                new Vector3(0f, 0f, ang));
        }
        // Attached continuous exhaust (flame) + smoke, emitted from the tail in world space.
        missileExhaust = BuildEmitter(root, new Vector3(0f, -0.5f, 0f), "flame_01", true, 2.2f,
            new Color(1f, 0.55f, 0.25f), 70f, 0.4f, 0.32f, 2.5f, 4.5f, true, 28f, false);
        missileSmoke = BuildEmitter(root, new Vector3(0f, -0.45f, 0f), "smoke_01", false, 1f,
            new Color(0.6f, 0.6f, 0.65f, 0.5f), 26f, 0.7f, 0.4f, 1.2f, 2.8f, true, 35f, true);
        return root;
    }

    private Transform BuildEggModel()
    {
        Transform root = StyleChild("EggBomb");
        Material mat = MaterialFactory.Emissive(new Color(1f, 0.45f, 0.25f), 2.6f);
        MaterialFactory.Part(PrimitiveType.Sphere, "Core", root, Vector3.zero,
            Vector3.one * 0.30f, mat);
        MaterialFactory.ConePart("Spike", root, new Vector3(0f, -0.22f, 0f),
            new Vector3(0.16f, 0.30f, 0.16f), mat, new Vector3(0f, 0f, 180f));
        MaterialFactory.Part(PrimitiveType.Sphere, "Eye", root, new Vector3(0f, 0.02f, -0.13f),
            Vector3.one * 0.10f, MaterialFactory.Emissive(Color.white, 2f));
        // Attached smoke trail so the falling arc reads in the air.
        eggSmoke = BuildEmitter(root, new Vector3(0f, 0.12f, 0.05f), "smoke_01", false, 1f,
            new Color(0.62f, 0.6f, 0.62f, 0.45f), 18f, 0.8f, 0.5f, 0.12f, 0.4f, false, 0f, true);
        return root;
    }

    /// <summary>Continuous world-space emitter child (missile exhaust / egg smoke). Cone emitters are rotated to point along local -Y (backward).</summary>
    private ParticleSystem BuildEmitter(Transform parent, Vector3 localPos, string textureName, bool additive,
        float intensity, Color tint, float rate, float lifetime, float size,
        float speedMin, float speedMax, bool cone, float coneAngle, bool grow)
    {
        GameObject go = new GameObject("Emitter");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        if (cone) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.material = MaterialFactory.Fx(FxTextures.Get(textureName), additive, intensity, tint);
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.sortingOrder = 18;

        ParticleSystem.MainModule main = ps.main;
        main.duration = 2f;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime * 1.25f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.25f);
        main.startColor = tint;
        main.gravityModifier = 0f;
        main.maxParticles = 48;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = rate;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        if (cone)
        {
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.07f;
            shape.angle = coneAngle;
        }
        else
        {
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;
        }

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = grad;

        ParticleSystem.SizeOverLifetimeModule sizeMod = ps.sizeOverLifetime;
        sizeMod.enabled = true;
        AnimationCurve curve = grow
            ? AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f)
            : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f));
        ParticleSystem.MinMaxCurve mm = new ParticleSystem.MinMaxCurve();
        mm.mode = ParticleSystemCurveMode.Curve;
        mm.curve = curve;
        sizeMod.size = mm;

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    private void ActivateStyle(ProjectileStyle style)
    {
        if (bulletModel != null) bulletModel.gameObject.SetActive(style == ProjectileStyle.Bullet);
        if (peaModel != null) peaModel.gameObject.SetActive(style == ProjectileStyle.Pea);
        if (orbModel != null) orbModel.gameObject.SetActive(style == ProjectileStyle.Orb);
        if (missileModel != null) missileModel.gameObject.SetActive(style == ProjectileStyle.Missile);
        if (eggModel != null) eggModel.gameObject.SetActive(style == ProjectileStyle.EggBomb);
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
        baseModelScale = modelScale;
        baseHalfExtents = BaseExtentsFor(style);
        HalfExtents = baseHalfExtents * extentsScale;
        ActivateStyle(style);
        ResetModelPose();
        OrientToVelocity(Velocity);
        gameObject.SetActive(true);
        RestartAttachedEmitters();
    }

    private void RestartAttachedEmitters()
    {
        if (Style == ProjectileStyle.Missile)
        {
            RestartEmitter(missileExhaust);
            RestartEmitter(missileSmoke);
        }
        else if (Style == ProjectileStyle.EggBomb)
        {
            RestartEmitter(eggSmoke);
        }
    }

    private static void RestartEmitter(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.Play();
    }

    private void StopAttachedEmitters()
    {
        if (missileExhaust != null) missileExhaust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (missileSmoke != null) missileSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (eggSmoke != null) eggSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OrientToVelocity(Vector2 velocity)
    {
        if (model == null || Style == ProjectileStyle.EggBomb) return;
        if (velocity.sqrMagnitude < 0.001f) return;
        float z = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 90f;
        model.localRotation = Quaternion.Euler(0f, 0f, z);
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
        if (bulletModel != null) bulletModel.localRotation = Quaternion.identity;
        if (peaModel != null) peaModel.localRotation = Quaternion.identity;
        if (orbModel != null) orbModel.localRotation = Quaternion.identity;
        if (orbCore != null) orbCore.localRotation = Quaternion.identity;
        if (missileModel != null) missileModel.localRotation = Quaternion.identity;
        if (missileFlame != null) missileFlame.localScale = missileFlameBaseScale;
        if (eggModel != null)
        {
            eggModel.localRotation = Quaternion.identity;
            eggModel.localScale = Vector3.one;
        }
    }

    public void Deactivate()
    {
        homingTarget = null;
        StopAttachedEmitters();
        gameObject.SetActive(false);
    }

    private Vector2 ComputeAcceleration(float stepAge)
    {
        Vector2 acc = new Vector2(0f, -gravity);
        float speed = Velocity.magnitude;
        if (speed > 0.001f)
        {
            Vector2 n = Velocity / speed;
            acc -= Velocity * linearDrag;
            acc -= Velocity * (quadDrag * speed);
            if (Style == ProjectileStyle.Missile)
            {
                float f = Mathf.Clamp01(1f - speed / Mathf.Max(1f, cruiseSpeed));
                acc += n * (thrust * f);
            }
            if (Style == ProjectileStyle.Orb)
            {
                Vector2 perp = new Vector2(-n.y, n.x);
                float wob = Mathf.Sin(stepAge * Mathf.PI * 2f * wobbleFreq) * wobbleAccel * Mathf.Exp(-stepAge * 0.6f);
                acc += perp * wob;
            }
        }
        else if (Style == ProjectileStyle.Missile)
        {
            acc += lastHeading * thrust;
        }
        return acc;
    }

    private void AcquireHomingTarget()
    {
        if (homingTarget != null && homingTarget.IsAlive) return;
        homingTarget = null;
        if (manager == null || manager.Director == null) return;
        Vector3 p = transform.position;
        Invader bestAhead = null;
        float bestAheadSq = float.MaxValue;
        Invader bestAny = null;
        float bestAnySq = float.MaxValue;
        foreach (Invader inv in manager.Director.AllInvaders)
        {
            if (!inv.IsAlive) continue;
            Vector3 d = inv.transform.position - p;
            float sq = d.sqrMagnitude;
            if (sq < bestAnySq) { bestAnySq = sq; bestAny = inv; }
            if (sq > 0.001f && Vector2.Dot(lastHeading, (Vector2)d.normalized) > 0.05f && sq < bestAheadSq)
            {
                bestAheadSq = sq;
                bestAhead = inv;
            }
        }
        homingTarget = bestAhead != null ? bestAhead : bestAny;
    }

    private void SteerHoming(float stepDt, float stepAge)
    {
        if (stepAge < 0.08f) return; // launch straight off the rail first
        if (homingTarget == null || !homingTarget.IsAlive) AcquireHomingTarget();
        if (homingTarget == null) return;
        Vector2 toTarget = (Vector2)(homingTarget.transform.position - transform.position);
        float dist = toTarget.magnitude;
        if (dist < 0.001f) return;
        float speed = Mathf.Max(5f, Velocity.magnitude);
        float tau = dist / speed;
        Vector2 aim = (Vector2)homingTarget.transform.position + homingTarget.CurrentVelocity * (tau * 0.75f);
        Vector2 toAim = aim - (Vector2)transform.position;
        if (toAim.sqrMagnitude < 0.001f) return;
        float curAng = Mathf.Atan2(lastHeading.y, lastHeading.x);
        float wantAng = Mathf.Atan2(toAim.y, toAim.x);
        float delta = Mathf.DeltaAngle(curAng * Mathf.Rad2Deg, wantAng * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        float turnRate = Mathf.Lerp(2.2f, 4.5f, Mathf.Clamp01(stepAge / 0.5f));
        float maxTurn = turnRate * stepDt;
        float newAng = curAng + Mathf.Clamp(delta, -maxTurn, maxTurn);
        Vector2 heading = new Vector2(Mathf.Cos(newAng), Mathf.Sin(newAng));
        float spd = Velocity.magnitude;
        if (spd > 0.001f) Velocity = heading * spd;
        lastHeading = heading;
    }

    private void UpdateVisuals(float dt)
    {
        switch (Style)
        {
            case ProjectileStyle.Bullet:
                if (bulletModel != null) bulletModel.Rotate(0f, rollRate * dt, 0f);
                break;
            case ProjectileStyle.Pea:
                if (peaModel != null) peaModel.Rotate(0f, rollRate * dt, 0f);
                break;
            case ProjectileStyle.Orb:
                if (orbModel != null) orbModel.Rotate(0f, 0f, spinRate * dt);
                if (orbCore != null) orbCore.Rotate(0f, 0f, -spinRate * 1.4f * dt);
                break;
            case ProjectileStyle.Missile:
                if (missileModel != null) missileModel.Rotate(0f, rollRate * dt, 0f);
                if (missileFlame != null)
                {
                    float thrustF = Mathf.Clamp01(Speed / Mathf.Max(1f, cruiseSpeed));
                    float f = 0.75f + thrustF * 0.5f + Mathf.Sin(age * 47f) * 0.12f + Random.Range(-0.08f, 0.08f);
                    missileFlame.localScale = new Vector3(
                        missileFlameBaseScale.x * f, missileFlameBaseScale.y * f, missileFlameBaseScale.z * f);
                }
                if (missileExhaust != null)
                {
                    ParticleSystem.EmissionModule em = missileExhaust.emission;
                    em.rateOverTime = Mathf.Lerp(35f, 75f, Mathf.Clamp01(Speed / Mathf.Max(1f, cruiseSpeed)));
                }
                break;
            case ProjectileStyle.EggBomb:
                if (eggModel != null)
                {
                    eggModel.Rotate(tumbleRate * dt, 0f, 0f);
                    float pulse = 1f + Mathf.Sin(age * 9f) * 0.04f;
                    eggModel.localScale = Vector3.one * pulse;
                }
                break;
        }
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
                Vector2 perp = new Vector2(-lastHeading.y, lastHeading.x);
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
