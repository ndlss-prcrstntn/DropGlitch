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
    [Range(0f, 1f)] public float decay = 0.45f;
    [Range(0.2f, 3f)] public float sens = 1.1f;
    [Range(0f, 0.9f)] public float gate = 0.12f;
    [Range(0f, 1f)] public float hold = 0f;
    public string effectId = "melt";
    public int layerId;
    // Other layers that listen to this same range. The envelope is shared. Each layer keeps its own strength.
    public int[] share;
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

    public bool Drives(int id)
    {
        if (id <= 0)
            return false;
        if (layerId == id)
            return true;
        if (share == null)
            return false;
        for (int i = 0; i < share.Length; i++)
            if (share[i] == id)
                return true;
        return false;
    }

    public int ListenerCount
    {
        get
        {
            int count = layerId > 0 ? 1 : 0;
            if (share == null)
                return count;
            for (int i = 0; i < share.Length; i++)
                if (share[i] > 0 && share[i] != layerId)
                    count++;
            return count;
        }
    }

    public bool AddListener(int id)
    {
        if (id <= 0 || Drives(id))
            return false;
        if (layerId <= 0)
        {
            layerId = id;
            return true;
        }
        int n = share == null ? 0 : share.Length;
        var next = new int[n + 1];
        for (int i = 0; i < n; i++)
            next[i] = share[i];
        next[n] = id;
        share = next;
        return true;
    }

    // True when nothing is left listening.
    public bool RemoveListener(int id)
    {
        if (id <= 0 || !Drives(id))
            return layerId <= 0 && (share == null || share.Length == 0);
        if (share != null)
        {
            int write = 0;
            for (int i = 0; i < share.Length; i++)
                if (share[i] != id && share[i] > 0 && share[i] != layerId)
                    share[write++] = share[i];
            if (write == 0)
                share = null;
            else if (write != share.Length)
            {
                var trimmed = new int[write];
                for (int i = 0; i < write; i++)
                    trimmed[i] = share[i];
                share = trimmed;
            }
        }
        if (layerId == id)
        {
            layerId = 0;
            if (share != null && share.Length > 0)
            {
                layerId = share[0];
                if (share.Length == 1)
                    share = null;
                else
                {
                    var rest = new int[share.Length - 1];
                    for (int i = 1; i < share.Length; i++)
                        rest[i - 1] = share[i];
                    share = rest;
                }
            }
        }
        return layerId <= 0;
    }
}
