using UnityEngine;

/// <summary>
/// Spectrum bars from external audio tap (preferred on macOS) or Microphone clip.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AudioSpectrumAnalyzer : MonoBehaviour
{
    public enum Band
    {
        Bass = 0,
        LowMid = 1,
        HighMid = 2,
        Treble = 3
    }

    public enum AnalysisMode
    {
        UnitySpectrum,
        MicrophoneClip,
        ExternalTap
    }

    [SerializeField] int fftSize = 1024;
    [SerializeField] FFTWindow fftWindow = FFTWindow.BlackmanHarris;
    [SerializeField] int barCount = 64;
    [SerializeField] float outputGain = 8f;
    [SerializeField] float micGain = 50f;
    [SerializeField] float externalGain = 1.6f;
    [SerializeField] float smoothing = 16f;

    AnalysisMode _mode = AnalysisMode.ExternalTap;
    string _micDevice;

    AudioSource _source;
    SystemAudioCapture _capture;
    ExternalLevelsReader _external;
    float[] _spectrum;
    float[] _bars;
    float[] _bands = new float[4];
    float[] _pcmSnapshot;
    float[] _fftWorkspace;
    float[] _getDataBuffer;

    int _lastMicPos = -1;
    float _inputRms;
    float _logTimer;

    public int BarCount => barCount;
    public float[] Bars => _bars;
    public float[] Bands => _bands;
    public float InputRms => _inputRms;
    public AnalysisMode Mode => _mode;
    public float GetBand(Band band) => _bands[(int)band];

    /// <summary>
    /// Peak/average energy across a normalized log-spectrum range (0..1 ≈ 20Hz..20kHz).
    /// </summary>
    public float GetNormalizedRange(float startNorm, float endNorm)
    {
        if (_bars == null || _bars.Length == 0)
            return 0f;

        float a = Mathf.Clamp01(Mathf.Min(startNorm, endNorm));
        float b = Mathf.Clamp01(Mathf.Max(startNorm, endNorm));
        int i0 = Mathf.Clamp(Mathf.FloorToInt(a * barCount), 0, barCount - 1);
        int i1 = Mathf.Clamp(Mathf.CeilToInt(b * barCount), i0 + 1, barCount);

        float peak = 0f;
        float sum = 0f;
        int n = 0;
        for (int i = i0; i < i1; i++)
        {
            peak = Mathf.Max(peak, _bars[i]);
            sum += _bars[i];
            n++;
        }

        if (n == 0)
            return 0f;
        return Mathf.Clamp01(peak * 0.65f + (sum / n) * 0.35f);
    }

    public void Configure(AnalysisMode mode, bool muteOutputIgnored = true, string micDevice = null)
    {
        _mode = mode;
        _micDevice = micDevice;
        _lastMicPos = -1;
    }

    void Awake()
    {
        _source = GetComponent<AudioSource>();
        _capture = GetComponent<SystemAudioCapture>();
        _external = GetComponent<ExternalLevelsReader>();
        if (_external == null)
            _external = gameObject.AddComponent<ExternalLevelsReader>();

        fftSize = Mathf.ClosestPowerOfTwo(Mathf.Clamp(fftSize, 256, 8192));
        _spectrum = new float[fftSize];
        _bars = new float[barCount];
        _pcmSnapshot = new float[fftSize];
        _fftWorkspace = new float[fftSize * 2];
        _getDataBuffer = new float[fftSize * 2];
    }

    void Update()
    {
        if (_mode == AnalysisMode.ExternalTap || (_external != null && _external.HasFreshData))
        {
            if (_external != null && _external.HasFreshData)
            {
                ApplyExternal(_external);
                MaybeLog(_inputRms, "external");
                return;
            }

            if (_mode == AnalysisMode.ExternalTap)
            {
                DecayToZero();
                MaybeLog(0f, "external-wait");
                return;
            }
        }

        if (_mode == AnalysisMode.MicrophoneClip)
        {
            if (!TryAnalyzeMicrophoneClip())
            {
                DecayToZero();
                return;
            }

            MapSpectrumToLogBars(micGain, fftSize / 2);
            ComputeBands();
            return;
        }

        if (_source == null || !_source.isPlaying)
        {
            DecayToZero();
            return;
        }

        _source.GetSpectrumData(_spectrum, 0, fftWindow);
        MapSpectrumToLogBars(outputGain, _spectrum.Length);
        ComputeBands();
    }

    void ApplyExternal(ExternalLevelsReader ext)
    {
        _inputRms = ext.Rms;
        float[] src = ext.Bands;
        int n = Mathf.Min(barCount, src.Length);
        float dt = Time.deltaTime;
        for (int i = 0; i < n; i++)
        {
            float target = Mathf.Clamp01(src[i] * externalGain);
            _bars[i] = Mathf.Lerp(_bars[i], target, 1f - Mathf.Exp(-smoothing * dt));
        }

        for (int i = n; i < barCount; i++)
            _bars[i] = Mathf.Lerp(_bars[i], 0f, 1f - Mathf.Exp(-smoothing * dt));

        ComputeBands();
    }

    bool TryAnalyzeMicrophoneClip()
    {
        if (string.IsNullOrEmpty(_micDevice) || !Microphone.IsRecording(_micDevice))
            return false;

        AudioClip clip = _capture != null ? _capture.Clip : null;
        if (clip == null && _source != null)
            clip = _source.clip;
        if (clip == null)
            return false;

        int micPos = Microphone.GetPosition(_micDevice);
        if (micPos < fftSize)
            return false;
        if (micPos == _lastMicPos)
            return true;
        _lastMicPos = micPos;

        int channels = Mathf.Max(1, clip.channels);
        int framesNeeded = fftSize;
        int startFrame = micPos - framesNeeded - 64;
        while (startFrame < 0)
            startFrame += clip.samples;
        startFrame %= clip.samples;

        int floatCount = framesNeeded * channels;
        if (_getDataBuffer.Length < floatCount)
            _getDataBuffer = new float[floatCount];

        if (startFrame + framesNeeded <= clip.samples)
        {
            clip.GetData(_getDataBuffer, startFrame);
        }
        else
        {
            int firstFrames = clip.samples - startFrame;
            int secondFrames = framesNeeded - firstFrames;
            var first = new float[firstFrames * channels];
            var second = new float[secondFrames * channels];
            clip.GetData(first, startFrame);
            clip.GetData(second, 0);
            System.Array.Copy(first, 0, _getDataBuffer, 0, first.Length);
            System.Array.Copy(second, 0, _getDataBuffer, first.Length, second.Length);
        }

        double sumSq = 0;
        for (int i = 0; i < framesNeeded; i++)
        {
            float mono = 0f;
            int baseIndex = i * channels;
            for (int c = 0; c < channels; c++)
                mono += _getDataBuffer[baseIndex + c];
            mono /= channels;
            _pcmSnapshot[i] = mono;
            sumSq += mono * mono;
        }

        _inputRms = Mathf.Sqrt((float)(sumSq / framesNeeded));
        SpectrumFft.ComputeMagnitudes(_pcmSnapshot, _fftWorkspace, _spectrum);
        return true;
    }

    void MaybeLog(float rms, string tag)
    {
        _logTimer += Time.deltaTime;
        if (_logTimer < 1f)
            return;
        _logTimer = 0f;
        Debug.Log($"DropGlitch [{tag}] rms={rms:0.000000} fresh={(_external != null && _external.HasFreshData)}");
    }

    void MapSpectrumToLogBars(float gain, int binCount)
    {
        binCount = Mathf.Clamp(binCount, 2, _spectrum.Length);
        int usable = Mathf.Max(1, binCount - 1);
        float dt = Time.deltaTime;
        for (int i = 0; i < barCount; i++)
        {
            float t0 = (float)i / barCount;
            float t1 = (float)(i + 1) / barCount;
            int i0 = 1 + Mathf.FloorToInt(Mathf.Pow(t0, 2.2f) * usable);
            int i1 = 1 + Mathf.FloorToInt(Mathf.Pow(t1, 2.2f) * usable);
            i0 = Mathf.Clamp(i0, 1, binCount - 1);
            i1 = Mathf.Clamp(Mathf.Max(i1, i0 + 1), 1, binCount);
            float peak = 0f;
            for (int s = i0; s < i1; s++)
                peak = Mathf.Max(peak, _spectrum[s]);
            float target = Mathf.Clamp01(peak * gain);
            _bars[i] = Mathf.Lerp(_bars[i], target, 1f - Mathf.Exp(-smoothing * dt));
        }
    }

    void ComputeBands()
    {
        _bands[0] = AverageBars(0, Mathf.Max(1, barCount / 10));
        _bands[1] = AverageBars(barCount / 10, barCount / 3);
        _bands[2] = AverageBars(barCount / 3, (barCount * 2) / 3);
        _bands[3] = AverageBars((barCount * 2) / 3, barCount);
    }

    float AverageBars(int from, int to)
    {
        from = Mathf.Clamp(from, 0, barCount);
        to = Mathf.Clamp(to, from + 1, barCount);
        float sum = 0f;
        for (int i = from; i < to; i++)
            sum += _bars[i];
        return sum / (to - from);
    }

    void DecayToZero()
    {
        _inputRms = Mathf.Lerp(_inputRms, 0f, 0.25f);
        float dt = Time.deltaTime;
        for (int i = 0; i < _bars.Length; i++)
            _bars[i] = Mathf.Lerp(_bars[i], 0f, 1f - Mathf.Exp(-smoothing * dt));
        for (int i = 0; i < _bands.Length; i++)
            _bands[i] = Mathf.Lerp(_bands[i], 0f, 1f - Mathf.Exp(-smoothing * dt));
    }
}
