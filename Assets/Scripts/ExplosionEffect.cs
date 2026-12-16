using UnityEngine;

/// <summary>
/// Pooled layered explosion: Kenney flash core + sparks + smoke particles,
/// expanding ring, and the original voxel-debris cubes. All particle layers
/// are optional (missing textures fall back gracefully); cubes always play.
/// </summary>
public class ExplosionEffect : MonoBehaviour
{
    private Transform[] shards;
    private Vector3[] velocities;
    private Vector3[] baseScales;
    private float life;
    private float cubeLife;
    private bool playing;
    private bool cubesOn = true;

    private ParticleSystem flashPs;
    private ParticleSystem sparkPs;
    private ParticleSystem smokePs;
    private ParticleSystem ringPs;

    private const float TotalLife = 0.9f;
    private const float CubeLife = 0.55f;

    public void Build()
    {
        if (shards != null) return;
        const int count = 12;
        shards = new Transform[count];
        velocities = new Vector3[count];
        baseScales = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "Shard" + i;
            Collider col = shard.GetComponent<Collider>();
            if (col != null) Destroy(col);
            shard.transform.SetParent(transform, false);
            shards[i] = shard.transform;
        }

        flashPs = MakeLayer("Flash", "fire_01", additive: true, intensity: 2.6f, grow: false);
        sparkPs = MakeLayer("Sparks", "spark_01", additive: true, intensity: 2.2f, grow: false);
        smokePs = MakeLayer("Smoke", "smoke_01", additive: false, intensity: 1f, grow: true);
        ringPs = MakeLayer("Ring", "circle_01", additive: true, intensity: 2f, grow: false);
        ConfigureSizeCurve(ringPs, 0.35f, 2.4f);
        ConfigureSizeCurve(smokePs, 0.5f, 1.7f);
        ConfigureSizeCurve(flashPs, 1.25f, 0.25f);
        ConfigureSizeCurve(sparkPs, 1f, 0.1f);

