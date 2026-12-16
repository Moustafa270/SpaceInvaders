using System;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Minimal list-backed object pool: the first available instance wins,
/// otherwise the factory creates a new one (and the pool stores it).
/// Replaces the repeated "foreach the list, if free use it, else
/// create + Add" pattern that GameManager used for every pool.
/// Factories passed to <see cref="GetOrCreate"/> must NOT add to the
/// pool themselves — the pool adds whatever the factory returns.
/// Items are deactivated when recycled, never destroyed (see the
/// pooling notes in docs/architecture.md).
/// </summary>
/// <typeparam name="T">Pooled component type (all pools hold MonoBehaviours).</typeparam>
public class ObjectPool<T> : IEnumerable<T> where T : UnityEngine.Component
{
    private readonly List<T> items = new List<T>();

    public int Count => items.Count;

    /// <summary>Stores an externally created item (preload loops, overflow paths). Returns it for chaining.</summary>
    public T Add(T item)
    {
        items.Add(item);
        return item;
    }

    /// <summary>First item matching <paramref name="isAvailable"/>, or null if every item is busy.</summary>
    public T FindAvailable(Func<T, bool> isAvailable)
    {
        foreach (T item in items)
            if (isAvailable(item)) return item;
        return null;
    }

    /// <summary>First available item, or a freshly created (and stored) one.</summary>
    public T GetOrCreate(Func<T, bool> isAvailable, Func<T> create)
    {
        T item = FindAvailable(isAvailable);
        if (item != null) return item;
        item = create();
        items.Add(item);
        return item;
    }

    public int CountWhere(Func<T, bool> predicate)
    {
        int count = 0;
        foreach (T item in items)
            if (predicate(item)) count++;
        return count;
    }

    public IEnumerator<T> GetEnumerator() => items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
