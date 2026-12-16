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
}

/// <summary>
/// A single enemy flying downward. Visual model is primitive-built under a
/// swappable "Model" child. Movement is code-driven per behavior; escaping
/// off the bottom and player collisions are resolved via GameManager/director.
/// </summary>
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
    /// <summary>Carrier only: try the Dropship R35 prefab model before primitive fallback.</summary>
    public bool UseDropshipModel;
    /// <summary>Prepared ship prefab name under Resources/Ships (empty = primitive model).</summary>
    public string ShipPrefabName;
    public bool IsHolding => holding;

    // Session cache so ship prefabs are Resources.Load-ed once, not per spawn
    // (per-spawn loads caused visible hitches in the editor).
    private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();

    public GameManager ManagerRef;
    public EnemyBehavior Behavior = EnemyBehavior.Descend;
    public float MoveSpeed = 1.2f;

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
        Health = 1;
        bool builtFromPrefab = false;
        if (UseDropshipModel)
            builtFromPrefab = TryBuildShipModel("CarrierDropship");
        else if (!string.IsNullOrEmpty(ShipPrefabName))
            builtFromPrefab = TryBuildShipModel("Ships/" + ShipPrefabName);
        if (!builtFromPrefab)
            BuildModel(color);
        if (model != null)
        {
            modelBaseScale = model.localScale;
            modelBaseRotation = model.localRotation;
        }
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
    public bool TakeDamage(Vector3 hitPos, int damage = 1)
    {
        if (!IsAlive) return true;
        Health -= Mathf.Max(1, damage);
        if (ManagerRef != null)
        {
            ManagerRef.SpawnExplosion(hitPos, DisplayColor, Health > 0 ? 0.6f : 1.2f);
            if (ManagerRef.Audio != null) ManagerRef.Audio.PlayInvaderHit();
        }
        if (Health > 0)
        {
            if (model != null) model.localScale = modelBaseScale * 1.07f;
            return false;
        }
        return true;
    }

    /// <summary>Launches this invader as a kamikaze diver toward a snapshot target.</summary>
    public void LaunchDiveAt(Vector3 targetPos)
    {
        diving = true;
        Behavior = EnemyBehavior.Diver;
        diveDir = (targetPos - transform.position).normalized;
        diveSpeed = 4f;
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

        Vector3 pos = transform.position;

        switch (Behavior)
        {
            case EnemyBehavior.Sine:
                pos.y -= MoveSpeed * dt;
                pos.x = BaseX + Mathf.Sin(age * SineFrequency + SinePhase) * SineAmplitude;
                pos.x = Mathf.Clamp(pos.x, -(ManagerRef.HalfWidth - 0.4f), ManagerRef.HalfWidth - 0.4f);
                break;

            case EnemyBehavior.Waypoint:
                if (Waypoints != null && waypointIndex < Waypoints.Length)
                {
                    Vector3 target = Waypoints[waypointIndex];
                    pos = Vector3.MoveTowards(pos, target, MoveSpeed * dt);
                    if ((pos - target).sqrMagnitude < 0.01f) waypointIndex++;
                }
                else
                {
                    pos.y -= MoveSpeed * dt;
                }
                break;

            case EnemyBehavior.DiveColumn:
                pos.y -= MoveSpeed * dt;
                if (WillDive && !diving && pos.y <= DiveTriggerY)
                {
                    diving = true;
                    Behavior = EnemyBehavior.Diver;
                    Vector3 targetPos = ManagerRef.Player != null
                        ? ManagerRef.Player.transform.position
                        : pos + Vector3.down * 5f;
                    diveDir = (targetPos - pos).normalized;
                    diveSpeed = MoveSpeed * 1.4f;
                }
                break;

            case EnemyBehavior.Diver:
                diveSpeed = Mathf.Min(7f, diveSpeed + 9f * dt);
                pos += diveDir * (diveSpeed * dt);
                break;

            case EnemyBehavior.Holder:
                if (!holding)
                {
                    pos.y -= MoveSpeed * dt;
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
                        ManagerRef.LaunchBombAt(new Vector3(pos.x, pos.y - dropOffset, pos.z));
                    }
                    if (holdTimer <= 0f)
                    {
                        holding = false;
                        Behavior = EnemyBehavior.Descend;
                    }
                }
                break;

            default: // Descend
                pos.y -= MoveSpeed * dt;
                break;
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
