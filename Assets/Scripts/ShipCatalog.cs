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

    /// <summary>
    /// Single knob for mothership-class boss size, linked to both the visual
    /// transform scale (EnemyWaveDirector applies it to the boss GameObject) and
    /// every boss hitbox below, so the visible hull and hitbox always agree.
    /// Change boss size by editing only this value.
    /// </summary>
    public const float BossScale = 2.7f;

    // Measured VISUAL half-extents at scale 1 (post-roll for the capitals), i.e.
    // rendered bounds including ShipModelBuilder's 0.75 shrink:
    // Meridian 3.75 x 1.33, Sovereign 3.75 x 1.48, Ironhold 1.14 x 2.81.
    private static readonly Vector2 MeridianBaseHalfExtents = new(1.875f, 0.665f);
    private static readonly Vector2 SovereignBaseHalfExtents = new(1.875f, 0.74f);
    private static readonly Vector2 CarrierBaseHalfExtents = new(0.57f, 1.405f);

    /// <summary>Capital mothership hitbox: measured visual half-extents x <see cref="BossScale"/>.</summary>
    public static Vector2 MothershipHalfExtents(string id) =>
        (id == Sovereign ? SovereignBaseHalfExtents : MeridianBaseHalfExtents) * BossScale;

    /// <summary>Carrier hitbox: measured visual half-extents x <see cref="BossScale"/>.</summary>
    public static Vector2 CarrierHalfExtents => CarrierBaseHalfExtents * BossScale;
}
