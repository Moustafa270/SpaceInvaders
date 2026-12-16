using UnityEngine;

/// <summary>Pooled voxel-debris explosion: emissive cubes burst outward, fall and shrink.</summary>
public class ExplosionEffect : MonoBehaviour
{
    private Transform[] shards;
    private Vector3[] velocities;
    private Vector3[] baseScales;
    private float life;
    private float maxLife = 0.55f;
    private bool playing;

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
        gameObject.SetActive(false);
    }

    public void Play(Vector3 position, Color color, float scale = 1f)
    {
        Build();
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
        life = maxLife;
        playing = true;
        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!playing) return;
        life -= Time.deltaTime;
        float t = Mathf.Clamp01(life / maxLife);
        for (int i = 0; i < shards.Length; i++)
        {
            velocities[i].y -= 5f * Time.deltaTime;
            shards[i].localPosition += velocities[i] * Time.deltaTime;
            shards[i].Rotate(220f * Time.deltaTime, 140f * Time.deltaTime, 0f);
            shards[i].localScale = baseScales[i] * t;
        }
        if (life <= 0f)
        {
            playing = false;
            gameObject.SetActive(false);
        }
    }
}
