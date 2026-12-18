using UnityEngine;

/// <summary>
/// Instantiates a prepared ship prefab as the owning entity's "Model" child,
/// shared by the player ship (PlayerController) and enemy ships (Invader).
/// Returns null when the prefab is unavailable (missing local-only asset
/// pack) or has no mesh, so callers fall back to their primitive-built
/// models. The prefab's baked orientation is kept (carrier pose etc.); its
/// scale is multiplied by <see cref="ModelScale"/> so prefab ships match the
/// smaller primitive-built models. Loading/caching ships by id lives in
/// <see cref="ShipCatalog"/>.
/// </summary>
public static class ShipModelBuilder
{
    /// <summary>Uniform shrink applied to every prefab ship (visual only; hitboxes are separate).</summary>
    public const float ModelScale = 0.75f;

    public static Transform TryBuild(GameObject prefab, Transform parent)
    {
        if (prefab == null) return null;
        GameObject inst = Object.Instantiate(prefab);
        MeshFilter mf = inst.GetComponentInChildren<MeshFilter>(true);
        if (mf == null || mf.sharedMesh == null)
        {
            Object.Destroy(inst);
            return null;
        }
        inst.name = "Model";
        inst.transform.SetParent(parent, false);
        inst.transform.localScale *= ModelScale;
        return inst.transform;
    }
}
