using System;
using UnityEngine;

/// <summary>
/// Procedural retro SFX (synthesized AudioClips — no external files needed).
/// The four public clip slots are optional: assign real sound files in the
/// inspector later and they will replace the synthesized fallbacks.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public AudioClip playerShootClip;
    public AudioClip invaderHitClip;
    public AudioClip explosionClip;
    public AudioClip playerDeathClip;

    private AudioSource[] sources;
    private AudioClip enemyShootClip;
    private AudioClip pickupLifeClip;
    private AudioClip pickupWeaponClip;
    private AudioClip zapClip;
    private readonly AudioClip[] marchClips = new AudioClip[4];
    private readonly AudioClip[] ufoBeepClips = new AudioClip[2];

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
        GenerateClips();
    }

    private void GenerateClips()
    {
        const int rate = 22050;
        if (playerShootClip == null)
            playerShootClip = Sweep("PlayerShoot", rate, 0.18f, t => Mathf.Lerp(950f, 180f, t), true);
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

    public void PlayPlayerShoot() => Play(playerShootClip, 0.75f, UnityEngine.Random.Range(0.97f, 1.05f));
    public void PlayEnemyShoot() => Play(enemyShootClip, 0.35f, UnityEngine.Random.Range(0.95f, 1.1f));
    public void PlayInvaderHit() => Play(invaderHitClip, 0.8f);
    public void PlayExplosion() => Play(explosionClip, 0.9f);
    public void PlayPlayerDeath() => Play(playerDeathClip, 0.9f);
    public void PlayMarchBeat(int index) => Play(marchClips[Mathf.Abs(index) % 4], 0.85f);
    public void PlayUfoBeep(bool high) => Play(ufoBeepClips[high ? 1 : 0], 0.4f);
    public void PlayPickupLife() => Play(pickupLifeClip, 0.85f);
    public void PlayPickupWeapon() => Play(pickupWeaponClip, 0.85f);
    public void PlayPulseShoot() => Play(playerShootClip, 0.5f, 1.35f);
    public void PlayZap() => Play(zapClip, 0.85f, UnityEngine.Random.Range(0.9f, 1.15f));
    public void PlayExtraLife()
    {
        Play(ufoBeepClips[1], 0.7f);
        Play(ufoBeepClips[0], 0.7f, 1.2f);
    }
}
