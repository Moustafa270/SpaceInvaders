using UnityEngine;

/// <summary>Enemy species. Numeric values are kept stable (they used to be raw TypeIndex ints).</summary>
public enum EnemyType
{
    Squid = 0,
    Crab,
    Octopus,
    Carrier,
    Capital
}

/// <summary>Static per-species data: tint, score, model scale and drop rules.</summary>
public readonly struct EnemyTypeDef
{
    public readonly Color Color;
    public readonly int Points;
    public readonly float ModelScale;
    /// <summary>Vertical offset from the hull centre to the bomb hatch.</summary>
    public readonly float BombDropOffset;
    /// <summary>Bosses always drop a pickup when killed.</summary>
    public readonly bool GuaranteedDrop;

    public EnemyTypeDef(Color color, int points, float modelScale, float bombDropOffset, bool guaranteedDrop)
    {
        Color = color;
        Points = points;
        ModelScale = modelScale;
        BombDropOffset = bombDropOffset;
        GuaranteedDrop = guaranteedDrop;
    }
}

/// <summary>
/// Single source of truth for per-enemy-type data, replacing the scattered
/// TypeIndex int comparisons, the TypeColors array and the PointsForType
/// ternary. Adding a species = one enum value + one table row.
/// </summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class EnemyCatalog
{
    private static readonly EnemyTypeDef[] Definitions =
    {
        // Squid (elite) — purple.
        new(new Color(0.72f, 0.22f, 0.95f), 30, 0.69f, 0.55f, false),
        // Crab — cyan blue.
        new(new Color(0.15f, 0.65f, 0.95f), 20, 0.69f, 0.55f, false),
        // Octopus — green.
        new(new Color(0.15f, 0.85f, 0.35f), 10, 0.69f, 0.55f, false),
        // Carrier (fallback model tint) — orange.
        new(new Color(1f, 0.55f, 0.2f), 300, 1.28f, 1.1f, true),
        // Capital ship (fallback model tint) — red.
        new(new Color(1f, 0.35f, 0.3f), 500, 2.4f, 0.55f, true),
    };

    public static EnemyTypeDef For(EnemyType type) => Definitions[(int)type];
}
