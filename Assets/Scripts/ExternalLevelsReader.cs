using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

/// <summary>
/// Live spectrum source. macOS reads the BlackHole helper file.
/// Windows captures the default playback device with WASAPI loopback — no virtual cable.
/// </summary>
public class ExternalLevelsReader : MonoBehaviour
{
    const string LevelsPath = "/tmp/dropglitch_levels.bin";
    const uint Magic = 0x44474154; // 'DGAT'

    [SerializeField] bool autoStartHelper = true;

    float[] _bands = new float[64];
    float _rms;
    bool _hasData;
    float _lastWriteTime = -1f;
    DateTime _lastFileWrite = DateTime.MinValue;
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
    Process _helper;
#endif

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    const int LoopbackFft = 2048;
    const float LoopbackGain = 14f;
    WasapiLoopbackTap _wasapi;
    float[] _pcm;
    float[] _fftWorkspace;
    float[] _mags;
    bool _formatLogged;
    bool _errorLogged;
#endif

    public bool HasFreshData => _hasData && (Time.realtimeSinceStartup - _lastWriteTime) < 1.0f;
    public float Rms => _rms;
    public float[] Bands => _bands;

    public string TapError
    {
        get
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (_wasapi == null || _wasapi.IsRunning)
                return null;
            return _wasapi.Error;
#else
            return null;
#endif
        }
    }

    void Start()
    {
        if (autoStartHelper)
            EnsureHelperRunning();
    }

    void Update()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        PumpWasapi();
#else
        TryRead();
#endif
    }

    void OnDestroy()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (_wasapi != null)
        {
            _wasapi.Dispose();
            _wasapi = null;
        }
#else
        // Leave the macOS helper running so re-entering Play is instant.
#endif
    }

    public void RestartTap()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        _formatLogged = false;
        _errorLogged = false;
        if (_wasapi == null)
            _wasapi = new WasapiLoopbackTap();
        _wasapi.Restart();
#else
        EnsureHelperRunning();
#endif
    }

    public void EnsureHelperRunning()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (_wasapi == null)
            _wasapi = new WasapiLoopbackTap();
        _wasapi.Start();
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        if (string.IsNullOrEmpty(projectRoot))
            return;

        string app = Path.Combine(projectRoot, "Tools/DropGlitchAudioTap.app");
        string script = Path.Combine(projectRoot, "Tools/audio_tap.py");

        // Prefer already-running python tap.
        try
        {
            var check = Process.Start(new ProcessStartInfo
            {
                FileName = "/usr/bin/pgrep",
                Arguments = "-f audio_tap.py",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            });
            string output = check.StandardOutput.ReadToEnd();
            check.WaitForExit(500);
            if (!string.IsNullOrWhiteSpace(output))
                return;
        }
        catch
        {
            // ignore
        }

        try
        {
            if (Directory.Exists(app))
            {
                Process.Start("open", "\"" + app + "\"");
            }

            var psi = new ProcessStartInfo
            {
                FileName = "/usr/bin/python3",
                Arguments = "\"" + script + "\"",
                WorkingDirectory = projectRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.EnvironmentVariables["PYTHONPATH"] =
                Environment.GetFolderPath(Environment.SpecialFolder.Personal) +
                "/Library/Python/3.9/lib/python/site-packages";
            _helper = Process.Start(psi);
            UnityEngine.Debug.Log("Started DropGlitch audio_tap.py helper pid=" + (_helper != null ? _helper.Id.ToString() : "?"));
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogError("Failed to start audio tap helper: " + e.Message);
        }
#endif
    }

    void TryRead()
    {
        if (!File.Exists(LevelsPath))
        {
            _hasData = false;
            return;
        }

        try
        {
            var writeTime = File.GetLastWriteTimeUtc(LevelsPath);
            if (writeTime == _lastFileWrite && _hasData)
                return;

            byte[] bytes = File.ReadAllBytes(LevelsPath);
            if (bytes.Length < 16)
                return;

            uint magic = BitConverter.ToUInt32(bytes, 0);
            if (magic != Magic)
                return;

            uint count = BitConverter.ToUInt32(bytes, 8);
            _rms = BitConverter.ToSingle(bytes, 12);
            int n = (int)Math.Min(count, 64);
            if (bytes.Length < 16 + n * 4)
                return;

            if (_bands.Length != n)
                _bands = new float[n];

            for (int i = 0; i < n; i++)
                _bands[i] = BitConverter.ToSingle(bytes, 16 + i * 4);

            _lastFileWrite = writeTime;
            _lastWriteTime = Time.realtimeSinceStartup;
            _hasData = true;
        }
        catch (IOException)
        {
            // file being written; skip frame
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning("ExternalLevelsReader: " + e.Message);
        }
    }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    void PumpWasapi()
    {
        if (_wasapi == null)
            return;

        if (!_formatLogged && !string.IsNullOrEmpty(_wasapi.FormatDescription))
        {
            _formatLogged = true;
            _errorLogged = false;
            UnityEngine.Debug.Log("DropGlitch " + _wasapi.FormatDescription);
        }

        if (!_wasapi.IsRunning && !string.IsNullOrEmpty(_wasapi.Error))
        {
            if (!_errorLogged)
            {
                _errorLogged = true;
                UnityEngine.Debug.LogError("DropGlitch: " + _wasapi.Error);
            }
            return;
        }

        if (_pcm == null)
        {
            _pcm = new float[LoopbackFft];
            _fftWorkspace = new float[LoopbackFft * 2];
            _mags = new float[LoopbackFft / 2];
        }

        if (!_wasapi.TryCopyLatest(_pcm, out float rms))
            return;

        _rms = rms;
        SpectrumFft.ComputeMagnitudes(_pcm, _fftWorkspace, _mags);
        MapLoopbackBars(_mags, _mags.Length, _bands, LoopbackGain);
        _lastWriteTime = Time.realtimeSinceStartup;
        _hasData = true;
    }

    static void MapLoopbackBars(float[] mags, int binCount, float[] bars, float gain)
    {
        int usable = Math.Max(1, binCount - 1);
        for (int i = 0; i < bars.Length; i++)
        {
            float t0 = (float)i / bars.Length;
            float t1 = (float)(i + 1) / bars.Length;
            int i0 = 1 + (int)(Math.Pow(t0, 2.2) * usable);
            int i1 = 1 + (int)(Math.Pow(t1, 2.2) * usable);
            if (i0 < 1) i0 = 1;
            if (i0 > binCount - 1) i0 = binCount - 1;
            if (i1 < i0 + 1) i1 = i0 + 1;
            if (i1 > binCount) i1 = binCount;

            float peak = 0f;
            for (int s = i0; s < i1; s++)
            {
                if (mags[s] > peak)
                    peak = mags[s];
            }

            float target = peak * gain;
            bars[i] = target > 1f ? 1f : target;
        }
    }
#endif
}
