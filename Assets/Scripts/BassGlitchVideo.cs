using System.IO;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// Fullscreen media + multi-band glitch. Supports stills and muted looping video.
/// </summary>
public class BassGlitchVideo : MonoBehaviour
{
    const string DefaultStreamingFile = "bass_phonk.jpg";

    [SerializeField] string streamingFileName = DefaultStreamingFile;
    [SerializeField] AudioSpectrumAnalyzer analyzer;
    [SerializeField] AudioBandRack bandRack;
    [SerializeField] float bandAttack = 14f;
    [SerializeField] float bandRelease = 8f;
    [SerializeField] float bassBoost = 1.05f;

    Texture2D _stillTexture;
    RenderTexture _videoRt;
    Material _material;
    MeshRenderer _quad;
    VideoPlayer _videoPlayer;
    string _currentPath;
    float _mediaAspect = 1f;
    bool _isVideo;

    float _bass, _lowMid, _highMid, _treble;
    float _prevBass;
    float _kickHit;

    readonly GlitchEffectSet[] _effects =
    {
        new GlitchEffectSet("melt", "Melt / drip", 1f, 0f),
        new GlitchEffectSet("rgb", "RGB split", 1f, 1.2f),
        new GlitchEffectSet("slice", "Slices / tears", 1f, 0.8f),
        new GlitchEffectSet("invert", "Invert", 1f, 0.5f),
        new GlitchEffectSet("grade", "Darken / contrast", 1f, 0.3f),
        new GlitchEffectSet("noise", "Grain", 0.85f, 2.5f),
        new GlitchEffectSet("wave", "Shimmer", 0.9f, 3f),
    };

    static readonly int BassId = Shader.PropertyToID("_Bass");
    static readonly int LowMidId = Shader.PropertyToID("_LowMid");
    static readonly int HighMidId = Shader.PropertyToID("_HighMid");
    static readonly int TrebleId = Shader.PropertyToID("_Treble");
    static readonly int KickId = Shader.PropertyToID("_Kick");
    static readonly int FxMeltId = Shader.PropertyToID("_FxMelt");
    static readonly int FxRgbId = Shader.PropertyToID("_FxRgb");
    static readonly int FxSliceId = Shader.PropertyToID("_FxSlice");
    static readonly int FxInvertId = Shader.PropertyToID("_FxInvert");
    static readonly int FxGradeId = Shader.PropertyToID("_FxGrade");
    static readonly int FxNoiseId = Shader.PropertyToID("_FxNoise");
    static readonly int FxWaveId = Shader.PropertyToID("_FxWave");
    static readonly int MeltAmtId = Shader.PropertyToID("_MeltAmount");
    static readonly int RgbAmtId = Shader.PropertyToID("_RgbAmount");
    static readonly int SliceAmtId = Shader.PropertyToID("_SliceAmount");
    static readonly int InvertAmtId = Shader.PropertyToID("_InvertAmount");
    static readonly int DarkAmtId = Shader.PropertyToID("_DarkenAmount");
    static readonly int ContrastAmtId = Shader.PropertyToID("_ContrastAmount");
    static readonly int NoiseAmtId = Shader.PropertyToID("_NoiseAmount");
    static readonly int WaveAmtId = Shader.PropertyToID("_WaveAmount");

    public float CurrentBass => _bass;
    public string CurrentPath => _currentPath;
    public GlitchEffectSet[] Effects => _effects;
    public bool HasMedia => _material != null && _material.mainTexture != null;

    public void Bind(AudioSpectrumAnalyzer source, AudioBandRack rack = null)
    {
        analyzer = source;
        if (rack != null)
            bandRack = rack;
    }

    public void SetBandRack(AudioBandRack rack) => bandRack = rack;

    public GlitchEffectSet GetEffect(string id)
    {
        for (int i = 0; i < _effects.Length; i++)
            if (_effects[i].id == id)
                return _effects[i];
        return null;
    }

    public void PlayFromStreamingAssets(string fileName = null)
    {
        if (!string.IsNullOrEmpty(fileName))
            streamingFileName = fileName;
        LoadMedia(Path.Combine(Application.streamingAssetsPath, streamingFileName));
    }

    public void LoadStaticImage(string fileName = null) => PlayFromStreamingAssets(fileName);

    public bool LoadMedia(string absolutePath)
    {
        if (string.IsNullOrEmpty(absolutePath) || !File.Exists(absolutePath))
        {
            Debug.LogError("Media not found: " + absolutePath);
            return false;
        }

        EnsureMaterial();
        string ext = Path.GetExtension(absolutePath).ToLowerInvariant();
        bool video = ext == ".mp4" || ext == ".mov" || ext == ".webm" || ext == ".m4v";
        bool image = ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".gif" || ext == ".webp";

        if (!video && !image)
        {
            Debug.LogError("Unsupported media: " + absolutePath);
            return false;
        }

        StopVideo();
        _currentPath = absolutePath;
        streamingFileName = Path.GetFileName(absolutePath);

        if (video)
            return LoadVideo(absolutePath);

        return LoadStill(absolutePath);
    }

