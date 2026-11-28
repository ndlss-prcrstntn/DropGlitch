using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Owns audio-band bindings, updates smoothed levels from the spectrum analyzer.
/// </summary>
public class AudioBandRack : MonoBehaviour
{
    [SerializeField] AudioSpectrumAnalyzer analyzer;

    readonly List<AudioBandBinding> _bands = new List<AudioBandBinding>();
    readonly Dictionary<string, float> _driveByEffect = new Dictionary<string, float>();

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
        if (_bands.Count == 0)
            SeedDefaults();
    }

    public void SeedDefaults()
    {
        _bands.Clear();
        AddPreset("Kick", 20f, 90f, "slice");
        AddPreset("Bass", 40f, 180f, "melt");
        AddPreset("Mid", 200f, 1200f, "invert");
        AddPreset("Hi", 4000f, 16000f, "wave");
    }

    public AudioBandBinding AddPreset(string name, float hzLo, float hzHi, string effectId)
    {
        var band = new AudioBandBinding
        {
            name = name,
            startNorm = AudioBandBinding.HzToNorm(hzLo),
            endNorm = AudioBandBinding.HzToNorm(hzHi),
            effectId = effectId,
            color = Palette[_bands.Count % Palette.Length],
            attack = 0.6f,
            decay = 0.4f,
            sens = 1.15f,
            enabled = true
        };
        _bands.Add(band);
        return band;
    }

    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _bands.Count)
            return;
        _bands.RemoveAt(index);
    }

    public float GetDrive(string effectId)
    {
        if (string.IsNullOrEmpty(effectId))
            return 0f;
        return _driveByEffect.TryGetValue(effectId, out float v) ? v : 0f;
    }

    void Update()
    {
        if (analyzer == null)
            analyzer = FindObjectOfType<AudioSpectrumAnalyzer>();
        if (analyzer == null)
            return;

        _driveByEffect.Clear();
        float dt = Time.deltaTime;

        for (int i = 0; i < _bands.Count; i++)
        {
            AudioBandBinding b = _bands[i];
            if (!b.enabled)
            {
                b.level = Mathf.Lerp(b.level, 0f, 1f - Mathf.Exp(-8f * dt));
                continue;
            }

            float raw = analyzer.GetNormalizedRange(b.StartNorm, b.EndNorm) * b.sens;
            b.raw = Mathf.Clamp01(raw);

            // attack/decay: UI 0..1 → rates
            float atkRate = Mathf.Lerp(2f, 28f, b.attack);
            float decRate = Mathf.Lerp(1.2f, 18f, b.decay);
            float rate = b.raw > b.level ? atkRate : decRate;
            b.level = Mathf.Lerp(b.level, b.raw, 1f - Mathf.Exp(-rate * dt));

            if (string.IsNullOrEmpty(b.effectId))
                continue;

            float prev = _driveByEffect.TryGetValue(b.effectId, out float p) ? p : 0f;
            _driveByEffect[b.effectId] = Mathf.Max(prev, b.level);
        }
    }
}
