using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays every sound. Recorded clips live in Resources/Sfx; anything without a recording is synthesised here.
/// To replace a sound, put a clip with the same name in Assets/NightShift/Resources/Sfx.
/// </summary>
public static class Sfx
{
    const int Rate = 22050;
    static Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    // The project enters play mode without a domain reload, so statics must be reset by hand.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { clips = new Dictionary<string, AudioClip>(); }

    public static AudioSource At(string name, Vector3 pos, float volume = 1f, float pitch = 1f, float range = 25f)
    {
        var go = new GameObject("sfx_" + name);
        go.transform.position = pos;
        var s = go.AddComponent<AudioSource>();
        Setup(s, name, volume, 1f, range);
        s.pitch = pitch;
        s.Play();
        UnityEngine.Object.Destroy(go, s.clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        return s;
    }

    public static AudioSource Flat(string name, float volume = 1f, float pitch = 1f)
    {
        var go = new GameObject("sfx_" + name);
        var s = go.AddComponent<AudioSource>();
        Setup(s, name, volume, 0f, 25f);
        s.pitch = pitch;
        s.Play();
        UnityEngine.Object.Destroy(go, s.clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        return s;
    }

    public static AudioSource Loop(string name, Transform parent, float volume, bool spatial, float range = 20f)
    {
        var go = new GameObject("loop_" + name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<AudioSource>();
        Setup(s, name, volume, spatial ? 1f : 0f, range);
        s.loop = true;
        s.Play();
        return s;
    }

    static void Setup(AudioSource s, string name, float volume, float blend, float range)
    {
        s.clip = Get(name);
        s.volume = volume;
        s.spatialBlend = blend;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 1f;
        s.maxDistance = range;
        s.dopplerLevel = 0f;
    }

    static AudioClip Get(string name)
    {
        if (clips.TryGetValue(name, out var c) && c != null) return c;
        c = Resources.Load<AudioClip>("Sfx/" + name);
        if (c == null) c = Synthesise(name);
        clips[name] = c;
        return c;
    }

    static float Sin(float f, float t) { return Mathf.Sin(2f * Mathf.PI * f * t); }
    static float Saw(float f, float t) { return 2f * Mathf.Repeat(f * t, 1f) - 1f; }
    static float Tanh(float x) { return (float)Math.Tanh(x); }

    static AudioClip Synthesise(string name)
    {
        var rng = new System.Random(name.Length * 7919 + name[0]);
        float low = 0f, low2 = 0f, phase = 0f, click = 0f;
        Func<float> noise = () => (float)(rng.NextDouble() * 2 - 1);
        Func<float, float> lp = k => { low += k * (noise() - low); return low; };
        float length;
        Func<float, float> f;

        switch (name)
        {
            case "hum":
                length = 2f;
                f = t => 0.3f * Sin(100, t) + 0.15f * Sin(200, t) + 0.06f * Sin(400, t) + 0.03f * noise();
                break;
            case "beep":
                length = 0.13f;
                f = t => 0.5f * Mathf.Sign(Sin(1040, t)) * Mathf.Clamp01((0.13f - t) * 60f);
                break;
            case "deny":
                length = 0.4f;
                f = t => 0.4f * Mathf.Sign(Sin(150, t)) * Mathf.Clamp01((0.4f - t) * 30f);
                break;
            case "slam":
                length = 1.6f;
                f = t => Tanh(3f * (lp(0.25f) * Mathf.Exp(-5f * t) + 0.9f * Sin(48, t) * Mathf.Exp(-4f * t)
                                    + 0.25f * Sin(410, t) * Mathf.Exp(-7f * t)));
                break;
            case "shutter":
                length = 1f;
                f = t => 0.6f * lp(0.4f) * (0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Sin(8, t)), 6f)) + 0.12f * Sin(90, t);
                break;
            case "scream":
                length = 1.9f;
                f = t =>
                {
                    float pitch = 620f + 260f * Mathf.Sin(t * 5f) + 60f * Mathf.Sin(t * 57f);
                    phase += pitch / Rate;
                    float v = Saw(1f, phase) + 0.8f * Saw(1.06f, phase) + 0.7f * Saw(0.49f, phase) + 1.3f * noise();
                    return 0.85f * Tanh(1.6f * v) * Mathf.Clamp01(t * 40f) * Mathf.Clamp01((1.9f - t) * 2f);
                };
                break;
            case "stinger":
                // Silence, then everything at once: sub drop, metal screech and a choir of wrong notes.
                length = 2.6f;
                f = t =>
                {
                    float env = Mathf.Clamp01(t * 400f) * Mathf.Exp(-1.5f * t);
                    float drop = Sin(38f + 60f * Mathf.Exp(-7f * t), t) * 1.2f;
                    float shriek = 0f;
                    for (int h = 0; h < 5; h++) shriek += Saw(880f * (1f + h * 0.137f) + 40f * Mathf.Sin(t * (31f + h * 7f)), t);
                    return 0.97f * Tanh(1.9f * (drop + 0.4f * shriek + 0.9f * lp(0.6f) * Mathf.Exp(-5f * t))) * env;
                };
                break;
            case "clatter":
                length = 0.6f;
                f = t =>
                {
                    float v = 0f;
                    foreach (float at in new[] { 0f, 0.11f, 0.2f, 0.27f })
                        if (t > at) v += Mathf.Exp(-34f * (t - at)) * (0.5f * Sin(1270f, t) + 0.4f * Sin(2110f, t) + 0.7f * noise()) * (1f - at * 2.4f);
                    return 0.8f * Tanh(v);
                };
                break;
            case "swish":
                length = 0.28f;
                f = t => 0.8f * lp(0.2f + 0.5f * t) * Mathf.Sin(Mathf.PI * t / 0.28f);
                break;
            case "paper":
                length = 0.4f;
                f = t => 0.35f * (noise() - lp(0.3f)) * Mathf.Abs(Mathf.Sin(t * 24f + Mathf.Sin(t * 60f))) * Mathf.Sin(Mathf.PI * t / 0.4f);
                break;
            case "printer":
                // An old needle printer: a harsh buzz for each line, then the paper jumps up one row.
                length = 1.2f;
                f = t =>
                {
                    float line = Mathf.Repeat(t, 0.3f);
                    if (line < 0.21f) return 0.75f * Tanh(1.6f * (0.6f * Saw(174f, t) * Mathf.Abs(Sin(87f, t)) + 0.55f * Sin(1480f, t) * Mathf.Abs(Sin(174f, t)) + 0.5f * noise() * Mathf.Abs(Sin(174f, t))));
                    if (line < 0.225f) return 0f;
                    return 0.5f * (noise() * 0.5f + Sin(420f, t)) * Mathf.Exp(-45f * (line - 0.225f));
                };
                break;
            case "till":
                // The bell, and the drawer running out on its rail.
                length = 1.1f;
                f = t => 0.45f * (Sin(2093f, t) + 0.5f * Sin(4190f, t) + 0.3f * Sin(5580f, t)) * Mathf.Exp(-5f * t)
                         + (t > 0.09f ? 0.8f * Tanh(2f * (lp(0.3f) + 0.5f * Sin(140f, t))) * Mathf.Exp(-13f * (t - 0.09f)) : 0f);
                break;
            case "breath":
                length = 3.2f;
                f = t => (noise() - lp(0.5f)) * 0.28f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 1.96f)), 1.5f) * (0.6f + 0.4f * Saw(27f, t));
                break;
            case "growl":
                length = 2f;
                f = t => 0.7f * Tanh(2f * (Saw(46, t) * 0.6f + lp(0.12f) * 1.5f) * (0.4f + 0.6f * Mathf.Abs(Sin(11.5f, t))));
                break;
            case "step":
                length = 0.16f;
                f = t => 0.9f * lp(0.18f) * Mathf.Exp(-28f * t);
                break;
            case "wetstep":
                length = 0.35f;
                f = t => Tanh(1.5f * (lp(0.3f) * Mathf.Exp(-12f * t) + 0.8f * Sin(62, t) * Mathf.Exp(-18f * t)));
                break;
            case "heart":
                length = 1f;
                f = t =>
                {
                    float a = Mathf.Exp(-22f * t);
                    float b = t > 0.26f ? 0.7f * Mathf.Exp(-24f * (t - 0.26f)) : 0f;
                    return 0.95f * Sin(52, t) * (a + b);
                };
                break;
            case "crack":
                length = 1.5f;
                f = t =>
                {
                    if (rng.NextDouble() < 0.0016) click = 1f;
                    click *= 0.992f;
                    low2 += 0.5f * (noise() * click - low2);
                    return Tanh(3f * low2);
                };
                break;
            case "static":
                length = 1.1f;
                f = t => 0.35f * noise() * (0.5f + 0.5f * Mathf.Sign(Mathf.Sin(t * 31f) + 0.4f)) * Mathf.Clamp01((1.1f - t) * 12f);
                break;
            case "drone":
                length = 8f;
                f = t => 0.3f * Sin(41, t) + 0.25f * Sin(43.5f, t) + 0.12f * Sin(61.5f, t) * (0.5f + 0.5f * Sin(0.25f, t))
                         + 0.05f * Sin(233, t) * Mathf.Max(0, Sin(0.125f, t));
                break;
            case "whisper":
                length = 1.8f;
                f = t =>
                {
                    float n = noise();
                    low += 0.45f * (n - low);
                    low2 += 0.12f * (n - low2);
                    float syllable = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 8.5f + Mathf.Sin(t * 3f))), 2f);
                    return 0.8f * (low - low2) * syllable * Mathf.Sin(Mathf.PI * t / 1.8f);
                };
                break;
            case "click":
                length = 0.05f;
                f = t => 0.7f * noise() * Mathf.Exp(-120f * t);
                break;
            case "splat":
                length = 0.7f;
                f = t => Tanh(2.5f * lp(0.35f * Mathf.Exp(-3f * t) + 0.02f) * Mathf.Exp(-5f * t)
                              * (1f + 0.7f * Mathf.Sin(t * 190f)));
                break;
            case "creak":
                length = 1.1f;
                f = t =>
                {
                    phase += (95f + 70f * Mathf.Sin(t * 4f) + 18f * Mathf.Sin(t * 23f)) / Rate;
                    return 0.3f * Tanh(2f * Saw(1f, phase)) * Mathf.Sin(Mathf.PI * t / 1.1f);
                };
                break;
            case "radio":
                // An original, slightly sour shop jingle.
                length = 8f;
                int[] notes = { 0, 4, 7, 11, 9, 7, 4, 2, 0, 3, 7, 10, 8, 7, 3, 1 };
                f = t =>
                {
                    int i = Mathf.Min(15, (int)(t * 2f));
                    float local = t - i * 0.5f;
                    float hz = 330f * Mathf.Pow(2f, notes[i] / 12f);
                    return (0.3f * Sin(hz, t) + 0.1f * Sin(hz * 2.01f, t)) * Mathf.Exp(-4f * local) + 0.015f * noise();
                };
                break;
            default: // "pickup"
                length = 0.2f;
                f = t => 0.35f * Sin(t < 0.08f ? 520 : 780, t) * Mathf.Exp(-14f * t);
                break;
        }

        int count = (int)(length * Rate);
        var data = new float[count];
        for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
        var clip = AudioClip.Create(name, count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