    bool LoadStill(string path)
    {
        _isVideo = false;
        byte[] bytes = File.ReadAllBytes(path);
        if (_stillTexture == null)
            _stillTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);

        if (!ImageConversion.LoadImage(_stillTexture, bytes))
        {
            Debug.LogError("Failed to decode image: " + path);
            return false;
        }

        _stillTexture.wrapMode = TextureWrapMode.Clamp;
        _stillTexture.filterMode = FilterMode.Bilinear;
        _mediaAspect = _stillTexture.height > 0
            ? (float)_stillTexture.width / _stillTexture.height
            : 1f;

        if (_material == null)
        {
            Debug.LogError("BassGlitch material missing after EnsureMaterial.");
            return false;
        }

        _material.mainTexture = _stillTexture;

        if (_quad == null)
            BuildFullscreenQuad();
        else
            _quad.sharedMaterial = _material;

        FitToScreen();
        Debug.Log("BassGlitch still loaded: " + path);
        return true;
    }

    bool LoadVideo(string path)
    {
        _isVideo = true;
        EnsureVideoPlayer();

        if (_videoRt == null)
            _videoRt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32)
            {
                name = "BassGlitchVideoRT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

        _videoPlayer.source = VideoSource.Url;
        _videoPlayer.url = path;
        _videoPlayer.isLooping = true;
        _videoPlayer.playOnAwake = false;
        _videoPlayer.skipOnDrop = true;
        _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        _videoPlayer.targetTexture = _videoRt;
        _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        _videoPlayer.Prepare();
        _videoPlayer.prepareCompleted -= OnVideoPrepared;
        _videoPlayer.prepareCompleted += OnVideoPrepared;
        _material.mainTexture = _videoRt;

        if (_quad == null)
            BuildFullscreenQuad();
        else
            _quad.sharedMaterial = _material;

        FitToScreen();
        Debug.Log("BassGlitch video loading: " + path);
        return true;
    }

    void OnVideoPrepared(VideoPlayer source)
    {
        if (source.width > 0 && source.height > 0)
            _mediaAspect = (float)source.width / source.height;
        FitToScreen();
        source.Play();
    }

    void EnsureVideoPlayer()
    {
        if (_videoPlayer != null)
            return;
        _videoPlayer = gameObject.AddComponent<VideoPlayer>();
        _videoPlayer.playOnAwake = false;
    }

    void StopVideo()
    {
        if (_videoPlayer == null)
            return;
        _videoPlayer.prepareCompleted -= OnVideoPrepared;
        if (_videoPlayer.isPlaying)
            _videoPlayer.Stop();
    }

    void Awake()
    {
        EnsureMaterial();
    }

    void EnsureMaterial()
    {
        if (_material != null)
            return;

        // Resources material keeps the shader in player builds (Shader.Find alone is stripped).
        Material template = Resources.Load<Material>("BassGlitch");
        if (template != null)
        {
            _material = new Material(template) { name = "BassGlitchMat" };
            return;
        }

        Shader shader = Shader.Find("DropGlitch/BassGlitch");
        if (shader == null)
        {
            Debug.LogError("Shader DropGlitch/BassGlitch not found. Rebuild after Resources/BassGlitch.mat is imported.");
            shader = Shader.Find("Unlit/Texture");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader == null)
                return;
        }

        _material = new Material(shader) { name = "BassGlitchMat" };
    }

    void BuildFullscreenQuad()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "BassMediaQuad";
        go.transform.SetParent(transform, false);
        Object.Destroy(go.GetComponent<Collider>());
        _quad = go.GetComponent<MeshRenderer>();
        _quad.sharedMaterial = _material;
        FitToScreen();
    }

    public void FitToScreen()
    {
        if (_quad == null)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        float viewH = cam.orthographic ? cam.orthographicSize * 2f : 10f;
        float viewW = viewH * cam.aspect;

        // Cover: fill the screen, crop overflow
        float mediaAspect = Mathf.Max(0.05f, _mediaAspect);
        float viewAspect = viewW / viewH;
        float w, h;
        if (mediaAspect > viewAspect)
        {
            h = viewH;
            w = h * mediaAspect;
        }
        else
        {
            w = viewW;
            h = w / mediaAspect;
        }

        Vector3 camPos = cam.transform.position;
        _quad.transform.position = new Vector3(camPos.x, camPos.y, 0f);
        _quad.transform.rotation = Quaternion.identity;
        _quad.transform.localScale = new Vector3(w, h, 1f);
    }

    float SmoothBand(float current, float target)
    {
        float rate = target > current ? bandAttack : bandRelease;
        return Mathf.Lerp(current, target, 1f - Mathf.Exp(-rate * Time.deltaTime));
    }

    void LateUpdate()
    {
        FitToScreen();
    }

    void Update()
    {
        if (analyzer == null)
            analyzer = FindObjectOfType<AudioSpectrumAnalyzer>();

        if (analyzer == null || _material == null)
            return;

        float bassTarget = Mathf.Clamp01(analyzer.GetBand(AudioSpectrumAnalyzer.Band.Bass) * bassBoost);
        float lowMidTarget = analyzer.GetBand(AudioSpectrumAnalyzer.Band.LowMid);
        float highMidTarget = analyzer.GetBand(AudioSpectrumAnalyzer.Band.HighMid);
        float trebleTarget = analyzer.GetBand(AudioSpectrumAnalyzer.Band.Treble);

        _bass = SmoothBand(_bass, bassTarget);
        _lowMid = SmoothBand(_lowMid, lowMidTarget);
        _highMid = SmoothBand(_highMid, highMidTarget);
        _treble = SmoothBand(_treble, trebleTarget);

        float delta = Mathf.Max(0f, _bass - _prevBass);
        _prevBass = _bass;
        float kickTarget = Mathf.Clamp01(delta * 8f + Mathf.Max(0f, _lowMid - 0.25f) * 0.35f);
        _kickHit = Mathf.Max(kickTarget, Mathf.Lerp(_kickHit, 0f, 1f - Mathf.Exp(-12f * Time.deltaTime)));

        // Band values stay global; effect sets gate + scale via FX enables / amounts
        _material.SetFloat(BassId, _bass);
        _material.SetFloat(LowMidId, _lowMid);
        _material.SetFloat(HighMidId, _highMid);
        _material.SetFloat(TrebleId, _treble);
        _material.SetFloat(KickId, _kickHit);

        ApplyEffectSets();
    }

    float Drive(GlitchEffectSet fx)
    {
        if (fx == null || !fx.enabled)
            return 0f;

        if (bandRack != null && bandRack.Bands.Count > 0)
            return bandRack.GetDrive(fx.id) * fx.intensity;

        return fx.DriveFromBands(_bass, _lowMid, _highMid, _treble);
    }

    void ApplyEffectSets()
    {
        GlitchEffectSet melt = GetEffect("melt");
        GlitchEffectSet rgb = GetEffect("rgb");
        GlitchEffectSet slice = GetEffect("slice");
        GlitchEffectSet invert = GetEffect("invert");
        GlitchEffectSet grade = GetEffect("grade");
        GlitchEffectSet noise = GetEffect("noise");
        GlitchEffectSet wave = GetEffect("wave");

        float meltD = Drive(melt);
        float rgbD = Drive(rgb);
        float sliceD = Drive(slice);
        float invertD = Drive(invert);
        float gradeD = Drive(grade);
        float noiseD = Drive(noise);
        float waveD = Drive(wave);

        if (slice != null && slice.enabled)
            _material.SetFloat(KickId, Mathf.Max(_kickHit, sliceD));

        _material.SetFloat(FxMeltId, melt != null && melt.enabled ? 1f : 0f);
        _material.SetFloat(FxRgbId, rgb != null && rgb.enabled ? 1f : 0f);
        _material.SetFloat(FxSliceId, slice != null && slice.enabled ? 1f : 0f);
        _material.SetFloat(FxInvertId, invert != null && invert.enabled ? 1f : 0f);
        _material.SetFloat(FxGradeId, grade != null && grade.enabled ? 1f : 0f);
        _material.SetFloat(FxNoiseId, noise != null && noise.enabled ? 1f : 0f);
        _material.SetFloat(FxWaveId, wave != null && wave.enabled ? 1f : 0f);

        _material.SetFloat(MeltAmtId, 0.32f * (melt != null ? melt.intensity : 0f));
        _material.SetFloat(RgbAmtId, 0.034f * (rgb != null ? rgb.intensity : 0f));
        _material.SetFloat(SliceAmtId, 0.09f * (slice != null ? slice.intensity : 0f));
        _material.SetFloat(InvertAmtId, 0.55f * (invert != null ? invert.intensity : 0f));
        _material.SetFloat(DarkAmtId, 0.38f * (grade != null ? grade.intensity : 0f));
        _material.SetFloat(ContrastAmtId, 0.65f * (grade != null ? grade.intensity : 0f));
        _material.SetFloat(NoiseAmtId, 0.12f * (noise != null ? noise.intensity : 0f));
        _material.SetFloat(WaveAmtId, 0.014f * (wave != null ? wave.intensity : 0f));

        if (melt != null && melt.enabled)
            _material.SetFloat(BassId, Mathf.Max(_bass * 0.25f, meltD));
        if (wave != null && wave.enabled)
            _material.SetFloat(TrebleId, Mathf.Max(_treble * 0.2f, waveD));
        if (invert != null && invert.enabled)
            _material.SetFloat(LowMidId, Mathf.Max(_lowMid * 0.2f, invertD));
        if (rgb != null && rgb.enabled)
            _material.SetFloat(HighMidId, Mathf.Max(_highMid * 0.2f, rgbD));
        if (grade != null && grade.enabled)
            _material.SetFloat(BassId, Mathf.Max(_material.GetFloat(BassId), gradeD * 0.85f));
        if (noise != null && noise.enabled)
            _material.SetFloat(TrebleId, Mathf.Max(_material.GetFloat(TrebleId), noiseD));
    }

    void OnDestroy()
    {
        StopVideo();
        if (_stillTexture != null)
            Destroy(_stillTexture);
        if (_videoRt != null)
            Destroy(_videoRt);
        if (_material != null)
            Destroy(_material);
    }
}
