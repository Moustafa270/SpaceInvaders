using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared helpers for building the primitive-placeholder 3D models.
/// All gameplay models are built as children under a "Model" root, so a
/// downloaded mesh can later replace the primitives without touching logic.
/// </summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class MaterialFactory
{
    private static readonly Dictionary<int, Material> Cache = new Dictionary<int, Material>();
    private static Mesh coneMesh;

    public static Material Emissive(Color color, float intensity = 1.4f, float smoothness = 0.35f)
    {
        Color32 c32 = color;
        int key = (c32.r) | (c32.g << 8) | (c32.b << 16) | ((int)(intensity * 20f) << 24);
        if (Cache.TryGetValue(key, out Material existing))
        {
            // Editor may run with domain-reload off: cached materials from a
            // previous Play session are destroyed on exit, so validate with
            // Unity's overloaded null check and rebuild when stale.
            if (existing != null) return existing;
            Cache.Remove(key);
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.name = "Emissive_" + color.ToString();

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.15f);
        if (intensity > 0.01f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * intensity);
        }

        Cache[key] = mat;
        return mat;
    }

    private static readonly Dictionary<string, Material> FresnelCache = new Dictionary<string, Material>();

    /// <summary>
    /// Custom fresnel-rim material (Custom/NeonFresnel): lit diffuse/specular
    /// plus emissive rim that catches the silhouette edges. Falls back to the
    /// standard emissive Lit material if the shader failed to compile.
    /// </summary>
    public static Material Fresnel(Color color, float rimPower = 1.8f, float emissionIntensity = 0.55f, float rimIntensity = 1.2f)
    {
        Shader shader = Shader.Find("Custom/NeonFresnel");
        if (shader == null) return Emissive(color, emissionIntensity + 0.35f);

        string key = color.ToString() + "|" + rimPower + "|" + emissionIntensity + "|" + rimIntensity;
        if (FresnelCache.TryGetValue(key, out Material existing))
        {
            if (existing != null) return existing;
            FresnelCache.Remove(key);
        }

        Material mat = new Material(shader);
        mat.name = "Fresnel_" + color.ToString();
        mat.SetColor("_Color", color);
        Color rim = Color.Lerp(color, new Color(0.7f, 0.95f, 1f), 0.35f);
        mat.SetColor("_RimColor", rim);
        mat.SetFloat("_RimPower", rimPower);
        mat.SetFloat("_RimIntensity", rimIntensity);
        mat.SetFloat("_EmissionIntensity", emissionIntensity);
        mat.SetFloat("_Smoothness", 0.4f);
        mat.SetFloat("_Metallic", 0.15f);
        FresnelCache[key] = mat;
        return mat;
    }

    public static Material Plain(Color color) => Emissive(color, 0.05f, 0.55f);

    private static readonly Dictionary<string, Material> FxCache = new Dictionary<string, Material>();

    /// <summary>Kenney-sprite material for particles: additive (glow) or alpha-blended (smoke) via Custom/FxUnlit.</summary>
    public static Material Fx(Texture2D tex, bool additive, float intensity = 1f, Color? tint = null)
    {
        Color actualTint = tint ?? Color.white;
        string key = (tex != null ? tex.name : "white") + "|" + (additive ? "add" : "alpha") + "|" + intensity.ToString("0.00")
            + "|" + actualTint.ToString();
        if (FxCache.TryGetValue(key, out Material existing))
        {
            if (existing != null) return existing;
            FxCache.Remove(key);
        }
        Shader shader = Shader.Find("Custom/FxUnlit");
        if (shader == null) return Emissive(Color.white, 1.5f);
        Material mat = new Material(shader);
        mat.name = "Fx_" + key;
        if (tex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        // SrcAlpha=5, One=1 (additive) / OneMinusSrcAlpha=10 (alpha blend)
        mat.SetFloat("_SrcBlend", 5f);
        mat.SetFloat("_DstBlend", additive ? 1f : 10f);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color",
            new Color(actualTint.r * intensity, actualTint.g * intensity, actualTint.b * intensity, actualTint.a));
        mat.renderQueue = 3000;
        FxCache[key] = mat;
        return mat;
    }

    /// <summary>Creates a primitive part (no collider — collisions are manual AABB in the XY plane).</summary>
    public static GameObject Part(PrimitiveType type, string partName, Transform parent,
        Vector3 localPosition, Vector3 localScale, Material material, Vector3 euler = default)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = partName;
        Collider col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = localScale;
        Renderer rend = go.GetComponent<Renderer>();
        if (rend != null) rend.sharedMaterial = material;
        return go;
    }

    /// <summary>Cone part (PrimitiveType has no Cone). Apex points +Y, base at -Y.</summary>
    public static GameObject ConePart(string partName, Transform parent,
        Vector3 localPosition, Vector3 localScale, Material material, Vector3 euler = default)
    {
        GameObject go = new GameObject(partName);
        go.AddComponent<MeshFilter>().sharedMesh = GetConeMesh();
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = localScale;
        return go;
    }

    private static Mesh GetConeMesh()
    {
        if (coneMesh != null) return coneMesh;
        const int segments = 16;
        var verts = new List<Vector3> { new Vector3(0f, 0.5f, 0f) };
        var tris = new List<int>();
        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
        }
        int centerIndex = verts.Count;
        verts.Add(new Vector3(0f, -0.5f, 0f));
        for (int i = 0; i < segments; i++)
        {
            int a = 1 + i;
            int b = 1 + (i + 1) % segments;
            tris.Add(0); tris.Add(b); tris.Add(a);
            tris.Add(centerIndex); tris.Add(a); tris.Add(b);
        }
        coneMesh = new Mesh { name = "ProceduralCone" };
        coneMesh.SetVertices(verts);
        coneMesh.SetTriangles(tris, 0);
        coneMesh.RecalculateNormals();
        return coneMesh;
    }

    public static Transform Child(string childName, Transform parent)
    {
        Transform t = parent.Find(childName);
        if (t != null) return t;
        GameObject go = new GameObject(childName);
        go.transform.SetParent(parent, false);
        return go.transform;
    }
}
