using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Flickering jagged lightning bolt (LineRenderer) between chain-zap anchor
/// points. Regenerates random midpoint offsets every frame while active so
/// the bolt dances, then fades out after ~0.18s. Rendered just in front of
/// the gameplay plane (z = -0.6) so it always overlays the ships.
/// </summary>
public class LightningEffect : MonoBehaviour
{
    private LineRenderer line;
    private Vector3[] anchors;
    private float life;
    private readonly List<Vector3> scratch = new List<Vector3>();

    public void Build()
    {
        if (line != null) return;
        line = gameObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.startWidth = 0.09f;
        line.endWidth = 0.04f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader);
        // HDR-ish colour so the bolt blooms under the post-processing volume.
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1.4f, 1.7f, 2.4f, 1f));
        else if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(1.4f, 1.7f, 2.4f, 1f));
        line.material = mat;
        gameObject.SetActive(false);
    }

    public void Strike(List<Vector3> points)
    {
        if (line == null) Build();
        if (points == null || points.Count < 2) return;
        anchors = points.ToArray();
        life = 0.18f;
        gameObject.SetActive(true);
        Regenerate();
    }

    private void Update()
    {
        if (life <= 0f) return;
        life -= Time.deltaTime;
        if (life <= 0f)
        {
            gameObject.SetActive(false);
            return;
        }
        Regenerate();
    }

    private void Regenerate()
    {
        if (anchors == null || anchors.Length < 2) return;
        scratch.Clear();
        for (int i = 0; i < anchors.Length - 1; i++)
        {
            Vector3 a = anchors[i];
            Vector3 b = anchors[i + 1];
            Vector3 delta = b - a;
            float dist = delta.magnitude;
            int segments = Mathf.Max(2, Mathf.CeilToInt(dist / 0.45f));
            Vector3 dir = dist > 0.001f ? delta / dist : Vector3.up;
            Vector3 perp = new Vector3(-dir.y, dir.x, 0f);
            for (int j = (i == 0 ? 0 : 1); j <= segments; j++)
            {
                float t = j / (float)segments;
                Vector3 p = Vector3.Lerp(a, b, t);
                if (j > 0 && j < segments)
                {
                    float envelope = Mathf.Sin(Mathf.PI * t);
                    p += perp * (Random.Range(-0.16f, 0.16f) * envelope);
                }
                p.z = -0.6f;
                scratch.Add(p);
            }
        }
        line.positionCount = scratch.Count;
        for (int i = 0; i < scratch.Count; i++)
            line.SetPosition(i, scratch[i]);
    }
}
