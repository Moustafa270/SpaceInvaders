using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hybrid SFX: Kenney Sci-Fi Sounds (CC0, in Resources/Audio/SFX) are loaded
/// automatically when present; any slot left empty falls back to the
/// synthesized procedural clips below. Public slots can also be assigned
/// manually in the inspector to override the pack sounds.
/// </summary>
public class AudioManager : MonoBehaviour
{
    private const string SfxFolder = "Audio/SFX";

    public AudioClip playerShootClip;
    public AudioClip invaderHitClip;
    public AudioClip explosionClip;
    public AudioClip playerDeathClip;
    public AudioClip enemyShootClip;
    public AudioClip shieldClangClip;
    public AudioClip armorCrackClip;

    // Random-variant pools (filled from the pack in LoadPackClips).
    public AudioClip[] playerShootVariants;
    public AudioClip[] machineGunVariants;
    public AudioClip[] neutronShootVariants;
    public AudioClip[] hitVariants;
    public AudioClip[] explosionVariants;
    public AudioClip[] shieldClangVariants;

    private AudioSource[] sources;
    private AudioClip pickupLifeClip;
    private AudioClip pickupWeaponClip;
    private AudioClip zapClip;
    private readonly AudioClip[] marchClips = new AudioClip[4];
    private readonly AudioClip[] ufoBeepClips = new AudioClip[2];
    private AudioClip cowardFleeClip;
    private AudioClip diveWarnClip;
    private AudioClip missileLaunchClip;
    private AudioClip laserLoopClip;
    private AudioSource laserSource;

    private void Awake()
    {
        if (!Application.isPlaying) return;
        sources = new AudioSource[8];
        for (int i = 0; i < sources.Length; i++)
        {
            GameObject go = new GameObject("SfxSource" + i);
            go.transform.SetParent(transform, false);
            sources[i] = go.AddComponent<AudioSource>();
            sources[i].playOnAwake = false;
            sources[i].volume = 0.8f;
        }
        GameObject laserGo = new GameObject("LaserSource");
        laserGo.transform.SetParent(transform, false);
        laserSource = laserGo.AddComponent<AudioSource>();
        laserSource.playOnAwake = false;
        laserSource.loop = true;
        laserSource.volume = 0.45f;
        GenerateClips();
    }

    private void GenerateClips()
    {
        const int rate = 22050;
        LoadPackClips();
        if (playerShootClip == null)
            playerShootClip = Sweep("PlayerShoot", rate, 0.18f, t => Mathf.Lerp(950f, 180f, t), true);
        if (enemyShootClip == null)
            enemyShootClip = Sweep("EnemyShoot", rate, 0.16f, t => Mathf.Lerp(320f, 110f, t), true);
        pickupLifeClip = Sweep("PickupLife", rate, 0.28f, t => Mathf.Lerp(520f, 1150f, t), false);
        pickupWeaponClip = Sweep("PickupWeapon", rate, 0.22f, t => Mathf.Lerp(320f, 980f, t), true);
        zapClip = NoiseBurst("Zap", rate, 0.16f, 0.9f);
        if (invaderHitClip == null)
            invaderHitClip = NoiseBurst("InvaderHit", rate, 0.14f, 0.7f);
        if (explosionClip == null)
            explosionClip = NoiseBurst("Explosion", rate, 0.45f, 1.2f);
        if (playerDeathClip == null)
            playerDeathClip = Sweep("PlayerDeath", rate, 0.7f, t => Mathf.Lerp(620f, 55f, t), true);
        float[] marchFreqs = { 116f, 103f, 92f, 77f };
        for (int i = 0; i < 4; i++)
        {
            float f = marchFreqs[i];
            marchClips[i] = Tone("March" + i, rate, 0.16f, f, 0.9f);
        }
        ufoBeepClips[0] = Tone("UfoLow", rate, 0.10f, 760f, 0.45f);
        ufoBeepClips[1] = Tone("UfoHigh", rate, 0.10f, 1140f, 0.45f);
        if (shieldClangClip == null)
            shieldClangClip = Sweep("ShieldClang", rate, 0.12f, t => Mathf.Lerp(2400f, 1400f, t), true);
        if (armorCrackClip == null)
            armorCrackClip = NoiseBurst("ArmorCrack", rate, 0.09f, 1.6f);
        cowardFleeClip = Sweep("CowardFlee", rate, 0.25f, t => Mathf.Lerp(1400f, 500f, t), false);
        diveWarnClip = Sweep("DiveWarn", rate, 0.18f, t => Mathf.Lerp(600f, 1500f, t), false);
        missileLaunchClip = NoiseBurst("MissileLaunch", rate, 0.3f, 0.5f);
        laserLoopClip = LaserLoop(rate, 1f);
        if (laserSource != null) laserSource.clip = laserLoopClip;
    }

