using System;
using UnityEngine;

/// <summary>
/// One toggable effect group with intensity + which frequency drives it.
/// bandFocus: 0 = Bass, 1 = LowMid, 2 = HighMid, 3 = Treble (smooth blend).
/// </summary>
[Serializable]
public class GlitchEffectSet
{
    public string id;
    public string title;
    public bool enabled = true;
    [Range(0f, 1.5f)] public float intensity = 1f;
    [Range(0f, 3f)] public float bandFocus = 0f;

    public GlitchEffectSet() { }

    public GlitchEffectSet(string id, string title, float intensity, float bandFocus, bool enabled = true)
    {
        this.id = id;
        this.title = title;
        this.intensity = intensity;
        this.bandFocus = bandFocus;
        this.enabled = enabled;
    }

    public float DriveFromBands(float bass, float lowMid, float highMid, float treble)
    {
        if (!enabled || intensity <= 0.001f)
            return 0f;

        float t = Mathf.Clamp(bandFocus, 0f, 3f);
        int a = Mathf.FloorToInt(t);
        int b = Mathf.Min(3, a + 1);
        float f = t - a;
        float[] bands = { bass, lowMid, highMid, treble };
        return Mathf.Lerp(bands[a], bands[b], f) * intensity;
    }
}
