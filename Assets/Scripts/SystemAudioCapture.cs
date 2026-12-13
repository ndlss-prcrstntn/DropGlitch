using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Captures PC audio via a loopback input (BlackHole / VB-Cable / Stereo Mix)
/// or a regular microphone. Exposes the live AudioClip for analysis — does NOT
/// play it back through the AudioSource (avoids echo and DSP silence bugs).
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class SystemAudioCapture : MonoBehaviour
{
    static readonly string[] LoopbackKeywords =
    {
        "blackhole",
        "soundflower",
        "vb-audio",
        "cable input",
        "cable output",
        "cable",
        "stereo mix",
        "wave out mix",
        "what u hear",
        "loopback",
        "aggregate",
        "multi-output"
    };

    static readonly string[] BadMicKeywords =
    {
        "find my",
        "airpods",
        "bluetooth",
        "hands-free",
        "continuity",
        "iphone",
        "ipad",
        "zoom",
        "teams",
        "webex"
    };

    static readonly string[] GoodMicKeywords =
    {
        "macbook",
        "built-in",
        "встроенн",
        "микрофон macbook",
        "microphone"
    };

    [SerializeField] int sampleRate = 44100;
    [SerializeField] int microphoneBufferSeconds = 2;

    AudioSource _source;
    AudioClip _clip;
    string _device;
    bool _running;

    public bool IsRunning => _running;
    public string ActiveDevice => _device;
    public AudioClip Clip => _clip;
    public string[] Devices => Microphone.devices;

    public static string SetupHint
    {
        get
        {
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            return "Чтобы слышать ЗВУК ПК: Multi-Output (Динамики/AirPods + BlackHole) как выход Mac, " +
                   "здесь ★ BlackHole.";
#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            return "Звук ПК снимается с устройства вывода (WASAPI). Виртуальный кабель не нужен.";
#else
            return "Нужен loopback input.";
#endif
        }
    }

    public static bool LooksLikeLoopbackDevice(string deviceName)
    {
        return LoopbackScore(deviceName) > 0;
    }

    public static string FindPreferredLoopbackDevice()
    {
        string best = null;
        int bestScore = 0;
        foreach (string d in Microphone.devices)
        {
            int score = LoopbackScore(d);
            if (score > bestScore)
            {
                bestScore = score;
                best = d;
            }
        }

        return best;
    }

    public static string FindPreferredMicrophone()
    {
        string best = null;
        int bestScore = int.MinValue;
        foreach (string d in Microphone.devices)
        {
            if (LooksLikeLoopbackDevice(d))
                continue;

            int score = MicrophoneScore(d);
            if (score > bestScore)
            {
                bestScore = score;
                best = d;
            }
        }

        return best;
    }

    static int LoopbackScore(string name)
    {
        if (string.IsNullOrEmpty(name))
            return 0;

        string lower = name.ToLowerInvariant();
        int score = 0;
        for (int i = 0; i < LoopbackKeywords.Length; i++)
        {
            if (lower.Contains(LoopbackKeywords[i]))
                score += 100 - i;
        }

        return score;
    }

    static int MicrophoneScore(string name)
    {
        if (string.IsNullOrEmpty(name))
            return -1000;

        string lower = name.ToLowerInvariant();
        int score = 0;

        for (int i = 0; i < GoodMicKeywords.Length; i++)
        {
            if (lower.Contains(GoodMicKeywords[i]))
                score += 50 - i;
        }

        for (int i = 0; i < BadMicKeywords.Length; i++)
        {
            if (lower.Contains(BadMicKeywords[i]))
                score -= 200;
        }

        return score;
    }

    static int DisplayScore(string name)
    {
        int loop = LoopbackScore(name);
        if (loop > 0)
            return 1000 + loop;
        return MicrophoneScore(name);
    }

    void Awake()
    {
        _source = GetComponent<AudioSource>();
        if (_source != null)
        {
            _source.playOnAwake = false;
            _source.Stop();
            _source.clip = null;
        }
    }

    public void StartCapture(string deviceName)
    {
        StopCapture();
        if (string.IsNullOrEmpty(deviceName))
        {
            Debug.LogError("StartCapture called without a device name.");
            return;
        }

        StartCoroutine(StartCaptureRoutine(deviceName));
    }

    public void StopCapture()
    {
        StopAllCoroutines();
        if (!string.IsNullOrEmpty(_device) && Microphone.IsRecording(_device))
            Microphone.End(_device);

        _clip = null;
        if (_source != null)
        {
            _source.Stop();
            _source.clip = null;
        }

        _running = false;
        _device = null;
    }

    IEnumerator StartCaptureRoutine(string deviceName)
    {
        _device = deviceName;

        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
        {
            Debug.Log("Requesting macOS microphone permission for Unity...");
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
        }

        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
        {
            Debug.LogError(
                "Нет доступа к микрофону. Полностью закрой Unity, открой снова, нажми Play и разреши доступ. " +
                "Проверь: Системные настройки → Конфиденциальность и безопасность → Микрофон → Unity.");
            yield break;
        }

        Microphone.GetDeviceCaps(_device, out int minFreq, out int maxFreq);
        int freq = sampleRate;
        if (minFreq > 0 && maxFreq > 0)
            freq = Mathf.Clamp(sampleRate, minFreq, maxFreq == 0 ? sampleRate : maxFreq);

        _clip = Microphone.Start(_device, true, Mathf.Max(1, microphoneBufferSeconds), freq);
        if (_clip == null)
        {
            Debug.LogError($"Microphone.Start failed for '{_device}'.");
            yield break;
        }

        // Keep reference on AudioSource for inspector debugging, but do NOT Play().
        if (_source != null)
        {
            _source.clip = _clip;
            _source.Stop();
        }

        const float timeout = 3f;
        float elapsed = 0f;
        int minFrames = 2048;
        while (Microphone.GetPosition(_device) < minFrames && elapsed < timeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        int pos = Microphone.GetPosition(_device);
        _running = pos > 0;
        Debug.Log(
            $"Audio capture: '{_device}' @ {freq} Hz, clip={_clip.samples} frames / {_clip.channels} ch, micPos={pos}, playing=false");
    }

    public List<string> ListDevicesScored()
    {
        var list = new List<string>();
        foreach (string d in Microphone.devices)
            list.Add(d);
        list.Sort((a, b) => DisplayScore(b).CompareTo(DisplayScore(a)));
        return list;
    }

    void OnDestroy()
    {
        StopCapture();
    }

    void OnApplicationQuit()
    {
        StopCapture();
    }
}
