using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

/// <summary>
/// Reads live spectrum from DropGlitch audio tap helper
/// (/tmp/dropglitch_levels.bin) — bypasses Unity Microphone permission hell on macOS.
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
    Process _helper;

    public bool HasFreshData => _hasData && (Time.realtimeSinceStartup - _lastWriteTime) < 1.0f;
    public float Rms => _rms;
    public float[] Bands => _bands;

    void Start()
    {
        if (autoStartHelper)
            EnsureHelperRunning();
    }

    void Update()
    {
        TryRead();
    }

    void OnDestroy()
    {
        // Leave helper running so re-entering Play is instant; user can kill manually.
    }

    public void EnsureHelperRunning()
    {
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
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
}
