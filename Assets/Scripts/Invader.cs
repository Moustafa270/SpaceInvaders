using System.Collections.Generic;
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
public class Invader : MonoBehaviour
{
    public int Points;
    public int Column;
    public int Row;
    public int TypeIndex;
    public bool IsAlive = true;
    public Color DisplayColor = Color.green;
    public Vector2 HalfExtents = new Vector2(0.52f, 0.38f);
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

    // Session cache so ship prefabs are Resources.Load-ed once, not per spawn
    // (per-spawn loads caused visible hitches in the editor).
    private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();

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

    public void Initialize(int column, int row, int typeIndex, int points, Color color)
    {
        Column = column;
        Row = row;
        TypeIndex = typeIndex;
        Points = points;
        DisplayColor = color;
        IsAlive = true;
        Behavior = EnemyBehavior.Descend;
        MoveSpeed = 1.2f;
        Waypoints = null;
        waypointIndex = 0;
        WillDive = false;
        diving = false;
        holding = false;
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
            builtFromPrefab = TryBuildShipModel("Ships/" + ShipPrefabName);
        if (!builtFromPrefab)
            BuildModel(color);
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

    private void BuildShieldBubble()
    {
        if (shieldBubble != null || Archetype != EnemyArchetype.Shielded) return;
        Texture2D tex = FxTextures.Get("circle_01");
        if (tex == null) return;
        GameObject go = new GameObject("ShieldBubble");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.35f);
        go.transform.localScale = Vector3.one * 0.5f;
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f), 128f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(0.4f, 0.9f, 1f, 0.4f);
        sr.sortingOrder = 5;
        shieldBubble = go;
        go.SetActive(shieldUp);
    }

    /// <summary>Rolls the model about the screen axis on top of its baked pose (capital-ship crossing).</summary>
    public void RollModel(float zDeg)
    {
        if (model != null)
            model.localRotation = Quaternion.Euler(0f, 0f, zDeg) * modelBaseRotation;
    }

    /// <summary>Loads a prepared ship prefab by Resources path; false if unavailable (missing local-only pack assets).</summary>
    private bool TryBuildShipModel(string resourcesPath)
    {
        if (!PrefabCache.TryGetValue(resourcesPath, out GameObject prefab) || prefab == null)
        {
            prefab = Resources.Load<GameObject>(resourcesPath);
            if (prefab == null) return false;
            PrefabCache[resourcesPath] = prefab;
        }
        GameObject inst = Object.Instantiate(prefab);
        MeshFilter mf = inst.GetComponentInChildren<MeshFilter>(true);
        if (mf == null || mf.sharedMesh == null)
        {
            Destroy(inst);
            return false;
        }
        inst.name = "Model";
        // Keep the prefab's baked local scale/orientation (carrier pose).
        inst.transform.SetParent(transform, false);
        model = inst.transform;
        return true;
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
        Vector3 target = new Vector3(side * (halfW + 1.5f), topY + 2f, transform.position.z);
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

    public void SetAnimationFrame(bool second)
    {
        if (frameA != null) frameA.SetActive(!second);
        if (frameB != null) frameB.SetActive(second);
        if (model != null && frameA != null)
            model.localRotation = Quaternion.Euler(0f, second ? 14f : -14f, 0f);
    }

    private void Update()
    {
        if (!IsAlive) return;
        if (ManagerRef == null) ManagerRef = FindAnyObjectByType<GameManager>();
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
                    float pulse = 0.5f * (1f + Mathf.Sin(age * 5f) * 0.07f);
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
                Vector3 off = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.3f, 0.3f), 0f);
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
                        float dropOffset = TypeIndex == 3 ? 1.1f : 0.55f;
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

    private void BuildModel(Color color)
    {
        if (model != null) return;
        model = MaterialFactory.Child("Model", transform);
        Material body = MaterialFactory.Fresnel(color, emissionIntensity: 0.5f);
        Material dark = MaterialFactory.Plain(Color.Lerp(color, Color.black, 0.45f));
        Material eye = MaterialFactory.Emissive(Color.white, 2.2f);

        MaterialFactory.Part(PrimitiveType.Cube, "Body", model, new Vector3(0f, -0.02f, 0f),
            new Vector3(0.92f, 0.52f, 0.48f), body);
        if (TypeIndex == 0)
        {
            MaterialFactory.Part(PrimitiveType.Sphere, "Head", model, new Vector3(0f, 0.34f, 0f),
                new Vector3(0.58f, 0.48f, 0.46f), body);
            MaterialFactory.Part(PrimitiveType.Cylinder, "AntennaL", model, new Vector3(-0.18f, 0.62f, 0f),
                new Vector3(0.07f, 0.36f, 0.07f), dark, new Vector3(0f, 0f, 24f));
            MaterialFactory.Part(PrimitiveType.Cylinder, "AntennaR", model, new Vector3(0.18f, 0.62f, 0f),
                new Vector3(0.07f, 0.36f, 0.07f), dark, new Vector3(0f, 0f, -24f));
        }
        else if (TypeIndex == 1)
        {
            MaterialFactory.Part(PrimitiveType.Cube, "Head", model, new Vector3(0f, 0.32f, 0f),
                new Vector3(0.78f, 0.30f, 0.42f), body);
            MaterialFactory.Part(PrimitiveType.Sphere, "ClawL", model, new Vector3(-0.52f, 0.16f, -0.05f),
                Vector3.one * 0.26f, dark);
            MaterialFactory.Part(PrimitiveType.Sphere, "ClawR", model, new Vector3(0.52f, 0.16f, -0.05f),
                Vector3.one * 0.26f, dark);
        }
        else
        {
            MaterialFactory.Part(PrimitiveType.Sphere, "Head", model, new Vector3(0f, 0.30f, 0f),
                new Vector3(0.70f, 0.55f, 0.50f), body);
            for (int i = -1; i <= 1; i++)
            {
                MaterialFactory.Part(PrimitiveType.Cylinder, "Tentacle" + i, model,
                    new Vector3(i * 0.26f, -0.38f, 0f), new Vector3(0.10f, 0.34f, 0.10f), dark,
                    new Vector3(0f, 0f, i * 18f));
            }
        }

        MaterialFactory.Part(PrimitiveType.Sphere, "EyeL", model, new Vector3(-0.19f, 0.14f, -0.30f),
            Vector3.one * 0.13f, eye);
        MaterialFactory.Part(PrimitiveType.Sphere, "EyeR", model, new Vector3(0.19f, 0.14f, -0.30f),
            Vector3.one * 0.13f, eye);

        frameA = new GameObject("FrameA");
        frameA.transform.SetParent(model, false);
        frameB = new GameObject("FrameB");
        frameB.transform.SetParent(model, false);
        for (int i = -1; i <= 1; i++)
        {
            MaterialFactory.Part(PrimitiveType.Cube, "LegA" + i, frameA.transform,
                new Vector3(i * 0.30f, -0.36f, 0f), new Vector3(0.13f, 0.34f, 0.30f), dark,
                new Vector3(0f, 0f, i * 16f));
            MaterialFactory.Part(PrimitiveType.Cube, "LegB" + i, frameB.transform,
                new Vector3(i * 0.30f + 0.14f, -0.30f, 0f), new Vector3(0.13f, 0.34f, 0.30f), dark,
                new Vector3(0f, 0f, -16f));
        }
        frameB.SetActive(false);
        model.localScale = Vector3.one * (TypeIndex == 4 ? 3.2f : (TypeIndex == 3 ? 1.7f : 0.92f));
    }
}
