using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared "load a prepared ship prefab under Resources/Ships and parent it
/// as the Model child" logic, used by both the player ship
/// (PlayerController) and enemy ships (Invader). Returns null when the
/// prefab is unavailable (missing local-only asset pack) or has no mesh,
/// so callers fall back to their primitive-built models. The prefab's
/// baked orientation is kept (carrier pose etc.); its scale is multiplied
/// by <see cref="ModelScale"/> so prefab ships match the smaller
/// primitive-built models.
/// Pass a <paramref name="cache"/> to Resources.Load each prefab only
/// once per session (Invader does; the player loads a single ship).
/// </summary>
public static class ShipModelBuilder
{
    /// <summary>Uniform shrink applied to every prefab ship (visual only; hitboxes are separate).</summary>
    public const float ModelScale = 0.75f;

    public static Transform TryBuild(string resourcesPath, Transform parent,
        Dictionary<string, GameObject> cache = null)
    {
        GameObject prefab;
        if (cache != null)
        {
            if (!cache.TryGetValue(resourcesPath, out prefab) || prefab == null)
            {
                prefab = Resources.Load<GameObject>(resourcesPath);
                if (prefab == null) return null;
                cache[resourcesPath] = prefab;
            }
        }
        else
        {
            prefab = Resources.Load<GameObject>(resourcesPath);
            if (prefab == null) return null;
        }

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
