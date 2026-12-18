using UnityEngine;

public enum EnemyBehavior
{
    Descend,     // straight down
    Sine,        // down + horizontal sine sway around BaseX
    Waypoint,    // follow a list of world waypoints, then keep descending
    DiveColumn,  // descend, then (if WillDive) lock onto the player and dive
    Diver,       // kamikaze dive toward the snapshot player position
    Holder,      // descend to a hold band, strafe and shoot, then resume descending
    Flee,        // coward: flee up to a top corner and escape
}

/// <summary>Chicken-Invaders-style personality layered on top of TypeIndex/ship.</summary>
public enum EnemyArchetype
{
    Standard,
    ArmoredElite,   // HP 3, cracks shrink/speed up per hit
    Gunner,         // holder shooter
    Coward,         // flees when damaged, bonus points if killed fleeing
    Shielded,       // invulnerable while bubble is up
    Diver,          // kamikaze
    MotherCarrier,  // carrier boss
    Mothership      // capital boss
}

/// <summary>
/// A single enemy flying downward. Visual model is primitive-built under a
/// swappable "Model" child. Movement is code-driven per behavior; escaping
/// off the bottom and player collisions are resolved via GameManager/director.
/// </summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public partial class Invader : MonoBehaviour
{
    public int Points;
    public EnemyType Type;
    public bool IsAlive = true;
    public Color DisplayColor = Color.green;
    public Vector2 HalfExtents = new(0.52f, 0.38f);
    public int Health = 1;
    public int MaxHealth = 1;
    public EnemyArchetype Archetype = EnemyArchetype.Standard;
    public bool IsShielded => shieldUp && Archetype == EnemyArchetype.Shielded;
    public bool IsFleeing => fleeing;
    /// <summary>Remaining slow time (seconds); speed multiplier while active is SlowFactor.</summary>
    public float SlowTimer;
    public float SlowFactor = 1f;
    /// <summary>Prepared ship prefab name under Resources/Ships (empty = primitive model).</summary>
    public string ShipPrefabName;
    public bool IsHolding => holding;

    public GameManager ManagerRef;
    public EnemyBehavior Behavior = EnemyBehavior.Descend;
    public float MoveSpeed = 1.2f;
    /// <summary>Smoothed actual velocity (units/s), sampled from displacement each frame. Bombs inherit a fraction of it.</summary>
    public Vector2 CurrentVelocity;

    // Sine
    public float BaseX;
    public float SineAmplitude;
    public float SineFrequency = 1.6f;
    public float SinePhase;

    // Waypoint
    public Vector3[] Waypoints;
    private int waypointIndex;

    // Dive
    public bool WillDive;
    public float DiveTriggerY = 2.2f;
    private bool diving;
    private Vector3 diveDir;
    private float diveSpeed;

    // Holder
    public float HoldY = 1.8f;
    public float HoldTime = 8f;
    public float ShootInterval = 1.8f;
    public float StrafeAmplitude = 0.9f;
    public float StrafeFrequency = 0.55f;
    private bool holding;
    private float holdTimer;
    private float holdBaseX;
    private float shootTimer;

    // Regular-squad hold-until-killed row (assigned by EnemyWaveDirector; shares HoldY).
    public bool HasHoldRow;
    public int HoldRowIndex = -1;

    // Archetype state
    private int armorStage;
    private bool shieldUp;
    private float shieldTimer;
    private GameObject shieldBubble;
    private bool fleeing;
    private Vector3 fleeDir;
    private float lowHpSmokeTimer;

    private Transform model;
    private GameObject frameA;
    private GameObject frameB;
    private Vector3 modelBaseScale = Vector3.one;
    private Quaternion modelBaseRotation = Quaternion.identity;
    private float age;
    private float animTimer;
    private bool secondFrame;

    public void Initialize(EnemyType type)
    {
        Type = type;
        EnemyTypeDef def = EnemyCatalog.For(type);
        Points = def.Points;
        DisplayColor = def.Color;
        IsAlive = true;
        Behavior = EnemyBehavior.Descend;
        MoveSpeed = 1.2f;
        Waypoints = null;
        waypointIndex = 0;
        WillDive = false;
        diving = false;
        holding = false;
        HasHoldRow = false;
        HoldRowIndex = -1;
        age = 0f;
        animTimer = Random.Range(0f, 0.4f);
        secondFrame = false;
        SetHealth(1);
        armorStage = 0;
        SlowTimer = 0f;
        SlowFactor = 1f;
        fleeing = false;
        CurrentVelocity = Vector2.zero;
        shieldUp = Archetype == EnemyArchetype.Shielded;
        shieldTimer = shieldUp ? 2.0f : 0f;
        lowHpSmokeTimer = 0.2f;
        bool builtFromPrefab = false;
        if (!string.IsNullOrEmpty(ShipPrefabName))
            builtFromPrefab = TryBuildShipModel(ShipPrefabName);
        if (!builtFromPrefab)
            BuildModel(DisplayColor);
        if (model != null)
        {
            modelBaseScale = model.localScale;
            modelBaseRotation = model.localRotation;
        }
        BuildShieldBubble();
    }

    /// <summary>Sets Health and MaxHealth together (bosses/armored elites).</summary>
    public void SetHealth(int hp)
    {
        Health = hp;
        MaxHealth = hp;
    }

    /// <summary>Applies/refreshes the slow status (strongest factor wins while active).</summary>
    public void ApplySlow(float factor, float duration)
    {
        if (duration <= 0f || factor >= 1f) return;
        if (SlowTimer <= 0f || factor < SlowFactor) SlowFactor = factor;
        SlowTimer = Mathf.Max(SlowTimer, duration);
    }

    /// <summary>Applies one bullet hit. Returns true if this invader died.</summary>
    public bool TakeDamage(Vector3 hitPos, int damage = 1, float slowFactor = 1f, float slowDuration = 0f,
        Vector2 impactDir = default)
    {
        if (!IsAlive) return true;
        if (IsShielded)
        {
            if (ManagerRef != null)
            {
                Vector2 normal = (Vector2)(hitPos - transform.position);
                if (normal.sqrMagnitude < 0.001f && impactDir.sqrMagnitude > 0.001f) normal = -impactDir;
                ManagerRef.SpawnHitSparks(hitPos, new Color(0.45f, 0.9f, 1f), 0.8f, normal.normalized);
                if (ManagerRef.Audio != null) ManagerRef.Audio.PlayShieldClang();
            }
            return false;
        }
        Health -= Mathf.Max(1, damage);
        if (slowDuration > 0f) ApplySlow(slowFactor, slowDuration);
        if (ManagerRef != null)
        {
            ManagerRef.SpawnExplosion(hitPos, DisplayColor, Health > 0 ? 0.6f : 1.2f);
            if (ManagerRef.Audio != null) ManagerRef.Audio.PlayInvaderHit();
        }
        if (Health > 0)
        {
            if (model != null) model.localScale = modelBaseScale * 1.07f;
            // Armored elite: each surviving hit cracks a stage (smaller, faster).
            if (Archetype == EnemyArchetype.ArmoredElite)
            {
                int stage = MaxHealth - Health;
                if (stage > armorStage)
                {
                    armorStage = stage;
                    HalfExtents *= 0.92f;
                    MoveSpeed *= 1.15f;
                    if (ManagerRef != null)
                    {
                        Vector2 normal = (Vector2)(hitPos - transform.position);
                        Vector2 refl = normal;
                        if (normal.sqrMagnitude > 0.001f && impactDir.sqrMagnitude > 0.001f)
                            refl = Vector2.Reflect(impactDir.normalized, normal.normalized);
                        ManagerRef.SpawnHitSparks(hitPos, DisplayColor, 1.4f, refl.normalized);
                        if (ManagerRef.Audio != null) ManagerRef.Audio.PlayArmorCrack();
                    }
                }
            }
            // Coward: first non-lethal hit sends it fleeing.
            if (Archetype == EnemyArchetype.Coward && !fleeing)
                StartFlee();
            return false;
        }
        return true;
    }

    private void StartFlee()
    {
        fleeing = true;
        Behavior = EnemyBehavior.Flee;
        holding = false;
        float side = 1f;
        float topY = 5f;
        float halfW = 8.5f;
        if (ManagerRef != null)
        {
            topY = ManagerRef.TopY;
            halfW = ManagerRef.HalfWidth;
        }
        if (ManagerRef != null && ManagerRef.Player != null)
            side = ManagerRef.Player.transform.position.x < transform.position.x ? 1f : -1f;
        else
            side = transform.position.x >= 0f ? 1f : -1f;
        Vector3 target = new(side * (halfW + 1.5f), topY + 2f, transform.position.z);
        fleeDir = (target - transform.position).normalized;
        if (ManagerRef != null && ManagerRef.Audio != null) ManagerRef.Audio.PlayCowardFlee();
    }

    /// <summary>Launches this invader as a kamikaze diver toward a snapshot target.</summary>
    public void LaunchDiveAt(Vector3 targetPos)
    {
        diving = true;
        Behavior = EnemyBehavior.Diver;
        diveDir = (targetPos - transform.position).normalized;
        diveSpeed = 4f;
        if (ManagerRef != null && ManagerRef.Audio != null) ManagerRef.Audio.PlayDiveWarn();
    }

    public void SetWaypoints(Vector3[] points)
    {
        Waypoints = points;
        waypointIndex = 0;
    }

    private void Update()
    {
        if (!IsAlive) return;
        if (ManagerRef == null) return;
        if (ManagerRef.State != GameManager.StateType.Playing) return;

        float dt = Time.deltaTime;
        age += dt;
        animTimer += dt;
        if (animTimer >= 0.42f)
        {
            animTimer = 0f;
            secondFrame = !secondFrame;
            SetAnimationFrame(secondFrame);
        }

        // Decay the damage punch back to rest scale.
        if (model != null)
            model.localScale = Vector3.Lerp(model.localScale, modelBaseScale, Time.deltaTime * 10f);

        // Slow status.
        if (SlowTimer > 0f)
        {
            SlowTimer -= dt;
            if (SlowTimer <= 0f) SlowFactor = 1f;
        }
        float spd = MoveSpeed * (SlowTimer > 0f ? SlowFactor : 1f);

        // Shield cycle (Swollen-style bubble).
        if (Archetype == EnemyArchetype.Shielded)
        {
            shieldTimer -= dt;
            if (shieldTimer <= 0f)
            {
                shieldUp = !shieldUp;
                shieldTimer = shieldUp ? 2.0f : 1.6f;
            }
            if (shieldBubble != null)
            {
                shieldBubble.SetActive(shieldUp);
                if (shieldUp)
                {
                    float pulse = 0.38f * (1f + Mathf.Sin(age * 5f) * 0.07f);
                    shieldBubble.transform.localScale = Vector3.one * pulse;
                }
            }
        }

        // Low-HP smoke for multi-HP enemies.
        if (MaxHealth > 1 && Health > 0 && Health < MaxHealth)
        {
            lowHpSmokeTimer -= dt;
            if (lowHpSmokeTimer <= 0f)
            {
                lowHpSmokeTimer = 0.35f;
                Vector3 off = new(Random.Range(-0.4f, 0.4f), Random.Range(-0.3f, 0.3f), 0f);
                ManagerRef.SpawnExplosion(transform.position + off, new Color(0.55f, 0.55f, 0.6f), 0.55f);
            }
        }

        Vector3 pos = transform.position;

        switch (Behavior)
        {
            case EnemyBehavior.Sine:
                pos.y -= spd * dt;
                pos.x = BaseX + Mathf.Sin(age * SineFrequency + SinePhase) * SineAmplitude;
                pos.x = Mathf.Clamp(pos.x, -(ManagerRef.HalfWidth - 0.4f), ManagerRef.HalfWidth - 0.4f);
                if (HasHoldRow && pos.y < HoldY) pos.y = HoldY;
                break;

            case EnemyBehavior.Waypoint:
                if (Waypoints != null && waypointIndex < Waypoints.Length)
                {
                    Vector3 target = Waypoints[waypointIndex];
                    pos = Vector3.MoveTowards(pos, target, spd * dt);
                    if ((pos - target).sqrMagnitude < 0.01f) waypointIndex++;
                }
                else
                {
                    pos.y -= spd * dt;
                }
                break;

            case EnemyBehavior.Flee:
                pos += fleeDir * (3.2f * (SlowTimer > 0f ? SlowFactor : 1f) * dt);
                break;

            case EnemyBehavior.DiveColumn:
                pos.y -= spd * dt;
                if (WillDive && !diving && pos.y <= DiveTriggerY)
                {
                    diving = true;
                    Behavior = EnemyBehavior.Diver;
                    Vector3 targetPos = ManagerRef.Player != null
                        ? ManagerRef.Player.transform.position
                        : pos + Vector3.down * 5f;
                    diveDir = (targetPos - pos).normalized;
                    diveSpeed = spd * 1.4f;
                    if (ManagerRef.Audio != null) ManagerRef.Audio.PlayDiveWarn();
                }
                else if (HasHoldRow && pos.y < HoldY)
                {
                    // Non-diving column members hold on their assigned row until killed.
                    pos.y = HoldY;
                }
                break;

            case EnemyBehavior.Diver:
                diveSpeed = Mathf.Min(7f, diveSpeed + 9f * dt);
                pos += diveDir * (diveSpeed * dt);
                break;

            case EnemyBehavior.Holder:
                if (!holding)
                {
                    pos.y -= spd * dt;
                    if (pos.y <= HoldY)
                    {
                        holding = true;
                        holdTimer = HoldTime;
                        holdBaseX = pos.x;
                        shootTimer = ShootInterval * Random.Range(0.6f, 1.2f);
                    }
                }
                else
                {
                    holdTimer -= dt;
                    pos.x = holdBaseX + Mathf.Sin(age * StrafeFrequency) * StrafeAmplitude;
                    shootTimer -= dt;
                    if (shootTimer <= 0f)
                    {
                        shootTimer = ShootInterval * Random.Range(0.8f, 1.3f);
                        float dropOffset = EnemyCatalog.For(Type).BombDropOffset;
                        ManagerRef.LaunchBombAt(new Vector3(pos.x, pos.y - dropOffset, pos.z), CurrentVelocity);
                    }
                    if (holdTimer <= 0f)
                    {
                        holding = false;
                        Behavior = EnemyBehavior.Descend;
                    }
                }
                break;

            default: // Descend
                pos.y -= spd * dt;
                if (HasHoldRow && pos.y < HoldY) pos.y = HoldY;
                break;
        }

        // Sample actual velocity for bomb inheritance / missile leading.
        if (dt > 0f)
        {
            Vector2 instant = (Vector2)(pos - transform.position) / dt;
            CurrentVelocity = Vector2.Lerp(CurrentVelocity, instant, 0.4f);
        }

        transform.position = pos;

        // Touching the player is lethal (handled centrally: explosion + death).
        ManagerRef.CheckEnemyPlayerCollision(this);
    }

}
