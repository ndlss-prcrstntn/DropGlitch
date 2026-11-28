using System;
using UnityEngine;

/// <summary>
/// One selectable frequency region on the spectrum, with envelope + effect binding.
/// startNorm/endNorm are 0..1 across the log spectrum (≈20Hz..20kHz).
/// </summary>
[Serializable]
public class AudioBandBinding
{
    public string name = "Band";
    public Color color = new Color(0.55f, 0.35f, 1f, 0.45f);
    public float startNorm = 0f;
    public float endNorm = 0.15f;
    [Range(0.05f, 1f)] public float attack = 0.55f;
    [Range(0.05f, 1f)] public float decay = 0.45f;
    [Range(0.2f, 3f)] public float sens = 1.1f;
    public string effectId = "melt";
    public bool enabled = true;

    [NonSerialized] public float level;
    [NonSerialized] public float raw;

    public float StartNorm
    {
        get => Mathf.Clamp01(Mathf.Min(startNorm, endNorm));
        set => startNorm = Mathf.Clamp01(value);
    }

    public float EndNorm
    {
        get => Mathf.Clamp01(Mathf.Max(startNorm, endNorm));
        set => endNorm = Mathf.Clamp01(value);
    }

    public static float NormToHz(float t)
    {
        t = Mathf.Clamp01(t);
        // 20 Hz .. 20 kHz log
        return 20f * Mathf.Pow(1000f, t);
    }

    public static float HzToNorm(float hz)
    {
        hz = Mathf.Clamp(hz, 20f, 20000f);
        return Mathf.Log(hz / 20f, 1000f);
    }

    public static string FormatHz(float hz)
    {
        if (hz >= 1000f)
            return (hz / 1000f).ToString("0.#") + "k";
        return Mathf.RoundToInt(hz) + "Hz";
    }

    public string RangeLabel =>
        $"{FormatHz(NormToHz(StartNorm))} – {FormatHz(NormToHz(EndNorm))}";
}
