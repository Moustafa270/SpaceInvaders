using UnityEngine;

/// <summary>Partial of Projectile (emitters). See Projectile.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class Projectile
{
    /// <summary>Continuous world-space emitter child (missile exhaust / egg smoke). Cone emitters are rotated to point along local -Y (backward).</summary>
    private ParticleSystem BuildEmitter(Transform parent, Vector3 localPos, string textureName, bool additive,
        float intensity, Color tint, float rate, float lifetime, float size,
        float speedMin, float speedMax, bool cone, float coneAngle, bool grow)
    {
        GameObject go = new GameObject("Emitter");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        if (cone) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.material = MaterialFactory.Fx(FxTextures.Get(textureName), additive, intensity, tint);
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.sortingOrder = 18;

        ParticleSystem.MainModule main = ps.main;
        main.duration = 2f;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime * 1.25f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.25f);
        main.startColor = tint;
        main.gravityModifier = 0f;
        main.maxParticles = 48;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = rate;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        if (cone)
        {
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.07f;
            shape.angle = coneAngle;
        }
        else
        {
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;
        }

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = grad;

        ParticleSystem.SizeOverLifetimeModule sizeMod = ps.sizeOverLifetime;
        sizeMod.enabled = true;
        AnimationCurve curve = grow
            ? AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f)
            : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f));
        ParticleSystem.MinMaxCurve mm = new ParticleSystem.MinMaxCurve();
        mm.mode = ParticleSystemCurveMode.Curve;
        mm.curve = curve;
        sizeMod.size = mm;

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    private void RestartAttachedEmitters()
    {
        if (Style == ProjectileStyle.Missile)
        {
            RestartEmitter(missileExhaust);
            RestartEmitter(missileSmoke);
        }
        else if (Style == ProjectileStyle.EggBomb)
        {
            RestartEmitter(eggSmoke);
        }
    }

    private static void RestartEmitter(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.Play();
    }

    private void StopAttachedEmitters()
    {
        if (missileExhaust != null) missileExhaust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (missileSmoke != null) missileSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (eggSmoke != null) eggSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
