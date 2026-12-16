using UnityEngine;

/// <summary>
/// Pooled one-shot particle emitter for muzzle flashes and projectile trail
/// puffs. One texture/blend per instance (fixed at Build); tint, size,
/// rotation and lifetime are set per Play via EmitParams.
/// </summary>
public class FxPuff : MonoBehaviour
{
    private ParticleSystem ps;
    private float life;
    private bool playing;

    public bool IsFree => !playing;

    public void Build(string textureName, bool additive, float intensity = 2f, bool grow = false)
    {
        if (ps != null) return;
        GameObject texGo = new GameObject("Particles");
        texGo.transform.SetParent(transform, false);
        ps = texGo.AddComponent<ParticleSystem>();
        Configure(ps, textureName, additive, intensity, grow);
        gameObject.SetActive(false);
    }

    public static void Configure(ParticleSystem system, string textureName, bool additive,
        float intensity, bool grow)
    {
        // New ParticleSystems auto-play; stop before touching MainModule.
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystemRenderer rend = system.GetComponent<ParticleSystemRenderer>();
        rend.material = MaterialFactory.Fx(FxTextures.Get(textureName), additive, intensity);
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.sortingOrder = 20;

        ParticleSystem.MainModule main = system.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 1f;
        main.startSpeed = 0f;
        main.startSize = 1f;
        main.gravityModifier = 0f;
        main.maxParticles = 8;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        // Fade out over lifetime (alpha channel of the emitted colour).
        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = grad;

        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve curve = grow
            ? AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f)
            : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f));
        ParticleSystem.MinMaxCurve mm = new ParticleSystem.MinMaxCurve();
        mm.mode = ParticleSystemCurveMode.Curve;
        mm.curve = curve;
        size.size = mm;
    }

    public void Play(Vector3 position, Color color, float rotationZ, float size, float lifetime, Vector2 velocity = default)
    {
        if (ps == null) return;
        transform.position = position;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.Play();
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        ep.position = position;
        ep.startColor = color;
        ep.startSize = size;
        ep.startLifetime = lifetime;
        ep.rotation = rotationZ;
        ep.velocity = velocity;
        ps.Emit(ep, 1);
        life = lifetime;
        playing = true;
        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!playing) return;
        life -= Time.deltaTime;
        if (life <= 0f && !ps.IsAlive(true))
        {
            playing = false;
            gameObject.SetActive(false);
        }
    }
}
