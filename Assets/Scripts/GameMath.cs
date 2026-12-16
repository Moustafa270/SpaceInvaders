using UnityEngine;

/// <summary>
/// Small shared 2D helpers for the XY gameplay plane, extracted from
/// GameManager (AABB test) and PlayerController (weapon spread rotation)
/// so each formula exists exactly once.
/// </summary>
public static class GameMath
{
    /// <summary>Axis-aligned box overlap test on the XY plane (the game's only collision test — there are no physics bodies).</summary>
    public static bool Overlaps(Vector3 aPos, Vector2 aHalf, Vector3 bPos, Vector2 bHalf)
    {
        return Mathf.Abs(aPos.x - bPos.x) <= aHalf.x + bHalf.x &&
               Mathf.Abs(aPos.y - bPos.y) <= aHalf.y + bHalf.y;
    }

    /// <summary>Rotates a 2D vector by <paramref name="deg"/> degrees (counter-clockwise).</summary>
    public static Vector2 RotateDeg(Vector2 v, float deg)
    {
        float rad = deg * Mathf.Deg2Rad;
        float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}
