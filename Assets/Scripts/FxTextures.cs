using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Loader/cache for the prepared Kenney particle sprites under Resources/FX.
/// Mirrors MaterialFactory's domain-reload-off safety: cached textures are
/// Unity-null-validated and evicted when stale. Missing textures fall back to
/// a generated white texture so colour-only effects still render.
/// </summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class FxTextures
{
    private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
    private static bool loaded;
    private static Texture2D whiteFallback;

    public static void Preload()
    {
        if (loaded) return;
        loaded = true;
        Cache.Clear();
        Texture2D[] all = Resources.LoadAll<Texture2D>("FX");
        if (all == null) return;
        foreach (Texture2D tex in all)
        {
            if (tex != null) Cache[tex.name] = tex;
        }
    }

    public static Texture2D Get(string name)
    {
        if (!loaded) Preload();
        if (name != null && Cache.TryGetValue(name, out Texture2D tex))
        {
            if (tex != null) return tex;
            Cache.Remove(name);
        }
        if (whiteFallback == null)
        {
            whiteFallback = new Texture2D(2, 2);
            whiteFallback.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            whiteFallback.Apply();
            whiteFallback.name = "FxWhiteFallback";
        }
        return whiteFallback;
    }

    public static Texture2D GetRandom(params string[] names)
    {
        if (names == null || names.Length == 0) return Get(null);
        return Get(names[Random.Range(0, names.Length)]);
    }
}
