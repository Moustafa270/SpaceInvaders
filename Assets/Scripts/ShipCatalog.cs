using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Single place that knows ship prefab ids, their Resources paths and the
/// Mothership hull bounds. Replaces the scattered "Ships/" + name strings:
/// adding or renaming a ship is one constant here. Loads each prefab once per
/// session (the cache is null-validated because the editor runs with domain
/// reload disabled).
/// </summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class ShipCatalog
{
    public const string Sparrow = "Sparrow";
    public const string Kestrel = "Kestrel";
    public const string Azurite = "Azurite";
    public const string Starling = "Starling";
    public const string Hornet = "Hornet";
    public const string Lancer = "Lancer";
    public const string Dustwing = "Dustwing";
    public const string Nightjar = "Nightjar";
    public const string Bulwark = "Bulwark";
    public const string Sentry = "Sentry";
    public const string Ironhold = "Ironhold";
    public const string Meridian = "Meridian";
    public const string Sovereign = "Sovereign";

    /// <summary>Jackpot capital hulls used for the Mothership crosser (random pick per appearance).</summary>
    public static readonly string[] Motherships = { Meridian, Sovereign };

    private const string Folder = "Ships/";
    private static readonly Dictionary<string, GameObject> Cache = new();

    public static GameObject Load(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (Cache.TryGetValue(id, out GameObject prefab))
        {
            if (prefab != null) return prefab;
            Cache.Remove(id);
        }
        prefab = Resources.Load<GameObject>(Folder + id);
        if (prefab != null) Cache[id] = prefab;
        return prefab;
    }

    public static string RandomMothership() => Motherships[Random.Range(0, Motherships.Length)];

    /// <summary>Measured post-roll bounds of the Mothership hulls (Meridian 5.00 x 1.77, Sovereign 5.00 x 1.98, slight pad).</summary>
    public static Vector2 MothershipHalfExtents(string id) =>
        id == Sovereign ? new Vector2(2.5f, 1.0f) : new Vector2(2.5f, 0.9f);
}
