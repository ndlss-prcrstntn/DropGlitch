using UnityEngine;

/// <summary>
/// Boots DropGlitch: audio tap + media glitch + Resolume-style band UI → clean fullscreen.
/// </summary>
public class SpectrumDemoBootstrap : MonoBehaviour
{
    AudioSpectrumAnalyzer _analyzer;
    ExternalLevelsReader _external;
    BassGlitchVideo _video;
    DropGlitchAppUI _ui;
    FrequencyBarVisualizer _visualizer;
    AudioBandRack _rack;

    void Awake()
    {
        EnsureCamera();
        EnsureAudioSource();
        _analyzer = EnsureAnalyzer();
        _external = GetComponent<ExternalLevelsReader>();
        if (_external == null)
            _external = gameObject.AddComponent<ExternalLevelsReader>();

        _analyzer.Configure(AudioSpectrumAnalyzer.AnalysisMode.ExternalTap);
        _external.EnsureHelperRunning();

        _rack = EnsureRack(_analyzer);
        _visualizer = EnsureVisualizer(_analyzer);
        _video = EnsureVideo(_analyzer, _rack);
        _ui = EnsureUi();
        _ui.Bind(_video, _analyzer, _external, _visualizer, _rack);

        Debug.Log("DropGlitch: audio-band UI ready.");
    }

    static void EnsureCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
        }

        cam.backgroundColor = Color.black;
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.transform.position = new Vector3(0f, 0f, -10f);
    }

    AudioSource EnsureAudioSource()
    {
        var source = GetComponent<AudioSource>();
        if (source == null)
            source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.Stop();
        return source;
    }

    AudioSpectrumAnalyzer EnsureAnalyzer()
    {
        var analyzer = GetComponent<AudioSpectrumAnalyzer>();
        if (analyzer == null)
            analyzer = gameObject.AddComponent<AudioSpectrumAnalyzer>();
        return analyzer;
    }

    AudioBandRack EnsureRack(AudioSpectrumAnalyzer analyzer)
    {
        var rack = GetComponent<AudioBandRack>();
        if (rack == null)
            rack = gameObject.AddComponent<AudioBandRack>();
        rack.Bind(analyzer);
        return rack;
    }

    FrequencyBarVisualizer EnsureVisualizer(AudioSpectrumAnalyzer analyzer)
    {
        var visualizer = FindObjectOfType<FrequencyBarVisualizer>();
        if (visualizer == null)
        {
            var go = new GameObject("FrequencyBars");
            visualizer = go.AddComponent<FrequencyBarVisualizer>();
        }

        visualizer.Bind(analyzer);
        visualizer.SetHudProvider(null);
        visualizer.SetOverlayVisible(false);
        return visualizer;
    }

    BassGlitchVideo EnsureVideo(AudioSpectrumAnalyzer analyzer, AudioBandRack rack)
    {
        var video = FindObjectOfType<BassGlitchVideo>();
        if (video == null)
        {
            var go = new GameObject("BassGlitchVideo");
            video = go.AddComponent<BassGlitchVideo>();
        }

        video.Bind(analyzer, rack);
        if (!video.LoadMedia(System.IO.Path.Combine(Application.streamingAssetsPath, "bass_phonk.jpg")))
            Debug.LogError("DropGlitch: failed to load default media.");
        return video;
    }

    DropGlitchAppUI EnsureUi()
    {
        var ui = GetComponent<DropGlitchAppUI>();
        if (ui == null)
            ui = gameObject.AddComponent<DropGlitchAppUI>();
        return ui;
    }
}
