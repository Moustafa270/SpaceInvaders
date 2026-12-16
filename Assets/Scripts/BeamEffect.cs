using UnityEngine;

/// <summary>
/// Sustained laser beam: wide faint halo line + bright core line, jittered
/// every frame like LightningEffect but aimed continuously while firing.
/// Forced to z = -0.6 so it overlays ships.
/// </summary>
public class BeamEffect : MonoBehaviour
{
    private LineRenderer halo;
    private LineRenderer core;

    public void Build()
    {
        if (core != null) return;
        halo = MakeLine(0.34f, 0.20f, new Color(0.3f, 1.4f, 1.8f, 0.28f));
        core = MakeLine(0.13f, 0.06f, new Color(1.6f, 2.6f, 3.0f, 1f));
        gameObject.SetActive(false);
    }

    private LineRenderer MakeLine(float startWidth, float endWidth, Color color)
    {
        GameObject go = new GameObject("BeamLine");
        go.transform.SetParent(transform, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.startWidth = startWidth;
        line.endWidth = endWidth;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = 2;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        line.material = mat;
        return line;
    }

    public void SetBeam(Vector3 from, Vector3 to)
    {
        Build();
        Vector3 a = new Vector3(from.x, from.y, -0.6f);
        Vector3 b = new Vector3(to.x, to.y, -0.6f);
        DrawSegment(halo, a, b, 0.10f);
        DrawSegment(core, a, b, 0.05f);
        gameObject.SetActive(true);
    }

    private static void DrawSegment(LineRenderer line, Vector3 a, Vector3 b, float jitter)
    {
        const int segments = 8;
        line.positionCount = segments + 1;
        Vector3 dir = b - a;
        float len = dir.magnitude;
        Vector3 perp = len > 0.001f ? new Vector3(-dir.y / len, dir.x / len, 0f) : Vector3.right;
        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            Vector3 p = Vector3.Lerp(a, b, t);
            if (i > 0 && i < segments)
            {
                float env = Mathf.Sin(Mathf.PI * t);
                p += perp * (Random.Range(-jitter, jitter) * env);
            }
            p.z = -0.6f;
            line.SetPosition(i, p);
        }
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
