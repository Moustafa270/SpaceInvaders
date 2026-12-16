using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Flickering jagged lightning bolt (LineRenderer) between chain-zap anchor
/// points, with a wide faint halo line and random forked branches.
/// Regenerates random midpoint offsets every frame while active so the bolt
/// dances, then fades out after ~0.18s. Rendered just in front of the
/// gameplay plane (z = -0.6) so it always overlays ships.
/// </summary>
public class LightningEffect : MonoBehaviour
{
    private LineRenderer line;
    private LineRenderer halo;
    private LineRenderer[] branches;
    private Vector3[] anchors;
    private float life;
    private readonly List<Vector3> scratch = new List<Vector3>();
    private readonly List<Vector3> branchScratch = new List<Vector3>();

    public void Build()
    {
        if (line != null) return;
        halo = MakeLine(0.22f, 0.12f, new Color(0.5f, 0.8f, 1.6f, 0.3f));
        line = MakeLine(0.09f, 0.04f, new Color(1.4f, 1.7f, 2.4f, 1f));
        branches = new LineRenderer[2];
        for (int i = 0; i < branches.Length; i++)
            branches[i] = MakeLine(0.045f, 0.02f, new Color(1.1f, 1.4f, 2.0f, 0.8f));
        gameObject.SetActive(false);
    }

    private LineRenderer MakeLine(float startWidth, float endWidth, Color color)
    {
        GameObject go = new GameObject("LightningLine");
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.startWidth = startWidth;
        lr.endWidth = endWidth;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader);
        // HDR-ish colour so the bolt blooms under the post-processing volume.
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        lr.material = mat;
        return lr;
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

    private void SetLine(LineRenderer lr, List<Vector3> points)
    {
        if (lr == null) return;
        lr.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++)
            lr.SetPosition(i, points[i]);
    }

    private void Regenerate()
    {
        if (anchors == null || anchors.Length < 2) return;
        scratch.Clear();
        for (int i = 0; i < anchors.Length - 1; i++)
        {
            Vector3 a = anchors[i];
            Vector3 b = anchors[i + 1];
            float dist = (b - a).magnitude;
            int segments = Mathf.Max(2, Mathf.CeilToInt(dist / 0.45f));
            Vector3 dir = dist > 0.001f ? (b - a) / dist : Vector3.up;
            Vector3 perp = new Vector3(-dir.y, dir.x, 0f);
            for (int j = (i == 0 ? 0 : 1); j <= segments; j++)
            {
                float t = (float)j / segments;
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
        SetLine(line, scratch);
        SetLine(halo, scratch);

        // Two short forked branches from random points along the bolt.
        if (branches != null && scratch.Count > 4)
        {
            for (int bi = 0; bi < branches.Length; bi++)
            {
                branchScratch.Clear();
                int startIdx = Random.Range(1, scratch.Count - 1);
                Vector3 start = scratch[startIdx];
                Vector3 next = scratch[Mathf.Min(startIdx + 1, scratch.Count - 1)];
                Vector3 prev = scratch[Mathf.Max(startIdx - 1, 0)];
                Vector3 along = (next - prev).normalized;
                Vector3 perp = new Vector3(-along.y, along.x, 0f);
                if (Random.value < 0.5f) perp = -perp;
                float branchLen = Random.Range(0.7f, 1.6f);
                const int bSeg = 4;
                for (int j = 0; j <= bSeg; j++)
                {
                    float t = (float)j / bSeg;
                    Vector3 p = start + perp * (branchLen * t) + along * (Random.Range(-0.12f, 0.12f) * t);
                    p.z = -0.6f;
                    branchScratch.Add(p);
                }
                SetLine(branches[bi], branchScratch);
            }
        }
    }
}