    /// <summary>
    /// Auto-load Kenney Sci-Fi Sounds from Resources/Audio/SFX. Only fills
    /// slots/variant pools that are still empty, so inspector assignments win.
    /// Sounds the pack does not cover (pickups, zap, march, UFO, missile,
    /// coward/dive sweeps, laser loop) keep their synthesized versions.
    /// </summary>
    private void LoadPackClips()
    {
        if (playerShootClip == null) playerShootClip = LoadClip("laserRetro_001");
        if (playerShootVariants == null) playerShootVariants = LoadVariants("laserRetro");
        if (machineGunVariants == null) machineGunVariants = LoadVariants("laserSmall");
        if (neutronShootVariants == null) neutronShootVariants = LoadVariants("laserLarge");
        if (enemyShootClip == null) enemyShootClip = LoadClip("laserLarge_000");
        if (hitVariants == null) hitVariants = LoadVariants("impactMetal");
        if (invaderHitClip == null) invaderHitClip = LoadClip("impactMetal_002");
        if (explosionVariants == null) explosionVariants = LoadVariants("explosionCrunch");
        if (explosionClip == null) explosionClip = LoadClip("explosionCrunch_002");
        if (shieldClangVariants == null) shieldClangVariants = LoadVariants("forceField");
        if (shieldClangClip == null) shieldClangClip = LoadClip("forceField_001");
        if (armorCrackClip == null) armorCrackClip = LoadClip("explosionCrunch_001");
        if (playerDeathClip == null) playerDeathClip = LoadClip("lowFrequency_explosion_000");
    }

    private static AudioClip LoadClip(string clipName)
    {
        return Resources.Load<AudioClip>(SfxFolder + "/" + clipName);
    }

    private static AudioClip[] LoadVariants(string prefix)
    {
        List<AudioClip> matches = new List<AudioClip>();
        foreach (AudioClip clip in Resources.LoadAll<AudioClip>(SfxFolder))
        {
            if (clip != null && clip.name.StartsWith(prefix)) matches.Add(clip);
        }
        matches.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
        return matches.Count > 0 ? matches.ToArray() : null;
    }

    private static AudioClip Pick(AudioClip[] variants, AudioClip fallback)
    {
        if (variants != null && variants.Length > 0)
            return variants[UnityEngine.Random.Range(0, variants.Length)];
        return fallback;
    }

