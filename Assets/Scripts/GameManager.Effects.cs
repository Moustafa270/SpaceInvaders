using System.Collections.Generic;
using UnityEngine;

/// <summary>Partial of GameManager (effects). See GameManager.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class GameManager
{
    public void SpawnExplosion(Vector3 position, Color color, float scale = 1f)
    {
        explosionPool.GetOrCreate(fx => !fx.gameObject.activeSelf, CreateExplosion)
            .Play(position, color, scale);
    }

    private ExplosionEffect CreateExplosion()
    {
        GameObject go = new GameObject("Explosion");
        go.transform.SetParent(poolRoot, false);
        ExplosionEffect fx = go.AddComponent<ExplosionEffect>();
        fx.Build();
        return fx;
    }

    /// <summary>Small spark-only burst (bullet hits, shield clangs) without debris cubes. Non-zero dir biases sparks into a cone.</summary>
    public void SpawnHitSparks(Vector3 position, Color color, float scale = 1f, Vector2 dir = default)
    {
        explosionPool.GetOrCreate(fx => !fx.gameObject.activeSelf, CreateExplosion)
            .PlayHitSparks(position, color, scale, dir);
    }

    private FxPuff CreateMuzzlePuff(int index)
    {
        string[] tex = { "muzzle_01", "muzzle_02", "muzzle_03" };
        GameObject go = new GameObject("MuzzleFlash");
        go.transform.SetParent(poolRoot, false);
        FxPuff puff = go.AddComponent<FxPuff>();
        puff.Build(tex[index % tex.Length], additive: true, intensity: 2.4f);
        return puff;
    }

    public void SpawnMuzzleFlash(Vector3 position, Color color, Vector2 dir = default)
    {
        Vector2 d = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.up;
        float rot = Mathf.Atan2(d.y, d.x) - Mathf.PI * 0.5f + Random.Range(-0.3f, 0.3f);
        Vector3 p = new Vector3(position.x, position.y, -0.6f);
        FxPuff puff = muzzlePool.FindAvailable(q => q.IsFree);
        if (puff != null)
        {
            puff.Play(p, color, rot, Random.Range(0.65f, 1.0f), 0.07f);
            return;
        }
        muzzlePool.Add(CreateMuzzlePuff(muzzlePool.Count)).Play(p, color, rot, 0.8f, 0.07f);
    }

    private FxPuff CreateMuzzleSmokePuff(int index)
    {
        string[] tex = { "smoke_01", "smoke_03", "smoke_05", "smoke_07" };
        GameObject go = new GameObject("MuzzleSmoke");
        go.transform.SetParent(poolRoot, false);
        FxPuff puff = go.AddComponent<FxPuff>();
        puff.Build(tex[index % tex.Length], additive: false, intensity: 1f, grow: true);
        return puff;
    }

    /// <summary>Short drifting smoke puff ejected from the muzzle along the firing direction.</summary>
    public void SpawnMuzzleSmoke(Vector3 position, Vector2 dir)
    {
        Vector2 d = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.up;
        Vector2 perp = new Vector2(-d.y, d.x);
        Vector2 vel = d * 1.3f + Vector2.up * 0.3f + perp * Random.Range(-0.25f, 0.25f);
        Color tint = new Color(0.62f, 0.62f, 0.65f, 0.5f);
        Vector3 p = new Vector3(position.x, position.y, -0.6f);
        FxPuff puff = muzzleSmokePool.FindAvailable(q => q.IsFree);
        if (puff != null)
        {
            puff.Play(p, tint, Random.Range(0f, 6.283f), Random.Range(0.45f, 0.65f), 0.55f, vel);
            return;
        }
        muzzleSmokePool.Add(CreateMuzzleSmokePuff(muzzleSmokePool.Count)).Play(
            p, tint, Random.Range(0f, 6.283f), 0.55f, 0.55f, vel);
    }

    private FxPuff CreateTrailPuff(int index)
    {
        string[] tex = { "trace_01", "trace_02", "trace_03", "flame_01" };
        GameObject go = new GameObject("TrailPuff");
        go.transform.SetParent(poolRoot, false);
        FxPuff puff = go.AddComponent<FxPuff>();
        puff.Build(tex[index % tex.Length], additive: true, intensity: 1.6f, grow: true);
        return puff;
    }

    /// <summary>One pooled trail ghost with its own drift velocity (distance-spaced by the caller).</summary>
    public void SpawnTrailPuff(Vector3 position, Color tint, float rotationRad, float size, float life, Vector2 velocity)
    {
        Vector3 p = new Vector3(position.x, position.y, -0.6f);
        trailPool.GetOrCreate(q => q.IsFree, () => CreateTrailPuff(trailPool.Count))
            .Play(p, tint, rotationRad, size, life, velocity);
    }

    private FloatingText CreateFloatingText()
    {
        GameObject go = new GameObject("FloatingScore");
        // UI popups must live on the HUD canvas (screen-space overlay).
        go.transform.SetParent(Hud != null ? Hud.transform : poolRoot, false);
        FloatingText ft = go.AddComponent<FloatingText>();
        ft.Build();
        return ft;
    }

    public void SpawnFloatingScore(Vector3 position, int points, Color color)
    {
        string content = "+" + points;
        Color display = Color.Lerp(color, Color.white, 0.35f);
        floatingPool.GetOrCreate(ft => ft.IsFree, CreateFloatingText)
            .Play(position, content, display);
    }
}
