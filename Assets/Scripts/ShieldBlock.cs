using UnityEngine;

/// <summary>One destructible cell of a shield. Collisions are manual AABB checks.</summary>
public class ShieldBlock : MonoBehaviour
{
    public int ShieldId;
    public int GridX;
    public int GridY;
    public bool IsAlive = true;
    public readonly Vector2 HalfExtents = new Vector2(0.14f, 0.14f);

    public void DestroyBlock()
    {
        if (!IsAlive) return;
        IsAlive = false;
        gameObject.SetActive(false);
    }
}