    /// <summary>Seamlessly looping buzz: integer-cycle harmonics over a 1s loop.</summary>
    private static AudioClip LaserLoop(int rate, float duration)
    {
        int count = Mathf.RoundToInt(rate * duration);
        float[] data = new float[count];
        float[] freqs = { 180f, 360f, 540f, 720f, 1080f };
        float[] amps = { 0.32f, 0.2f, 0.13f, 0.08f, 0.04f };
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float v = 0f;
            for (int k = 0; k < freqs.Length; k++)
                v += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * amps[k];
            float tremolo = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 30f * t);
            data[i] = v * tremolo;
        }
        AudioClip clip = AudioClip.Create("LaserLoop", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip Sweep(string name, int rate, float duration, Func<float, float> freqAt, bool square)
    {
        int count = Mathf.RoundToInt(rate * duration);
        float[] data = new float[count];
        float phase = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            phase += freqAt(t) / rate * Mathf.PI * 2f;
            float env = Mathf.Exp(-3.2f * t);
            data[i] = (square ? Mathf.Sign(Mathf.Sin(phase)) : Mathf.Sin(phase)) * 0.28f * env;
        }
        AudioClip clip = AudioClip.Create(name, count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip Tone(string name, int rate, float duration, float freq, float vol)
    {
        int count = Mathf.RoundToInt(rate * duration);
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float env = Mathf.Exp(-10f * t);
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * i / rate) * vol * env;
        }
        AudioClip clip = AudioClip.Create(name, count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip NoiseBurst(string name, int rate, float duration, float decay)
    {
        int count = Mathf.RoundToInt(rate * duration);
        float[] data = new float[count];
        float smoothed = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float noise = UnityEngine.Random.Range(-1f, 1f);
            smoothed = smoothed * 0.72f + noise * 0.28f;
            data[i] = smoothed * 0.9f * Mathf.Exp(-decay * 5f * t);
        }
        AudioClip clip = AudioClip.Create(name, count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void Play(AudioClip clip, float volume = 0.8f, float pitch = 1f)
    {
        if (clip == null || sources == null) return;
        foreach (AudioSource src in sources)
        {
            if (!src.isPlaying)
            {
                src.clip = clip;
                src.volume = volume;
                src.pitch = pitch;
                src.Play();
                return;
            }
        }
        sources[0].clip = clip;
        sources[0].volume = volume;
        sources[0].pitch = pitch;
        sources[0].Play();
    }

    public void PlayPlayerShoot() => Play(Pick(playerShootVariants, playerShootClip), 0.55f, UnityEngine.Random.Range(0.97f, 1.06f));
    public void PlayEnemyShoot() => Play(enemyShootClip, 0.32f, UnityEngine.Random.Range(0.62f, 0.74f));
    public void PlayInvaderHit() => Play(Pick(hitVariants, invaderHitClip), 0.5f, UnityEngine.Random.Range(1.05f, 1.25f));
    public void PlayExplosion() => Play(Pick(explosionVariants, explosionClip), 0.85f, UnityEngine.Random.Range(0.92f, 1.05f));
    public void PlayPlayerDeath()
    {
        Play(playerDeathClip, 0.95f, 0.85f);
        Play(Pick(explosionVariants, explosionClip), 0.6f, 0.65f);
    }
    public void PlayMarchBeat(int index) => Play(marchClips[Mathf.Abs(index) % 4], 0.85f);
    public void PlayUfoBeep(bool high) => Play(ufoBeepClips[high ? 1 : 0], 0.4f);
    public void PlayPickupLife() => Play(pickupLifeClip, 0.85f);
    public void PlayPickupWeapon() => Play(pickupWeaponClip, 0.85f);
    public void PlayPulseShoot() => Play(Pick(machineGunVariants, playerShootClip), 0.42f, UnityEngine.Random.Range(1.15f, 1.3f));
    public void PlayNeutronShoot() => Play(Pick(neutronShootVariants, playerShootClip), 0.5f, UnityEngine.Random.Range(0.95f, 1.08f));
    public void PlayZap() => Play(zapClip, 0.85f, UnityEngine.Random.Range(0.9f, 1.15f));
    public void PlayExtraLife()
    {
        Play(ufoBeepClips[1], 0.7f);
        Play(ufoBeepClips[0], 0.7f, 1.2f);
    }
    public void PlayShieldClang() => Play(Pick(shieldClangVariants, shieldClangClip), 0.5f, UnityEngine.Random.Range(0.95f, 1.08f));
    public void PlayArmorCrack() => Play(Pick(explosionVariants, armorCrackClip), 0.7f, UnityEngine.Random.Range(1.2f, 1.35f));
    public void PlayCowardFlee() => Play(cowardFleeClip, 0.65f);
    public void PlayDiveWarn() => Play(diveWarnClip, 0.5f);
    public void PlayMissileLaunch() => Play(missileLaunchClip, 0.7f, UnityEngine.Random.Range(0.95f, 1.1f));

    public void StartLaser()
    {
        if (laserSource == null || laserSource.clip == null || laserSource.isPlaying) return;
        laserSource.Play();
    }

    public void StopLaser()
    {
        if (laserSource != null && laserSource.isPlaying) laserSource.Stop();
    }
}