        gameObject.SetActive(false);
    }

    private ParticleSystem MakeLayer(string name, string textureName, bool additive, float intensity, bool grow)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        FxPuff.Configure(ps, textureName, additive, intensity, grow);
        ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sortingOrder = 15;
        return ps;
    }

    private static void ConfigureSizeCurve(ParticleSystem ps, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        ParticleSystem.MinMaxCurve mm = new ParticleSystem.MinMaxCurve();
        mm.mode = ParticleSystemCurveMode.Curve;
        mm.curve = new AnimationCurve(new Keyframe(0f, from), new Keyframe(1f, to));
        size.size = mm;
    }

    public void Play(Vector3 position, Color color, float scale = 1f)
    {
        Build();
        cubesOn = true;
        foreach (Transform s in shards) s.gameObject.SetActive(true);
        transform.position = position;
        transform.rotation = Quaternion.identity;
        Material mat = MaterialFactory.Emissive(color, 2.2f);
        for (int i = 0; i < shards.Length; i++)
        {
            Transform s = shards[i];
            s.localPosition = Vector3.zero;
            s.localEulerAngles = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), 0f);
            Vector2 dir = Random.insideUnitCircle.normalized;
            float speed = Random.Range(2f, 5f) * scale;
            velocities[i] = new Vector3(dir.x * speed, dir.y * speed, Random.Range(-0.8f, 0.8f));
            float size = Random.Range(0.08f, 0.22f) * scale;
            baseScales[i] = Vector3.one * size;
            s.localScale = baseScales[i];
            Renderer r = s.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        BeginLayers();
        Vector3 front = new Vector3(position.x, position.y, -0.6f);
        EmitLayer(flashPs, front, color, 1, Vector2.zero, 0f, 1.15f * scale, 0.1f, Random.Range(0f, 6.28f));
        int sparkCount = Mathf.RoundToInt(8f * scale);
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            EmitLayer(sparkPs, front, color, 1, dir * Random.Range(2f, 5f) * scale, 0f,
                Random.Range(0.25f, 0.5f) * scale, Random.Range(0.15f, 0.3f), Random.Range(0f, 6.28f));
        }
        Color smokeColor = Color.Lerp(color, new Color(0.45f, 0.45f, 0.48f), 0.65f);
        smokeColor.a = 0.55f;
        for (int i = 0; i < 3; i++)
        {
            Vector2 drift = new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.3f, 0.9f));
            EmitLayer(smokePs, front, smokeColor, 1, drift, 0f,
                Random.Range(0.8f, 1.3f) * scale, Random.Range(0.7f, 0.9f), Random.Range(0f, 6.28f));
        }
        EmitLayer(ringPs, front, color, 1, Vector2.zero, 0f, 1.1f * scale, 0.25f, Random.Range(0f, 6.28f));

        life = TotalLife;
        cubeLife = CubeLife;
        playing = true;
        gameObject.SetActive(true);
    }

    /// <summary>Small spark-only burst for bullet hits (no debris cubes). Non-zero <paramref name="dir"/> biases sparks into a cone around it (impact reflection).</summary>
    public void PlayHitSparks(Vector3 position, Color color, float scale = 1f, Vector2 dir = default)
    {
        Build();
        cubesOn = false;
        foreach (Transform s in shards) s.gameObject.SetActive(false);
        transform.position = position;
        transform.rotation = Quaternion.identity;
        BeginLayers();
        Vector3 front = new Vector3(position.x, position.y, -0.6f);
        EmitLayer(flashPs, front, color, 1, Vector2.zero, 0f, 0.5f * scale, 0.06f, Random.Range(0f, 6.28f));
        for (int i = 0; i < 3; i++)
        {
            Vector2 sparkDir;
            if (dir.sqrMagnitude > 0.001f)
            {
                float ang = Mathf.Atan2(dir.y, dir.x) + Random.Range(-0.65f, 0.65f);
                sparkDir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            }
            else
            {
                sparkDir = Random.insideUnitCircle.normalized;
            }
            EmitLayer(sparkPs, front, color, 1, sparkDir * Random.Range(1.5f, 3.5f), 0f,
                Random.Range(0.2f, 0.4f) * scale, Random.Range(0.1f, 0.2f), Random.Range(0f, 6.28f));
        }
        life = 0.3f;
        cubeLife = 0f;
        playing = true;
        gameObject.SetActive(true);
    }

    private static void EmitLayer(ParticleSystem ps, Vector3 pos, Color color, int count,
        Vector2 velocity, float unused, float size, float lifetime, float rotation)
    {
        if (ps == null) return;
        if (!ps.isPlaying) ps.Play();
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        ep.position = pos;
        ep.startColor = color;
        ep.startSize = size;
        ep.startLifetime = lifetime;
        ep.velocity = velocity;
        ep.rotation = rotation;
        ps.Emit(ep, 1);
    }

    private void Update()
    {
        if (!playing) return;
        life -= Time.deltaTime;
        if (cubesOn && cubeLife > 0f)
        {
            cubeLife -= Time.deltaTime;
            float t = Mathf.Clamp01(cubeLife / CubeLife);
            for (int i = 0; i < shards.Length; i++)
            {
                velocities[i].y -= 5f * Time.deltaTime;
                shards[i].localPosition += velocities[i] * Time.deltaTime;
                shards[i].Rotate(220f * Time.deltaTime, 140f * Time.deltaTime, 0f);
                shards[i].localScale = baseScales[i] * t;
            }
        }
        if (life <= 0f)
        {
            playing = false;
            StopLayers();
            gameObject.SetActive(false);
        }
    }

    private void BeginLayers()
    {
        if (flashPs != null) { flashPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); flashPs.Play(); }
        if (sparkPs != null) { sparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); sparkPs.Play(); }
        if (smokePs != null) { smokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); smokePs.Play(); }
        if (ringPs != null) { ringPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ringPs.Play(); }
    }

    private void StopLayers()
    {
        if (flashPs != null) flashPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (sparkPs != null) sparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (smokePs != null) smokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (ringPs != null) ringPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
