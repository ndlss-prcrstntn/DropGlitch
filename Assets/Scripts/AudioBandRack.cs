using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Owns audio-band bindings, updates smoothed levels from the spectrum analyzer.
/// </summary>
public class AudioBandRack : MonoBehaviour
{
    [SerializeField] AudioSpectrumAnalyzer analyzer;

    readonly List<AudioBandBinding> _bands = new List<AudioBandBinding>();
    readonly Dictionary<int, float> _driveByLayer = new Dictionary<int, float>();
    readonly Dictionary<int, float> _holdByLayer = new Dictionary<int, float>();

    static readonly Color[] Palette =
    {
        new Color(0.55f, 0.32f, 1.00f, 0.42f), // purple
        new Color(0.15f, 0.78f, 0.72f, 0.42f), // teal
        new Color(0.95f, 0.78f, 0.20f, 0.42f), // gold
        new Color(0.95f, 0.25f, 0.70f, 0.42f), // magenta
        new Color(0.35f, 0.70f, 1.00f, 0.42f), // blue
        new Color(0.95f, 0.45f, 0.20f, 0.42f), // orange
    };

    public IReadOnlyList<AudioBandBinding> Bands => _bands;

    public void Bind(AudioSpectrumAnalyzer source)
    {
        analyzer = source;
    }

    public AudioBandBinding AddPreset(string name, float hzLo, float hzHi, string effectId, int layerId = 0)
    {
        var band = new AudioBandBinding
        {
            name = name,
            startNorm = AudioBandBinding.HzToNorm(hzLo),
            endNorm = AudioBandBinding.HzToNorm(hzHi),
            effectId = effectId,
            layerId = layerId,
            color = Palette[_bands.Count % Palette.Length],
            attack = 0.6f,
            decay = 0.4f,
            sens = 1.15f,
            gate = 0.12f,
            hold = 0f,
            enabled = true
        };
        _bands.Add(band);
        return band;
    }

    public AudioBandBinding[] ExportBands()
    {
        return _bands.ToArray();
    }

    public void AddBand(AudioBandBinding band)
    {
        if (band == null)
            return;
        if (band.color.a < 0.05f)
            band.color = Palette[_bands.Count % Palette.Length];
        _bands.Add(band);
    }

    public void ImportBands(AudioBandBinding[] bands)
    {
        _bands.Clear();
        if (bands == null)
            return;

        for (int i = 0; i < bands.Length; i++)
        {
            AudioBandBinding band = bands[i];
            if (band == null)
                continue;
            if (band.color.a < 0.05f)
                band.color = Palette[_bands.Count % Palette.Length];
            _bands.Add(band);
        }
    }

    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _bands.Count)
            return;
        _bands.RemoveAt(index);
    }

    public bool IsLayerBound(int layerId)
    {
        if (layerId <= 0)
            return false;

        for (int i = 0; i < _bands.Count; i++)
        {
            AudioBandBinding b = _bands[i];
            if (b.enabled && b.Drives(layerId))
                return true;
        }

        return false;
    }

    public float GetLayerDrive(int layerId)
    {
        if (layerId <= 0)
            return 0f;
        return _driveByLayer.TryGetValue(layerId, out float v) ? v : 0f;
    }

    public float GetLayerHold(int layerId)
    {
        if (layerId <= 0)
            return 0f;
        return _holdByLayer.TryGetValue(layerId, out float v) ? v : 0f;
    }

    void Update()
    {
        if (analyzer == null)
            analyzer = FindObjectOfType<AudioSpectrumAnalyzer>();
        if (analyzer == null)
            return;

        _driveByLayer.Clear();
        _holdByLayer.Clear();
        float dt = Time.deltaTime;

        for (int i = 0; i < _bands.Count; i++)
        {
            AudioBandBinding b = _bands[i];
            if (!b.enabled)
            {
                b.level = Mathf.Lerp(b.level, 0f, 1f - Mathf.Exp(-8f * dt));
                continue;
            }

            float sensed = Mathf.Clamp01(analyzer.GetNormalizedRange(b.StartNorm, b.EndNorm) * b.sens);
            float gate = Mathf.Clamp(b.gate, 0f, 0.95f);
            float gated = sensed <= gate ? 0f : Mathf.InverseLerp(gate, 1f, sensed);
            b.raw = gated;

            float atkRate = Mathf.Lerp(4f, 36f, b.attack);
            float decRate = Mathf.Lerp(0.22f, 34f, b.decay);
            float rate = b.raw > b.level ? atkRate : decRate;
            b.level = Mathf.Lerp(b.level, b.raw, 1f - Mathf.Exp(-rate * dt));

            NoteLayer(b.layerId, b);
            if (b.share == null)
                continue;
            for (int s = 0; s < b.share.Length; s++)
                NoteLayer(b.share[s], b);
        }
    }

    void NoteLayer(int layerId, AudioBandBinding band)
    {
        if (layerId <= 0 || band == null)
            return;
        float prev = _driveByLayer.TryGetValue(layerId, out float p) ? p : 0f;
        if (band.level < prev)
            return;
        _driveByLayer[layerId] = band.level;
        _holdByLayer[layerId] = Mathf.Clamp01(band.hold);
    }
}
