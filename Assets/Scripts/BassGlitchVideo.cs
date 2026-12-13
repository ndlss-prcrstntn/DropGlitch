using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// Fullscreen media + multi-band glitch. Supports stills and muted looping video.
/// </summary>
public class BassGlitchVideo : MonoBehaviour
{
    const string DefaultStreamingFile = "bass_phonk.jpg";
    // Extra canvas around the picture so melt can leave the rectangle.
    public const float CanvasBleed = 0.22f;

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
    MaterialPropertyBlock _paperBlock;
    ImagePointScatter _points;
    RenderTexture _ping;
    RenderTexture _pong;
    float _pointScatter;
    readonly List<VisualObject> _objects = new List<VisualObject>();
    readonly Dictionary<int, PictureRig> _rigs = new Dictionary<int, PictureRig>();
    readonly Dictionary<int, ShellField> _shells = new Dictionary<int, ShellField>();
    readonly Dictionary<int, FlowField> _flows = new Dictionary<int, FlowField>();
    readonly Dictionary<int, BackdropHost> _backdrops = new Dictionary<int, BackdropHost>();
    readonly Dictionary<int, float> _blinkOpen = new Dictionary<int, float>();
    VisualObject _cutObject;
    bool _imgCutWhite;
    bool _imgCutBlack;
    float _imgWhiteLevel = 0.77f;
    float _imgBlackLevel = 0.23f;
    Mesh _backdropMesh;
    readonly Dictionary<string, CachedStill> _layerStills = new Dictionary<string, CachedStill>(System.StringComparer.OrdinalIgnoreCase);
    List<EffectLayer> _drawLayers = new List<EffectLayer>();
    int _nextLayerId = 1;
    int _nextObjectId = 1;
    float _pictureOpacity = 1f;

    static readonly string[] CatalogIds =
    {
        "melt", "rgb", "slice", "invert", "grade", "noise", "wave",
        "points", "snap", "extrude", "move", "camera", "hide", "blink"
    };
    VideoPlayer _videoPlayer;
    string _currentPath;
    float _mediaAspect = 1f;
    float _zoom = 1f;
    float _orbitYaw;
    float _orbitPitch;
    bool _isVideo;
    bool _cutWhite;
    bool _cutBlack;
    float _cutThreshold = 0.77f;
    Color _paper = Color.black;
    Color32[] _srcPixels;
    Texture _drawSource;
    Color32[] _drawPixels;
    float _fitAspect = 1f;
    float _fitObjectScale = 1f;
    float _placeX;
    float _placeY;
    int _sourceSerial = 1;

    float _bass, _lowMid, _highMid, _treble;
    float _prevBass;
    float _kickHit;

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
    static readonly int RgbHue0Id = Shader.PropertyToID("_RgbHue0");
    static readonly int RgbHue1Id = Shader.PropertyToID("_RgbHue1");
    static readonly int RgbSolidId = Shader.PropertyToID("_RgbSolid");
    static readonly int RgbMonoId = Shader.PropertyToID("_RgbMono");
    static readonly int RgbLevelId = Shader.PropertyToID("_RgbLevel");
    static readonly int SliceAmtId = Shader.PropertyToID("_SliceAmount");
    static readonly int InvertAmtId = Shader.PropertyToID("_InvertAmount");
    static readonly int DarkAmtId = Shader.PropertyToID("_DarkenAmount");
    static readonly int ContrastAmtId = Shader.PropertyToID("_ContrastAmount");
    static readonly int NoiseAmtId = Shader.PropertyToID("_NoiseAmount");
    static readonly int WaveAmtId = Shader.PropertyToID("_WaveAmount");
    static readonly int CutWhiteId = Shader.PropertyToID("_CutWhite");
    static readonly int CutBlackId = Shader.PropertyToID("_CutBlack");
    static readonly int CutThresholdId = Shader.PropertyToID("_CutThreshold");
    static readonly int CutBlackLevelId = Shader.PropertyToID("_CutBlackLevel");
    static readonly int PaperId = Shader.PropertyToID("_Paper");
    static readonly int HoldId = Shader.PropertyToID("_Hold");
    static readonly int BleedId = Shader.PropertyToID("_Bleed");
    static readonly int CanvasBleedId = Shader.PropertyToID("_CanvasBleed");
    static readonly int MarginOnlyId = Shader.PropertyToID("_MarginOnly");
    static readonly int ImageInsetId = Shader.PropertyToID("_ImageInset");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    public float CurrentBass => _bass;
    public float Zoom => _zoom;
    public string CurrentPath => _currentPath;
    public IReadOnlyList<VisualObject> Objects => _objects;
    public static int CatalogCount => CatalogIds.Length;
    public bool HasMedia => _material != null && _material.mainTexture != null;
    public MeshRenderer MediaQuad => _quad;
    public Texture MediaTexture => _material != null ? _material.mainTexture : null;
    public int SourceSerial => _sourceSerial;
    public Texture SourceTexture => _drawSource != null ? _drawSource : (_isVideo ? (Texture)_videoRt : _stillTexture);
    public Color32[] SourcePixels => _drawPixels != null ? _drawPixels : _srcPixels;

    public void Bind(AudioSpectrumAnalyzer source, AudioBandRack rack = null)
    {
        analyzer = source;
        if (rack != null)
            bandRack = rack;
    }

    public void SetBandRack(AudioBandRack rack) => bandRack = rack;

    public static string CatalogId(int index)
    {
        if (index < 0 || index >= CatalogIds.Length)
            return "";
        return CatalogIds[index];
    }

    public static string CatalogTitle(int index)
    {
        if (index < 0 || index >= CatalogIds.Length)
            return "";
        return UiText.T("fx_" + CatalogIds[index]);
    }

    public string TitleOf(string effectId)
    {
        for (int i = 0; i < CatalogIds.Length; i++)
            if (CatalogIds[i] == effectId)
                return UiText.T("fx_" + effectId);
        return effectId;
    }

    public static bool IsSketch(string kind)
    {
        return kind == "shell" || kind == "flow";
    }

    public static string ObjectTitle(string kind)
    {
        if (kind == "shell")
            return UiText.T("obj_shell");
        if (kind == "flow")
            return UiText.T("obj_flow");
        if (kind == "text")
            return UiText.T("obj_text");
        if (kind == "backdrop")
            return UiText.T("obj_backdrop");
        return UiText.T("obj_picture");
    }

    public static bool EffectFits(string kind, string effectId)
    {
        if (kind == "backdrop")
            return effectId == "blink";
        if (effectId == "hide")
            return true;
        if (kind == "shell")
            return effectId == "extrude" || effectId == "move" || effectId == "camera" || effectId == "points" || effectId == "noise";
        if (kind == "flow")
            return effectId == "noise" || effectId == "wave" || effectId == "melt" || effectId == "grade";
        return true;
    }

    public VisualObject FindObject(int objectId)
    {
        for (int i = 0; i < _objects.Count; i++)
            if (_objects[i].id == objectId)
                return _objects[i];
        return null;
    }

    public VisualObject OwnerOf(int layerId)
    {
        for (int i = 0; i < _objects.Count; i++)
        {
            VisualObject obj = _objects[i];
            if (obj.layers == null)
                continue;
            for (int n = 0; n < obj.layers.Count; n++)
                if (obj.layers[n] != null && obj.layers[n].id == layerId)
                    return obj;
        }
        return null;
    }

    public int LayerNumber(int layerId)
    {
        VisualObject owner = OwnerOf(layerId);
        if (owner == null || owner.layers == null)
            return 0;
        for (int i = 0; i < owner.layers.Count; i++)
            if (owner.layers[i] != null && owner.layers[i].id == layerId)
                return i + 1;
        return 0;
    }

    public bool LayerEnabled(int layerId)
    {
        VisualObject owner = OwnerOf(layerId);
        if (owner == null || !owner.enabled || owner.layers == null)
            return false;
        for (int i = 0; i < owner.layers.Count; i++)
            if (owner.layers[i] != null && owner.layers[i].id == layerId)
                return owner.layers[i].enabled;
        return false;
    }

    public VisualObject AddObject(string kind)
    {
        if (kind != "shell" && kind != "flow" && kind != "text" && kind != "backdrop")
            kind = "picture";
        if (kind == "backdrop")
        {
            EnsureBackdrop();
            return _objects[0];
        }
        var obj = new VisualObject
        {
            id = _nextObjectId++,
            kind = kind,
            enabled = true,
            opacity = 1f,
            color = Color.black,
            scale = kind == "text" ? 0.7f : 1f,
            text = kind == "text" ? "TEXT" : null,
            layers = new List<EffectLayer>()
        };
        _objects.Add(obj);
        return obj;
    }

    public void ResetDocument()
    {
        for (int i = _objects.Count - 1; i >= 0; i--)
            DestroyHost(_objects[i]);
        _objects.Clear();
        _nextObjectId = 1;
        _nextLayerId = 1;
        _zoom = 1f;
        _orbitYaw = 0f;
        _orbitPitch = 0f;
        AddObject("picture");
        EnsureBackdrop();
    }

    public void RemoveObject(int objectId)
    {
        for (int i = _objects.Count - 1; i >= 0; i--)
        {
            if (_objects[i].id != objectId)
                continue;
            if (_objects[i].kind == "backdrop")
                return;
            DestroyHost(_objects[i]);
            _objects.RemoveAt(i);
        }
    }

    public void MoveObject(int from, int to)
    {
        if (from < 0 || from >= _objects.Count)
            return;
        if (_objects[from] != null && _objects[from].kind == "backdrop")
            return;
        to = Mathf.Clamp(to, 0, _objects.Count - 1);
        if (from == to)
            return;
        VisualObject obj = _objects[from];
        _objects.RemoveAt(from);
        _objects.Insert(to, obj);
        EnsureBackdrop();
    }

    public EffectLayer AddLayer(int objectId, string effectId)
    {
        VisualObject obj = FindObject(objectId);
        if (obj == null)
            obj = _objects.Count > 0 ? _objects[_objects.Count - 1] : AddObject("picture");
        if (obj.layers == null)
            obj.layers = new List<EffectLayer>();
        EffectLayer layer = MakeLayer(effectId);
        obj.layers.Add(layer);
        return layer;
    }

    public EffectLayer AddLayer(string effectId)
    {
        VisualObject obj = null;
        for (int i = 0; i < _objects.Count; i++)
            if (_objects[i].kind == "picture")
                obj = _objects[i];
        if (obj == null)
            obj = AddObject("picture");
        return AddLayer(obj.id, effectId);
    }

    EffectLayer MakeLayer(string effectId)
    {
        return new EffectLayer
        {
            id = _nextLayerId++,
            effectId = effectId,
            enabled = true,
            intensity = effectId == "move" ? 0.4f : effectId == "snap" ? 0.85f : 1f,
            panX = effectId == "move" ? 16f : 0f,
            panY = effectId == "move" ? 12f : 0f,
            snapAngle = effectId == "snap" ? 15f : 0f,
            snapSpeed = effectId == "snap" ? 0.45f : 0f
        };
    }

    public EffectLayer CopyLayer(EffectLayer source)
    {
        if (source == null)
            return null;
        EffectLayer copy = JsonUtility.FromJson<EffectLayer>(JsonUtility.ToJson(source));
        if (copy == null)
            return null;
        copy.id = _nextLayerId++;
        // A preset saved before the level existed reads it as 0, and 0 is solid white.
        // Solid white is stored with the switch on, so a dark switch and a zero is that gap.
        if (copy.effectId == "rgb" && !copy.rgbMono && copy.rgbThreshold <= 0f)
            copy.rgbThreshold = 0.5f;
        return copy;
    }

    public void WriteSession(DropGlitchSession session)
    {
        session.version = DropGlitchSession.Current;
        session.mediaPath = _currentPath;
        session.zoom = _zoom;
        session.orbitYaw = _orbitYaw;
        session.orbitPitch = _orbitPitch;
        session.nextLayerId = _nextLayerId;
        session.nextObjectId = _nextObjectId;
        session.objects = _objects.ToArray();
        session.layers = new EffectLayer[0];
    }

    public void ReadSession(DropGlitchSession session)
    {
        if (session == null)
            return;

        for (int i = _objects.Count - 1; i >= 0; i--)
            DestroyHost(_objects[i]);
        _objects.Clear();
        if (session.version >= 2 && session.objects != null)
        {
            for (int i = 0; i < session.objects.Length; i++)
            {
                VisualObject obj = session.objects[i];
                if (obj == null || string.IsNullOrEmpty(obj.kind))
                    continue;
                if (obj.layers == null)
                    obj.layers = new List<EffectLayer>();
                if (obj.kind == "text" && obj.text == null)
                    obj.text = "TEXT";
                NormalizeLayers(obj.layers, session.version);
                _objects.Add(obj);
            }
        }
        else
        {
            var picture = new VisualObject
            {
                id = 1,
                kind = "picture",
                enabled = true,
                opacity = 1f,
                layers = new List<EffectLayer>()
            };
            if (session.layers != null)
            {
                for (int i = 0; i < session.layers.Length; i++)
                {
                    EffectLayer layer = session.layers[i];
                    if (layer == null || string.IsNullOrEmpty(layer.effectId))
                        continue;
                    picture.layers.Add(layer);
                }
            }
            NormalizeLayers(picture.layers, session.version);
            _objects.Add(picture);
        }

        if (_objects.Count == 0)
            AddObject("picture");

        int maxLayer = 0;
        int maxObject = 0;
        for (int i = 0; i < _objects.Count; i++)
        {
            maxObject = Mathf.Max(maxObject, _objects[i].id);
            List<EffectLayer> layers = _objects[i].layers;
            if (layers == null)
                continue;
            for (int n = 0; n < layers.Count; n++)
                if (layers[n] != null)
                    maxLayer = Mathf.Max(maxLayer, layers[n].id);
        }
        _nextLayerId = Mathf.Max(session.nextLayerId, maxLayer + 1);
        _nextObjectId = Mathf.Max(Mathf.Max(session.nextObjectId, maxObject + 1), 1);

        _zoom = Mathf.Clamp(session.zoom <= 0f ? 1f : session.zoom, ZoomMin, ZoomMax);
        _orbitYaw = session.orbitYaw;
        _orbitPitch = Mathf.Clamp(session.orbitPitch, -75f, 75f);
        if (session.version < 4)
            MigrateCuts(session);
        EnsureBackdrop();
        ReloadPictureFiles();
    }

    void MigrateCuts(DropGlitchSession session)
    {
        float white = session.cutThreshold <= 0f ? 0.77f : Mathf.Clamp(session.cutThreshold, 0.5f, 0.98f);
        float black = Mathf.Clamp(1f - white, 0.02f, 0.5f);
        for (int i = 0; i < _objects.Count; i++)
        {
            VisualObject obj = _objects[i];
            if (obj == null)
                continue;
            if (obj.kind == "picture")
            {
                obj.cutWhite = session.cutWhite;
                obj.cutBlack = session.cutBlack;
                obj.whiteCut = white;
                obj.blackCut = black;
            }
            if (obj.layers == null)
                continue;
            for (int n = 0; n < obj.layers.Count; n++)
            {
                EffectLayer layer = obj.layers[n];
                if (layer == null || string.IsNullOrEmpty(layer.mediaPath))
                    continue;
                layer.cutWhite = session.cutWhite;
                layer.cutBlack = session.cutBlack;
                layer.whiteCut = white;
                layer.blackCut = black;
            }
        }
    }

    public void EnsureBackdrop()
    {
        int found = -1;
        for (int i = 0; i < _objects.Count; i++)
        {
            if (_objects[i] != null && _objects[i].kind == "backdrop")
            {
                found = i;
                break;
            }
        }
        if (found < 0)
        {
            var obj = new VisualObject
            {
                id = _nextObjectId++,
                kind = "backdrop",
                enabled = true,
                opacity = 1f,
                scale = 1f,
                color = Color.black,
                layers = new List<EffectLayer>()
            };
            _objects.Insert(0, obj);
            return;
        }
        if (found > 0)
        {
            VisualObject obj = _objects[found];
            _objects.RemoveAt(found);
            _objects.Insert(0, obj);
        }
        if (_objects[0].color.a < 0.01f)
            _objects[0].color = Color.black;
    }

    public Color BackdropColor()
    {
        for (int i = 0; i < _objects.Count; i++)
        {
            VisualObject obj = _objects[i];
            if (obj != null && obj.kind == "backdrop")
                return obj.color.a < 0.01f ? Color.black : obj.color;
        }
        return Color.black;
    }

    public void SetBackdropColor(Color color)
    {
        color.a = 1f;
        EnsureBackdrop();
        _objects[0].color = color;
    }

    static void NormalizeLayers(List<EffectLayer> layers, int sessionVersion)
    {
        for (int i = layers.Count - 1; i >= 0; i--)
        {
            EffectLayer layer = layers[i];
            if (layer == null || string.IsNullOrEmpty(layer.effectId))
            {
                layers.RemoveAt(i);
                continue;
            }
            if (layer.effectId == "rgb" && !layer.rgbSolid && layer.rgbHue0 == 0f && layer.rgbHue1 == 0f)
                layer.rgbHue1 = 0.66f;
            // JsonUtility writes false and 0 for fields an older file never had.
            // Version 3 is the first save that stores snap return and speed on purpose.
            // Version 5 is the first save that stores the black-and-white level on purpose.
            if (sessionVersion < 5 && layer.effectId == "rgb")
                layer.rgbThreshold = 0.5f;
            if (sessionVersion < 3 && layer.effectId == "snap")
            {
                layer.snapReturn = true;
                if (layer.snapSpeed <= 0f)
                    layer.snapSpeed = 0.45f;
            }
        }
    }

    public void RemoveLayer(int layerId)
    {
        for (int i = 0; i < _objects.Count; i++)
        {
            List<EffectLayer> layers = _objects[i].layers;
            if (layers == null)
                continue;
            for (int n = layers.Count - 1; n >= 0; n--)
                if (layers[n] != null && layers[n].id == layerId)
                    layers.RemoveAt(n);
        }
    }

    public void MoveLayer(int objectId, int from, int to)
    {
        VisualObject obj = FindObject(objectId);
        if (obj == null || obj.layers == null)
            return;
        if (from < 0 || from >= obj.layers.Count)
            return;
        to = Mathf.Clamp(to, 0, obj.layers.Count - 1);
        if (from == to)
            return;
        EffectLayer layer = obj.layers[from];
        obj.layers.RemoveAt(from);
        obj.layers.Insert(to, layer);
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
        string name = string.IsNullOrEmpty(absolutePath) ? "(пусто)" : Path.GetFileName(absolutePath);
        SessionLog.Action("открыть файл  " + name);
        if (string.IsNullOrEmpty(absolutePath) || !File.Exists(absolutePath))
        {
            Debug.LogError("Media not found: " + absolutePath);
            return false;
        }

        BindPrimaryPicture();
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
        _zoom = 1f;
        _currentPath = absolutePath;
        streamingFileName = Path.GetFileName(absolutePath);

        if (video)
            return LoadVideo(absolutePath);

        return LoadStill(absolutePath);
    }

    bool LoadStill(string path)
    {
        _isVideo = false;
        // A fresh texture. Reloading the same object leaves the screen sampler on the old one, which comes out white.
        Texture2D fresh = DecodeStill(path, out float aspect, out Color32[] pixels);
        if (fresh == null)
            return false;

        if (_material == null)
        {
            Destroy(fresh);
            Debug.LogError("BassGlitch material missing after EnsureMaterial.");
            return false;
        }

        Texture2D previous = _stillTexture;
        _stillTexture = fresh;
        _srcPixels = pixels;
        _mediaAspect = aspect;
        _fitAspect = aspect;
        _fitObjectScale = 1f;
        _drawSource = fresh;
        _drawPixels = pixels;
        BindSharedStill();
        if (previous != null)
            Destroy(previous);
        _sourceSerial++;

        if (_quad == null)
            BuildFullscreenQuad();
        else
            _quad.sharedMaterial = _material;

        FitToScreen();
        EnsureScatter().Rebuild(this);
        Debug.Log("BassGlitch still loaded: " + path);
        return true;
    }

    public bool AssignPicture(int objectId, string absolutePath)
    {
        VisualObject obj = FindObject(objectId);
        if (obj == null || obj.kind != "picture" || string.IsNullOrEmpty(absolutePath) || !File.Exists(absolutePath))
            return false;

        Texture2D fresh = DecodeStill(absolutePath, out float aspect, out Color32[] pixels);
        if (fresh == null)
            return false;

        PictureRig rig = EnsureRig(obj);
        if (rig.quad == null || rig.material == null)
        {
            Destroy(fresh);
            return false;
        }

        Texture2D previous = rig.still;
        rig.still = fresh;
        rig.pixels = pixels;
        rig.aspect = aspect;
        obj.mediaPath = absolutePath;
        if (obj.scale < 0.05f)
            obj.scale = 1f;
        rig.material.mainTexture = fresh;
        ClearBlock(rig);
        if (previous != null)
            Destroy(previous);
        _drawSource = fresh;
        _drawPixels = pixels;
        _sourceSerial++;
        return true;
    }

    public void ClearPicture(int objectId)
    {
        VisualObject obj = FindObject(objectId);
        if (obj == null)
            return;
        obj.mediaPath = null;
        if (!_rigs.TryGetValue(objectId, out PictureRig rig))
            return;
        if (rig.still != null)
            Destroy(rig.still);
        rig.still = null;
        rig.pixels = null;
        Texture shared = _isVideo ? (Texture)_videoRt : _stillTexture;
        if (rig.material != null && shared != null)
            rig.material.mainTexture = shared;
        ClearBlock(rig);
        _sourceSerial++;
    }

    public bool UsesMedia(string path)
    {
        if (string.IsNullOrEmpty(path))
            return false;
        if (!string.IsNullOrEmpty(_currentPath)
            && string.Equals(_currentPath, path, System.StringComparison.OrdinalIgnoreCase))
            return true;
        for (int i = 0; i < _objects.Count; i++)
        {
            VisualObject obj = _objects[i];
            if (SamePath(obj.mediaPath, path))
                return true;
            if (obj.layers == null)
                continue;
            for (int n = 0; n < obj.layers.Count; n++)
            {
                EffectLayer layer = obj.layers[n];
                if (layer != null && SamePath(layer.mediaPath, path))
                    return true;
            }
        }
        return false;
    }

    static bool SamePath(string a, string b)
    {
        return !string.IsNullOrEmpty(a)
            && !string.IsNullOrEmpty(b)
            && string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);
    }

    bool TryLayerStill(string path, out Texture2D tex, out Color32[] pixels)
    {
        tex = null;
        pixels = null;
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || !IsStillImage(path))
            return false;
        string key;
        try { key = Path.GetFullPath(path); }
        catch { return false; }
        if (_layerStills.TryGetValue(key, out CachedStill cached) && cached != null && cached.tex != null)
        {
            tex = cached.tex;
            pixels = cached.pixels;
            return true;
        }
        Texture2D fresh = DecodeStill(key, out _, out Color32[] decoded);
        if (fresh == null)
            return false;
        _layerStills[key] = new CachedStill { tex = fresh, pixels = decoded };
        tex = fresh;
        pixels = decoded;
        return true;
    }

    Texture LayerStill(string path)
    {
        return TryLayerStill(path, out Texture2D tex, out _) ? tex : null;
    }

    static int StillStamp(EffectLayer layer)
    {
        if (layer == null || string.IsNullOrEmpty(layer.mediaPath))
            return 0;
        int stamp = layer.mediaPath.ToLowerInvariant().GetHashCode();
        return stamp == 0 ? 1 : stamp;
    }

    static bool IsStillImage(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".gif" || ext == ".webp";
    }

    void ReleaseLayerStills()
    {
        foreach (KeyValuePair<string, CachedStill> pair in _layerStills)
        {
            if (pair.Value != null && pair.Value.tex != null)
                Destroy(pair.Value.tex);
        }
        _layerStills.Clear();
    }

    Texture2D DecodeStill(string path, out float aspect, out Color32[] pixels)
    {
        aspect = 1f;
        pixels = null;
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (System.Exception e)
        {
            Debug.LogError("Failed to read image: " + path + " " + e.Message);
            return null;
        }

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(tex, bytes))
        {
            Destroy(tex);
            Debug.LogError("Failed to decode image: " + path);
            return null;
        }

        tex.name = Path.GetFileName(path);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        aspect = tex.height > 0 ? (float)tex.width / tex.height : 1f;
        pixels = tex.GetPixels32();
        return tex;
    }

    void PreparePicture(VisualObject obj, PictureRig rig)
    {
        bool own = obj != null && rig != null && rig.still != null
            && (obj.kind == "text" || !string.IsNullOrEmpty(obj.mediaPath));
        _placeX = obj != null && obj.kind == "text" ? Mathf.Clamp(obj.placeX, -1f, 1f) : 0f;
        _placeY = obj != null && obj.kind == "text" ? Mathf.Clamp(obj.placeY, -1f, 1f) : 0f;
        if (own)
        {
            _drawSource = rig.still;
            _drawPixels = rig.pixels;
            _fitAspect = rig.aspect > 0.05f ? rig.aspect : 1f;
        }
        else
        {
            _drawSource = _isVideo ? (Texture)_videoRt : _stillTexture;
            _drawPixels = _srcPixels;
            _fitAspect = _mediaAspect > 0.05f ? _mediaAspect : 1f;
        }

        float scale = obj != null && obj.scale >= 0.05f ? obj.scale : 1f;
        _fitObjectScale = Mathf.Clamp(scale, 0.05f, 6f);
    }

    void BindSharedStill()
    {
        if (_stillTexture == null)
            return;
        bool boundIsOwn = false;
        foreach (PictureRig rig in _rigs.Values)
        {
            if (rig.still != null)
            {
                if (rig.material == _material)
                    boundIsOwn = true;
                continue;
            }
            if (rig.material != null)
                rig.material.mainTexture = _stillTexture;
            ClearBlock(rig);
        }
        if (_material != null && !boundIsOwn)
            _material.mainTexture = _stillTexture;
    }

    void ClearBlock(PictureRig rig)
    {
        if (rig == null)
            return;
        rig.paperBlock = null;
        if (rig.quad != null)
            rig.quad.SetPropertyBlock(null);
        if (_quad == rig.quad)
            _paperBlock = null;
    }

    void ReloadPictureFiles()
    {
        for (int i = 0; i < _objects.Count; i++)
        {
            VisualObject obj = _objects[i];
            if (obj.scale < 0.05f)
                obj.scale = 1f;
            if (obj.kind != "picture" || string.IsNullOrEmpty(obj.mediaPath) || !File.Exists(obj.mediaPath))
                continue;
            AssignPicture(obj.id, obj.mediaPath);
        }
    }

    bool LoadVideo(string path)
    {
        _isVideo = true;
        _srcPixels = null;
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
        EnsureScatter().Rebuild(this);
        Debug.Log("BassGlitch video loading: " + path);
        return true;
    }

    void OnVideoPrepared(VideoPlayer source)
    {
        if (source.width > 0 && source.height > 0)
            _mediaAspect = (float)source.width / source.height;
        _fitAspect = _mediaAspect;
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
        _material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        ExpandQuadMesh();
        FitToScreen();
    }

    void ExpandQuadMesh()
    {
        float span = 1f - 2f * CanvasBleed;
        float half = 0.5f / span;
        var mesh = new Mesh { name = "BassMediaBleed" };
        mesh.vertices = new[]
        {
            new Vector3(-half, -half, 0f),
            new Vector3(half, -half, 0f),
            new Vector3(-half, half, 0f),
            new Vector3(half, half, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
        _quad.GetComponent<MeshFilter>().sharedMesh = mesh;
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

        // The mesh is larger than the picture by CanvasBleed. Fit that whole
        // canvas, otherwise the camera cuts the drips in a straight line.
        const float inset = 0.02f;
        float fitW = viewW * (1f - inset * 2f);
        float fitH = viewH * (1f - inset * 2f);
        float mediaAspect = Mathf.Max(0.05f, _fitAspect > 0.05f ? _fitAspect : _mediaAspect);
        float fitAspect = fitW / Mathf.Max(0.01f, fitH);
        float w, h;
        if (mediaAspect > fitAspect)
        {
            w = fitW;
            h = w / mediaAspect;
        }
        else
        {
            h = fitH;
            w = h * mediaAspect;
        }

        float zoom = Mathf.Clamp(_zoom, ZoomMin, ZoomMax);
        float span = 1f - 2f * CanvasBleed;
        float objectScale = _fitObjectScale >= 0.05f ? _fitObjectScale : 1f;
        w *= zoom * span * objectScale;
        h *= zoom * span * objectScale;

        _quad.transform.position = Vector3.zero;
        _quad.transform.rotation = Quaternion.identity;
        _quad.transform.localScale = new Vector3(w, h, 1f);
    }

    public void AddOrbit(float yawDegrees, float pitchDegrees)
    {
        _orbitYaw += yawDegrees;
        _orbitPitch = Mathf.Clamp(_orbitPitch + pitchDegrees, -75f, 75f);
    }

    public void ResetOrbit()
    {
        _orbitYaw = 0f;
        _orbitPitch = 0f;
    }

    const float ZoomMin = 0.35f;
    const float ZoomMax = 6f;

    public void AddZoom(float scrollNotches)
    {
        if (Mathf.Abs(scrollNotches) < 0.001f)
            return;
        _zoom = Mathf.Clamp(_zoom * Mathf.Pow(1.12f, scrollNotches), ZoomMin, ZoomMax);
    }

    public void ResetZoom()
    {
        _zoom = 1f;
    }

    public void SetCut(bool white, bool black, float threshold, bool whitePaper)
    {
        _cutWhite = white;
        _cutBlack = black;
        _cutThreshold = Mathf.Clamp(threshold, 0.5f, 0.98f);
        _imgCutWhite = white;
        _imgCutBlack = black;
        _imgWhiteLevel = _cutThreshold;
        _imgBlackLevel = Mathf.Clamp(1f - _cutThreshold, 0.02f, 0.5f);
        _paper = whitePaper ? Color.white : Color.black;
        PushCut();
    }

    void PushImageCut(EffectLayer layer)
    {
        bool cutWhite = false;
        bool cutBlack = false;
        float whiteCut = 0.77f;
        float blackCut = 0.23f;
        bool auto = false;
        if (layer != null && !string.IsNullOrEmpty(layer.mediaPath))
        {
            cutWhite = layer.cutWhite;
            cutBlack = layer.cutBlack;
            whiteCut = layer.whiteCut;
            blackCut = layer.blackCut;
            auto = layer.cutAuto;
        }
        else if (_cutObject != null)
        {
            cutWhite = _cutObject.cutWhite;
            cutBlack = _cutObject.cutBlack;
            whiteCut = _cutObject.whiteCut;
            blackCut = _cutObject.blackCut;
            auto = _cutObject.cutAuto;
        }
        ImageCut.Resolve(cutWhite, cutBlack, whiteCut, blackCut, auto, BackdropColor(),
            out _imgCutWhite, out _imgCutBlack, out _imgWhiteLevel, out _imgBlackLevel);
        _paper = BackdropColor();
        PushCut();
    }

    void PushCut()
    {
        if (_material != null)
        {
            _material.SetFloat(CutWhiteId, _imgCutWhite ? 1f : 0f);
            _material.SetFloat(CutBlackId, _imgCutBlack ? 1f : 0f);
            _material.SetFloat(CutThresholdId, _imgWhiteLevel);
            _material.SetFloat(CutBlackLevelId, _imgBlackLevel);
            _material.SetColor(PaperId, _paper);
            _material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        if (_quad == null)
            return;
        if (_paperBlock == null)
            _paperBlock = new MaterialPropertyBlock();
        _quad.GetPropertyBlock(_paperBlock);
        _paperBlock.SetFloat(CutWhiteId, _imgCutWhite ? 1f : 0f);
        _paperBlock.SetFloat(CutBlackId, _imgCutBlack ? 1f : 0f);
        _paperBlock.SetFloat(CutThresholdId, _imgWhiteLevel);
        _paperBlock.SetFloat(CutBlackLevelId, _imgBlackLevel);
        _paperBlock.SetColor(PaperId, _paper);
        _quad.SetPropertyBlock(_paperBlock);
    }

    float SmoothBand(float current, float target)
    {
        float rate = target > current ? bandAttack : bandRelease;
        return Mathf.Lerp(current, target, 1f - Mathf.Exp(-rate * Time.deltaTime));
    }

    void LateUpdate()
    {
        for (int i = 0; i < _objects.Count; i++)
        {
            VisualObject obj = _objects[i];
            if ((obj.kind != "picture" && obj.kind != "text") || !obj.enabled)
                continue;
            if (!_rigs.TryGetValue(obj.id, out PictureRig rig) || rig.quad == null)
                continue;
            BindRig(rig);
            _drawLayers = obj.layers ?? new List<EffectLayer>();
            PreparePicture(obj, rig);
            ApplyStageMotion();
            StoreRig(rig);
        }
        ApplyCameraOrbit();
    }

    void Update()
    {
        if (analyzer == null)
            analyzer = FindObjectOfType<AudioSpectrumAnalyzer>();
        if (analyzer == null)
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

        ApplyObjects();
    }

    void ApplyEffectSets()
    {
        Texture src = _drawSource != null ? _drawSource : (_isVideo ? (Texture)_videoRt : _stillTexture);
        if (_material != null && src != null)
        {
            _material.mainTexture = src;
            _material.SetFloat(CanvasBleedId, CanvasBleed);
            _material.SetFloat(OpacityId, _pictureOpacity);
            _material.SetFloat(BassId, _bass);
            _material.SetFloat(LowMidId, _lowMid);
            _material.SetFloat(HighMidId, _highMid);
            _material.SetFloat(TrebleId, _treble);
            _material.SetFloat(KickId, _kickHit);
        }
        Texture shown = CompositeColor(src);
        ZeroFx();
        bool canvas = shown != null && src != null && !ReferenceEquals(shown, src);
        SetBleed(canvas ? 0f : CanvasBleed);
        if (_material != null && shown != null)
            _material.mainTexture = shown;
        ShowOnQuad(shown != null ? shown : src);
        UpdatePointScatter(shown != null ? shown : src, canvas ? CanvasBleed : 0f);
    }

    bool IsColorId(string id)
    {
        switch (id)
        {
            case "melt":
            case "rgb":
            case "slice":
            case "invert":
            case "grade":
            case "noise":
            case "wave":
                return true;
            default:
                return false;
        }
    }

    int LivePointsIndex()
    {
        int found = -1;
        for (int i = 0; i < _drawLayers.Count; i++)
        {
            EffectLayer layer = _drawLayers[i];
            if (layer.effectId != "points" || !layer.enabled)
                continue;
            if (!layer.pointsFree && !LayerLive(layer))
                continue;
            found = i;
        }
        return found;
    }

    int ActiveSnapIndex()
    {
        int found = -1;
        for (int i = 0; i < _drawLayers.Count; i++)
        {
            if (_drawLayers[i].effectId == "snap" && _drawLayers[i].enabled)
                found = i;
        }
        return found;
    }

    // Effects before the first grain layer are baked into the picture the grains copy.
    // Effects between two grain layers sit between those motions. Effects after the
    // last grain layer move grains that are already flying.
    void GrainOrder(out int first, out int second, out bool pointsFirst)
    {
        StackPass.Resolve(LivePointsIndex(), ActiveSnapIndex(), out first, out second, out pointsFirst);
    }

    static int MotionSlot(int index, int first, int second)
    {
        return StackPass.Slot(index, first, second);
    }

    void CollectStackMotion(
        out float meltPre, out float holdPre,
        out float meltMid, out float holdMid,
        out float meltPost, out float holdPost,
        out float slicePre, out float sliceMid, out float slicePost)
    {
        meltPre = holdPre = meltMid = holdMid = meltPost = holdPost = 0f;
        slicePre = sliceMid = slicePost = 0f;
        GrainOrder(out int first, out int second, out _);
        if (first < 0 || bandRack == null)
            return;

        float bestMid = 0f, bestPost = 0f;
        for (int i = 0; i < _drawLayers.Count; i++)
        {
            EffectLayer layer = _drawLayers[i];
            if (!LayerLive(layer))
                continue;
            // Before the first grain layer the effect is already in the picture
            // those grains copy. It is not applied again as motion.
            int slot = MotionSlot(i, first, second);
            if (slot == 0)
                continue;
            float amount = bandRack.GetLayerDrive(layer.id) * Mathf.Max(0f, layer.intensity);
            if (layer.effectId == "melt")
            {
                float hold = bandRack.GetLayerHold(layer.id);
                if (slot == 1)
                    AddLoudest(ref meltMid, ref holdMid, ref bestMid, amount, hold);
                else
                    AddLoudest(ref meltPost, ref holdPost, ref bestPost, amount, hold);
            }
            else if (layer.effectId == "slice")
            {
                if (slot == 1)
                    sliceMid += amount;
                else
                    slicePost += amount;
            }
        }

        meltMid = Mathf.Clamp01(meltMid);
        meltPost = Mathf.Clamp01(meltPost);
    }

    static void AddLoudest(ref float drive, ref float hold, ref float best, float amount, float layerHold)
    {
        drive += amount;
        if (amount >= best)
        {
            best = amount;
            hold = layerHold;
        }
    }

    bool PaintsColor(EffectLayer layer, int index, int firstGrain)
    {
        if (layer == null || !layer.enabled || !IsColorId(layer.effectId))
            return false;
        // After the grains, melt and slices move the points. Baking them too
        // would slide the picture off the dots. Earlier ones stay in the start image.
        if (StackPass.MovesVertices(index, firstGrain, layer.effectId))
            return false;
        return LayerLive(layer) || LayerStill(layer.mediaPath) != null;
    }

    bool LayerLive(EffectLayer layer)
    {
        return layer != null
            && layer.enabled
            && bandRack != null
            && bandRack.IsLayerBound(layer.id)
            && bandRack.GetLayerDrive(layer.id) > 0.001f;
    }

    Texture CompositeColor(Texture src)
    {
        if (src == null || _material == null || src.width < 2 || src.height < 2)
            return src;

        GrainOrder(out int firstGrain, out _, out _);
        bool any = false;
        for (int i = 0; i < _drawLayers.Count; i++)
        {
            if (PaintsColor(_drawLayers[i], i, firstGrain))
                any = true;
        }
        if (!any)
            return src;

        float span = 1f - 2f * CanvasBleed;
        EnsurePing(Mathf.CeilToInt(src.width / span), Mathf.CeilToInt(src.height / span));
        SetDesignAmounts();

        Texture current = src;
        RenderTexture write = _ping;
        bool fromImage = true;
        for (int i = 0; i < _drawLayers.Count; i++)
        {
            EffectLayer layer = _drawLayers[i];
            if (!PaintsColor(layer, i, firstGrain))
                continue;

            Texture own = LayerStill(layer.mediaPath);
            bool live = LayerLive(layer);
            float drive = live && bandRack != null
                ? bandRack.GetLayerDrive(layer.id) * Mathf.Max(0f, layer.intensity)
                : 0f;
            float hold = live && bandRack != null ? bandRack.GetLayerHold(layer.id) : 0f;
            if (layer.effectId == "rgb")
                PushRgb(layer);
            // Hold would stipple the photo back in, so the frame could not go solid white or black.
            float passHold = layer.effectId == "rgb" && layer.rgbMono ? 0f : hold;
            PrimePass(layer.effectId, drive, passHold);
            // A layer still is a new bare picture. Later passes already sit on the larger canvas.
            bool bare = own != null || fromImage;
            if (bare)
                PushImageCut(own != null ? layer : null);
            SetBleed(bare ? CanvasBleed : 0f);
            fromImage = false;
            ClearRt(write);
            Graphics.Blit(own != null ? own : current, write, _material);
            current = write;
            write = ReferenceEquals(write, _ping) ? _pong : _ping;
        }

        return current;
    }

    void SetDesignAmounts()
    {
        _material.SetFloat(MeltAmtId, 0.32f);
        _material.SetFloat(RgbAmtId, 0.05f);
        _material.SetFloat(SliceAmtId, 0.14f);
        _material.SetFloat(InvertAmtId, 0.55f);
        _material.SetFloat(DarkAmtId, 0.38f);
        _material.SetFloat(ContrastAmtId, 0.65f);
        _material.SetFloat(NoiseAmtId, 0.12f);
        _material.SetFloat(WaveAmtId, 0.014f);
    }

    void ZeroFx()
    {
        if (_material == null)
            return;
        _material.SetFloat(BassId, 0f);
        _material.SetFloat(LowMidId, 0f);
        _material.SetFloat(HighMidId, 0f);
        _material.SetFloat(TrebleId, 0f);
        _material.SetFloat(KickId, 0f);
        _material.SetFloat(FxMeltId, 0f);
        _material.SetFloat(FxRgbId, 0f);
        _material.SetFloat(FxSliceId, 0f);
        _material.SetFloat(FxInvertId, 0f);
        _material.SetFloat(FxGradeId, 0f);
        _material.SetFloat(FxNoiseId, 0f);
        _material.SetFloat(FxWaveId, 0f);
        _material.SetFloat(HoldId, 0f);
    }

    void PushRgb(EffectLayer layer)
    {
        if (_material == null || layer == null)
            return;
        float hue0 = Mathf.Repeat(layer.rgbHue0, 1f);
        float hue1 = layer.rgbSolid ? hue0 : Mathf.Repeat(layer.rgbHue1, 1f);
        _material.SetFloat(RgbHue0Id, hue0);
        _material.SetFloat(RgbHue1Id, hue1);
        _material.SetFloat(RgbSolidId, layer.rgbSolid ? 1f : 0f);
        _material.SetFloat(RgbMonoId, layer.rgbMono ? 1f : 0f);
        _material.SetFloat(RgbLevelId, Mathf.Clamp01(layer.rgbThreshold));
    }

    void PrimePass(string id, float drive, float hold)
    {
        ZeroFx();
        float d = Mathf.Max(0f, drive);
        // Negative is the whole frame or nothing. Hold would leave a stipple of the original.
        _material.SetFloat(HoldId, id == "invert" ? 0f : Mathf.Clamp01(hold));
        _material.SetFloat(KickId, d);
        switch (id)
        {
            case "melt":
                _material.SetFloat(FxMeltId, 1f);
                break;
            case "rgb":
                _material.SetFloat(FxRgbId, 1f);
                break;
            case "slice":
                _material.SetFloat(FxSliceId, 1f);
                break;
            case "invert":
                _material.SetFloat(FxInvertId, 1f);
                break;
            case "grade":
                _material.SetFloat(FxGradeId, 1f);
                break;
            case "noise":
                _material.SetFloat(FxNoiseId, 1f);
                break;
            case "wave":
                _material.SetFloat(FxWaveId, 1f);
                break;
        }
    }

    void EnsurePing(int width, int height)
    {
        if (_ping != null && _ping.width == width && _ping.height == height && _pong != null)
            return;
        ReleaseRt(ref _ping);
        ReleaseRt(ref _pong);
        _ping = MakeRt(width, height, "DropGlitchLayerA");
        _pong = MakeRt(width, height, "DropGlitchLayerB");
    }

    static RenderTexture MakeRt(int width, int height, string name)
    {
        var rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = name
        };
        rt.Create();
        return rt;
    }

    static void ClearRt(RenderTexture rt)
    {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = prev;
    }

    static void ReleaseRt(ref RenderTexture rt)
    {
        if (rt == null)
            return;
        rt.Release();
        UnityEngine.Object.Destroy(rt);
        rt = null;
    }

    void ShowOnQuad(Texture tex)
    {
        if (_quad == null || tex == null)
            return;
        if (_paperBlock == null)
            _paperBlock = new MaterialPropertyBlock();
        _quad.GetPropertyBlock(_paperBlock);
        _paperBlock.SetTexture("_MainTex", tex);
        _paperBlock.SetVector(BleedId, _material != null ? _material.GetVector(BleedId) : Vector4.zero);
        _paperBlock.SetFloat(CutWhiteId, _imgCutWhite ? 1f : 0f);
        _paperBlock.SetFloat(CutBlackId, _imgCutBlack ? 1f : 0f);
        _paperBlock.SetFloat(CutThresholdId, _imgWhiteLevel);
        _paperBlock.SetFloat(CutBlackLevelId, _imgBlackLevel);
        _paperBlock.SetColor(PaperId, _paper);
        _quad.SetPropertyBlock(_paperBlock);
    }

    void SetOverflow(bool marginOnly, float inset)
    {
        if (_material != null)
        {
            _material.SetFloat(MarginOnlyId, marginOnly ? 1f : 0f);
            _material.SetFloat(ImageInsetId, inset);
        }

        if (_quad == null)
            return;
        if (_paperBlock == null)
            _paperBlock = new MaterialPropertyBlock();
        _quad.GetPropertyBlock(_paperBlock);
        _paperBlock.SetFloat(MarginOnlyId, marginOnly ? 1f : 0f);
        _paperBlock.SetFloat(ImageInsetId, inset);
        _quad.SetPropertyBlock(_paperBlock);
    }

    void ApplyStageMotion()
    {
        if (_quad == null)
            return;

        FitToScreen();
        float dolly = 0f;
        if (bandRack != null)
        {
            for (int i = 0; i < _drawLayers.Count; i++)
            {
                EffectLayer layer = _drawLayers[i];
                if (layer.effectId != "camera" || !LayerLive(layer))
                    continue;
                dolly += bandRack.GetLayerDrive(layer.id) * Mathf.Max(0f, layer.intensity);
            }
        }
        ExtrudeAmount(out float lightDepth, out float darkDepth, out float splitLight, out float splitDark);

        float zoom = Mathf.Lerp(1f, 1.7f, Mathf.Clamp01(dolly));
        Vector3 scale = _quad.transform.localScale;
        float sx = scale.x * zoom;
        float sy = scale.y * zoom;
        // Keep Z at 1. Depth is applied in the point shader at the picture's
        // on-screen size, so scatter cannot flatten it.
        _quad.transform.localScale = new Vector3(sx, sy, 1f);
        float picture = (Mathf.Abs(sx) + Mathf.Abs(sy)) * 0.5f;

        if (_points != null)
            _points.SetDepth(lightDepth, darkDepth, splitLight, splitDark, picture);
        PlaceOnStage();
        ApplyObjectMove();
        ApplyCameraOrbit();
    }

    void PlaceOnStage()
    {
        if (_quad == null)
            return;
        Camera cam = Camera.main;
        if (cam == null)
            return;
        float viewH = cam.orthographic ? cam.orthographicSize * 2f : 10f;
        float viewW = viewH * cam.aspect;
        Vector3 scale = _quad.transform.localScale;
        float slackX = Mathf.Max(0f, (viewW - Mathf.Abs(scale.x)) * 0.5f);
        float slackY = Mathf.Max(0f, (viewH - Mathf.Abs(scale.y)) * 0.5f);
        _quad.transform.position = new Vector3(
            Mathf.Clamp(_placeX, -1f, 1f) * slackX,
            Mathf.Clamp(_placeY, -1f, 1f) * slackY,
            0f);
    }

    void ExtrudeAmount(out float light, out float dark, out float splitLight, out float splitDark)
    {
        light = 0f;
        dark = 0f;
        splitLight = 0f;
        splitDark = 0f;
        for (int i = 0; i < _drawLayers.Count; i++)
        {
            EffectLayer layer = _drawLayers[i];
            if (layer.effectId != "extrude" || !layer.enabled)
                continue;

            float amt;
            if (layer.extrudeStatic)
                amt = Mathf.Max(0f, layer.intensity);
            else if (bandRack != null && LayerLive(layer))
                amt = bandRack.GetLayerDrive(layer.id) * Mathf.Max(0f, layer.intensity);
            else
                continue;

            if (amt <= 0.001f)
                continue;
            if (layer.extrudeSplit)
            {
                if (layer.extrudeDark)
                    splitDark += amt;
                else
                    splitLight += amt;
                continue;
            }
            if (layer.extrudeIn)
                amt = -amt;
            if (layer.extrudeDark)
                dark += amt;
            else
                light += amt;
        }
    }

    void ApplyCameraOrbit()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;
        Quaternion spin = Quaternion.Euler(0f, _orbitYaw, 0f) * Quaternion.Euler(_orbitPitch, 0f, 0f);
        cam.transform.position = spin * new Vector3(0f, 0f, -10f);
        cam.transform.LookAt(Vector3.zero, Vector3.up);
    }

    // The same swing as dragging the picture, on this object alone.
    // Turning the shared camera would carry every other object with it.
    void ApplyObjectMove()
    {
        if (_quad == null)
            return;
        MoveAngles(out float yaw, out float pitch);
        Quaternion spin = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f);
        Quaternion turn = Quaternion.Inverse(spin);
        _quad.transform.rotation = turn;
        _quad.transform.position = turn * _quad.transform.position;
    }

    // Horizontal only swings left and right. Both axes travel the circle.
    void MoveAngles(out float yaw, out float pitch)
    {
        yaw = 0f;
        pitch = 0f;
        const float turnsAtFullSpeed = 0.55f;
        if (_drawLayers == null)
            return;
        for (int i = 0; i < _drawLayers.Count; i++)
        {
            EffectLayer layer = _drawLayers[i];
            if (layer == null || layer.effectId != "move" || !layer.enabled)
                continue;
            float speed = Mathf.Clamp01(layer.intensity);
            if (speed < 0.001f)
                continue;
            float phase = Time.time * speed * turnsAtFullSpeed * Mathf.PI * 2f;
            yaw += Mathf.Sin(phase) * Mathf.Max(0f, layer.panX);
            pitch += Mathf.Cos(phase) * Mathf.Max(0f, layer.panY);
        }
    }

    ImagePointScatter EnsureScatter()
    {
        if (_points != null)
            return _points;
        var host = new GameObject("ImagePointHost");
        host.transform.SetParent(transform, false);
        _points = host.AddComponent<ImagePointScatter>();
        return _points;
    }

    void SetBleed(float bleed)
    {
        if (_material == null)
            return;
        _material.SetVector(BleedId, new Vector4(bleed, bleed, 0f, 0f));
    }

    void UpdatePointScatter(Texture composited, float canvasBleed)
    {
        EffectLayer fx = null;
        EffectLayer pictured = null;
        for (int i = 0; i < _drawLayers.Count; i++)
        {
            EffectLayer layer = _drawLayers[i];
            if (layer.effectId != "points" || !layer.enabled)
                continue;
            if (!string.IsNullOrEmpty(layer.mediaPath))
                pictured = layer;
            if (layer.pointsFree || LayerLive(layer))
                fx = layer;
        }
        if (fx == null)
            fx = pictured;

        EffectLayer snap = null;
        for (int i = 0; i < _drawLayers.Count; i++)
        {
            EffectLayer layer = _drawLayers[i];
            if (layer.effectId == "snap" && layer.enabled)
                snap = layer;
        }

        bool free = fx != null && fx.pointsFree;
        bool snapping = snap != null;
        bool on = fx != null && _quad != null;
        _pointScatter = on && bandRack != null && LayerLive(fx)
            ? bandRack.GetLayerDrive(fx.id) * Mathf.Max(0f, fx.intensity)
            : 0f;
        ExtrudeAmount(out float lightDepth, out float darkDepth, out float splitLight, out float splitDark);
        bool volume = Mathf.Abs(lightDepth) + Mathf.Abs(darkDepth) + Mathf.Abs(splitLight) + Mathf.Abs(splitDark) > 0.001f;

        bool showPoints = on || volume || snapping || _pointScatter > 0.02f;
        EffectLayer grain = fx != null ? fx : snap;
        if (grain != null && string.IsNullOrEmpty(grain.mediaPath))
        {
            if (fx != null && !string.IsNullOrEmpty(fx.mediaPath))
                grain = fx;
            else if (snap != null && !string.IsNullOrEmpty(snap.mediaPath))
                grain = snap;
        }
        Texture colorTex = composited;
        Texture shape = null;
        Color32[] shapePx = null;
        if (grain != null && TryLayerStill(grain.mediaPath, out Texture2D still, out Color32[] stillPx))
        {
            colorTex = still;
            shape = still;
            shapePx = stillPx;
        }
        if (showPoints)
            EnsureScatter().Rebuild(this, shape, shapePx, StillStamp(grain));
        bool drawPoints = showPoints && _points != null && _points.HasPoints;
        float hold = on && bandRack != null ? bandRack.GetLayerHold(fx.id) : 0f;
        bool raw = shape != null;
        if (_points != null)
        {
            _points.SetLive(
                drawPoints,
                _pointScatter,
                hold,
                _quad,
                colorTex,
                _paper);
            _points.SetOpacity(_pictureOpacity);
            _points.SetCanvas(raw ? 0f : canvasBleed);
            // A composited frame is already keyed. A layer still still needs the cut.
            bool prekeyed = !raw && canvasBleed > 0.001f;
            bool cutW = _imgCutWhite;
            bool cutB = _imgCutBlack;
            float cutWL = _imgWhiteLevel;
            float cutBL = _imgBlackLevel;
            if (raw && grain != null)
            {
                ImageCut.Resolve(grain.cutWhite, grain.cutBlack, grain.whiteCut, grain.blackCut, grain.cutAuto, BackdropColor(),
                    out cutW, out cutB, out cutWL, out cutBL);
            }
            _points.SetCut(prekeyed ? false : cutW, prekeyed ? false : cutB, cutWL, cutBL);
            CollectStackMotion(
                out float meltPre, out float holdPre,
                out float meltMid, out float holdMid,
                out float meltPost, out float holdPost,
                out float slicePre, out float sliceMid, out float slicePost);
            GrainOrder(out _, out _, out bool pointsFirst);
            _points.SetStackMotion(
                meltPre, holdPre, meltMid, holdMid, meltPost, holdPost,
                slicePre, sliceMid, slicePost, pointsFirst);
            float flyDrive = 0f;
            float flyDecay = 0.4f;
            if (free && bandRack != null)
            {
                flyDrive = bandRack.GetLayerDrive(fx.id);
                var bands = bandRack.Bands;
                for (int i = 0; i < bands.Count; i++)
                {
                    AudioBandBinding band = bands[i];
                    if (band == null || !band.Drives(fx.id))
                        continue;
                    flyDecay = band.decay;
                    break;
                }
            }
            _points.SetFreeFlight(free && drawPoints, fx != null ? fx.intensity : 0f, flyDrive, flyDecay);
            _points.SetSnap(
                snapping && drawPoints,
                snap != null ? snap.snapAngle : 0f,
                snap != null ? snap.intensity : 1f,
                snap != null ? snap.snapSpeed : 0.45f,
                snap == null || snap.snapReturn,
                snap != null ? snap.snapEdge : 0f,
                snap != null ? snap.snapHold : 0f);
        }

        // Points cover the picture. The quad stays up only to draw drips past its edge.
        bool drips = drawPoints && canvasBleed > 0.001f;
        SetOverflow(drips, drips ? canvasBleed : 0f);
        if (_quad != null)
            _quad.enabled = !drawPoints || drips;
    }

    void ApplyObjects()
    {
        if (_objects.Count == 0)
            AddObject("picture");
        EnsureBackdrop();

        var alive = new HashSet<int>();
        bool claimedQuad = false;
        for (int i = 0; i < _objects.Count; i++)
        {
            VisualObject obj = _objects[i];
            alive.Add(obj.id);
            int queue = (int)UnityEngine.Rendering.RenderQueue.Transparent + i * 10;
            if (obj.kind == "backdrop")
            {
                DriveBackdrop(obj, queue);
                continue;
            }
            if (obj.kind == "shell")
            {
                DriveShell(obj, EnsureShell(obj), queue);
                continue;
            }
            if (obj.kind == "flow")
            {
                DriveFlow(obj, EnsureFlow(obj), queue);
                continue;
            }
            PictureRig rig = EnsureRig(obj);
            if (obj.kind == "text" && !BakeText(obj, rig))
            {
                if (rig.quad != null)
                    rig.quad.enabled = false;
                continue;
            }

            if (rig.quad == null || rig.material == null)
                continue;
            claimedQuad = true;
            BindRig(rig);
            _drawLayers = obj.layers ?? new List<EffectLayer>();
            float shown = HideOf(obj);
            _pictureOpacity = obj.enabled ? Mathf.Clamp01(obj.opacity) * shown : 0f;
            if (!obj.enabled || shown <= 0.001f)
            {
                if (_quad != null)
                    _quad.enabled = false;
                if (_points != null)
                    _points.SetLive(false, 0f, 0f, _quad, null, _paper);
                StoreRig(rig);
                continue;
            }

            PreparePicture(obj, rig);
            Texture src = _drawSource;
            if (src == null)
            {
                if (_quad != null)
                    _quad.enabled = false;
                StoreRig(rig);
                continue;
            }

            _cutObject = obj;
            PushImageCut(null);
            ApplyEffectSets();
            if (_material != null)
                _material.renderQueue = queue;
            if (_points != null)
                _points.SetQueue(queue + 5);
            StoreRig(rig);
        }

        if (!claimedQuad && _quad != null && !RigOwns(_quad))
            _quad.enabled = false;
        PruneHosts(alive);
    }

    void DriveBackdrop(VisualObject obj, int queue)
    {
        BackdropHost host = EnsureBackdropHost(obj);
        if (host.quad == null || host.material == null)
            return;
        Color baseColor = obj.color.a < 0.01f ? Color.black : obj.color;
        baseColor.a = 1f;
        float mix = 0f;
        Color flash = Color.white;
        if (obj.layers != null)
        {
            for (int i = 0; i < obj.layers.Count; i++)
            {
                EffectLayer layer = obj.layers[i];
                if (layer == null || layer.effectId != "blink" || !layer.enabled || !LayerLive(layer))
                    continue;
                float drive = bandRack.GetLayerDrive(layer.id) * Mathf.Clamp01(layer.intensity);
                drive = GateBlink(layer, drive);
                if (drive <= mix)
                    continue;
                mix = drive;
                flash = layer.blinkColor.a < 0.01f ? Color.white : layer.blinkColor;
            }
        }
        Color shown = Color.Lerp(baseColor, flash, Mathf.Clamp01(mix));
        shown.a = obj.enabled ? Mathf.Clamp01(obj.opacity) : 0f;
        host.material.SetColor("_Color", shown);
        host.material.renderQueue = queue;
        host.quad.enabled = shown.a > 0.001f;
        Camera cam = Camera.main;
        if (cam == null)
            return;
        cam.backgroundColor = baseColor;
        float viewH = cam.orthographic ? cam.orthographicSize * 2f : 10f;
        float viewW = viewH * cam.aspect;
        Transform plate = host.quad.transform;
        plate.SetParent(cam.transform, false);
        plate.localPosition = new Vector3(0f, 0f, 8f);
        plate.localRotation = Quaternion.identity;
        plate.localScale = new Vector3(viewW, viewH, 1f);
    }

    float GateBlink(EffectLayer layer, float drive)
    {
        bool hot = drive > 0.001f && layer.blinkSpan > 0.001f;
        if (!hot)
        {
            _blinkOpen.Remove(layer.id);
            return drive;
        }
        _blinkOpen.TryGetValue(layer.id, out float openFor);
        float shown = BlinkPulse.Lit(layer.blinkSpan, openFor) ? drive : 0f;
        _blinkOpen[layer.id] = openFor + Time.deltaTime;
        return shown;
    }

    BackdropHost EnsureBackdropHost(VisualObject obj)
    {
        if (_backdrops.TryGetValue(obj.id, out BackdropHost host) && host.quad != null)
            return host;
        Shader shader = Shader.Find("DropGlitch/SolidColor");
        var material = shader != null ? new Material(shader) : new Material(Shader.Find("Sprites/Default"));
        material.name = "Backdrop";
        var go = new GameObject("Backdrop");
        var filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = BackdropMesh();
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = material;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        rend.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        host = new BackdropHost { quad = rend, material = material };
        _backdrops[obj.id] = host;
        return host;
    }

    Mesh BackdropMesh()
    {
        if (_backdropMesh != null)
            return _backdropMesh;
        _backdropMesh = new Mesh { name = "BackdropPlate" };
        _backdropMesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f)
        };
        _backdropMesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };
        _backdropMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        _backdropMesh.RecalculateBounds();
        return _backdropMesh;
    }

    // Sketch. The list is folded into a few numbers. Layer order is not a pipeline.
    void DriveShell(VisualObject obj, ShellField shell, int queue)
    {
        float lobe = 0.38f;
        float spin = 0.16f;
        bool spinSet = false;
        float scale = 1f;
        float scatter = 0f;
        float grain = 0.12f;
        List<EffectLayer> layers = obj.layers;
        if (layers != null)
        {
            for (int i = 0; i < layers.Count; i++)
            {
                EffectLayer layer = layers[i];
                if (layer == null || !layer.enabled)
                    continue;
                bool live = LayerLive(layer);
                float drive = live && bandRack != null
                    ? bandRack.GetLayerDrive(layer.id) * Mathf.Max(0f, layer.intensity)
                    : 0f;
                switch (layer.effectId)
                {
                    case "extrude":
                        if (layer.extrudeStatic)
                            lobe += Mathf.Max(0f, layer.intensity);
                        else if (live)
                            lobe += drive;
                        break;
                    case "move":
                        spin = 0.05f + Mathf.Clamp01(layer.intensity) * 1.1f;
                        spinSet = true;
                        break;
                    case "camera":
                        if (live)
                            scale = Mathf.Lerp(1f, 1.85f, Mathf.Clamp01(drive));
                        break;
                    case "points":
                        if (layer.pointsFree)
                            scatter = Mathf.Max(scatter, layer.intensity);
                        else if (live)
                            scatter = Mathf.Max(scatter, drive);
                        break;
                    case "noise":
                        if (live)
                            grain = Mathf.Max(grain, drive);
                        break;
                }
            }
        }
        if (!spinSet)
            spin = 0.16f;
        shell.SetQueue(queue);
        float shown = HideOf(obj);
        shell.Apply(obj.enabled, obj.opacity * shown, lobe, spin, scale, scatter, grain);
    }

    // Sketch. The list is summed into force, turbulence, melt and gain. Order is ignored.
    void DriveFlow(VisualObject obj, FlowField flow, int queue)
    {
        float force = 0.42f;
        float turb = 0.7f;
        float melt = 0f;
        float gain = 1f;
        List<EffectLayer> layers = obj.layers;
        if (layers != null)
        {
            for (int i = 0; i < layers.Count; i++)
            {
                EffectLayer layer = layers[i];
                if (layer == null || !layer.enabled || !LayerLive(layer) || bandRack == null)
                    continue;
                float drive = bandRack.GetLayerDrive(layer.id) * Mathf.Max(0f, layer.intensity);
                switch (layer.effectId)
                {
                    case "noise":
                        force += drive;
                        break;
                    case "wave":
                        turb += drive * 1.2f;
                        break;
                    case "melt":
                        melt += drive;
                        break;
                    case "grade":
                        gain += drive;
                        break;
                }
            }
        }
        flow.SetQueue(queue);
        float shown = HideOf(obj);
        flow.Apply(obj.enabled, obj.opacity * shown, force, turb, melt, gain);
    }

    bool BakeText(VisualObject obj, PictureRig rig)
    {
        if (obj == null || rig == null || string.IsNullOrWhiteSpace(obj.text))
            return false;
        string own = TypeShelf.OwnPath(obj.fontId);
        Font font = own == null ? TypeShelf.Resolve(obj.fontId) : null;
        bool darkInk = _paper.grayscale > 0.5f;
        string face = own != null ? own : (font != null ? font.name : "");
        string stamp = face + "\n" + UiText.Code + "\n" + obj.text + "\n" + (darkInk ? "k" : "w");
        if (rig.rasterStamp == stamp && rig.still != null)
        {
            if (rig.material != null && rig.material.mainTexture != rig.still)
                rig.material.mainTexture = rig.still;
            return true;
        }
        if (own != null && rig.rasterStamp == "fail\n" + stamp)
            return false;
        Color ink = darkInk ? new Color(0.14f, 0.14f, 0.14f, 1f) : Color.white;
        Texture2D tex;
        Color32[] pixels;
        float aspect;
        bool baked = own != null
            ? TextRaster.BakeFile(own, UiText.Font, obj.text, ink, TextRaster.StageSize, -1, out tex, out pixels, out aspect)
            : TextRaster.Bake(font, UiText.Font, obj.text, ink, out tex, out pixels, out aspect);
        if (!baked)
        {
            if (own != null)
                rig.rasterStamp = "fail\n" + stamp;
            return false;
        }
        if (rig.still != null && rig.still != _stillTexture)
            Destroy(rig.still);
        rig.still = tex;
        rig.pixels = pixels;
        rig.aspect = aspect;
        rig.rasterStamp = stamp;
        if (rig.material != null)
            rig.material.mainTexture = tex;
        _sourceSerial++;
        return true;
    }

    float HideOf(VisualObject obj)
    {
        return HideGate.Combine(obj != null ? obj.layers : null, LayerBound, LayerDrive, FindLayer);
    }

    bool LayerBound(int layerId)
    {
        return bandRack != null && bandRack.IsLayerBound(layerId);
    }

    float LayerDrive(int layerId)
    {
        return bandRack != null ? bandRack.GetLayerDrive(layerId) : 0f;
    }

    EffectLayer FindLayer(int layerId)
    {
        VisualObject owner = OwnerOf(layerId);
        if (owner == null || owner.layers == null)
            return null;
        for (int i = 0; i < owner.layers.Count; i++)
            if (owner.layers[i] != null && owner.layers[i].id == layerId)
                return owner.layers[i];
        return null;
    }

    ShellField EnsureShell(VisualObject obj)
    {
        if (_shells.TryGetValue(obj.id, out ShellField shell) && shell != null)
            return shell;
        var go = new GameObject("SphereLayer");
        go.transform.SetParent(transform, false);
        shell = go.AddComponent<ShellField>();
        _shells[obj.id] = shell;
        return shell;
    }

    FlowField EnsureFlow(VisualObject obj)
    {
        if (_flows.TryGetValue(obj.id, out FlowField flow) && flow != null)
            return flow;
        var go = new GameObject("FlowLayer");
        go.transform.SetParent(transform, false);
        flow = go.AddComponent<FlowField>();
        _flows[obj.id] = flow;
        return flow;
    }

    PictureRig EnsureRig(VisualObject obj)
    {
        if (_rigs.TryGetValue(obj.id, out PictureRig have) && have.quad != null)
            return have;

        var rig = new PictureRig();
        bool canAdopt = _quad != null && _material != null && !RigOwns(_quad);
        if (canAdopt)
        {
            rig.material = _material;
            rig.quad = _quad;
            rig.points = _points;
            rig.ping = _ping;
            rig.pong = _pong;
            rig.paperBlock = _paperBlock;
            rig.adopted = true;
        }
        else
        {
            if (_material == null)
                EnsureMaterial();
            if (_material == null)
            {
                _rigs[obj.id] = rig;
                return rig;
            }
            rig.material = new Material(_material) { name = "PictureMat" + obj.id };
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "PictureLayer";
            go.transform.SetParent(transform, false);
            Destroy(go.GetComponent<Collider>());
            rig.quad = go.GetComponent<MeshRenderer>();
            rig.quad.sharedMaterial = rig.material;
            BindRig(rig);
            ExpandQuadMesh();
            if (_objects.Count > 0)
            {
                for (int i = 0; i < _objects.Count; i++)
                {
                    if (!_rigs.TryGetValue(_objects[i].id, out PictureRig other) || other.quad == null || other.quad == rig.quad)
                        continue;
                    rig.quad.transform.localScale = other.quad.transform.localScale;
                    break;
                }
            }
        }
        _rigs[obj.id] = rig;
        return rig;
    }

    bool RigOwns(MeshRenderer quad)
    {
        foreach (PictureRig rig in _rigs.Values)
            if (rig.quad == quad)
                return true;
        return false;
    }

    void BindPrimaryPicture()
    {
        for (int i = 0; i < _objects.Count; i++)
        {
            if (_objects[i].kind != "picture")
                continue;
            if (_rigs.TryGetValue(_objects[i].id, out PictureRig rig) && rig.quad != null)
            {
                BindRig(rig);
                return;
            }
        }
    }

    void BindRig(PictureRig rig)
    {
        _material = rig.material;
        _quad = rig.quad;
        _points = rig.points;
        _ping = rig.ping;
        _pong = rig.pong;
        _paperBlock = rig.paperBlock;
        _pointScatter = rig.pointScatter;
    }

    void StoreRig(PictureRig rig)
    {
        rig.material = _material;
        rig.quad = _quad;
        rig.points = _points;
        rig.ping = _ping;
        rig.pong = _pong;
        rig.paperBlock = _paperBlock;
        rig.pointScatter = _pointScatter;
    }

    void DestroyHost(VisualObject obj)
    {
        if (_rigs.TryGetValue(obj.id, out PictureRig rig))
        {
            bool clearPing = _ping == rig.ping;
            bool clearPong = _pong == rig.pong;
            ReleaseRt(ref rig.ping);
            ReleaseRt(ref rig.pong);
            if (clearPing)
                _ping = null;
            if (clearPong)
                _pong = null;
            if (rig.adopted)
            {
                if (_quad == rig.quad)
                    _quad = null;
                if (_points == rig.points)
                    _points = null;
            }
            else if (rig.material != null)
            {
                Destroy(rig.material);
            }
            if (rig.still != null && rig.still != _stillTexture)
                Destroy(rig.still);
            if (rig.quad != null)
                Destroy(rig.quad.gameObject);
            _rigs.Remove(obj.id);
        }
        if (_shells.TryGetValue(obj.id, out ShellField shell) && shell != null)
        {
            Destroy(shell.gameObject);
            _shells.Remove(obj.id);
        }
        if (_flows.TryGetValue(obj.id, out FlowField flow) && flow != null)
        {
            Destroy(flow.gameObject);
            _flows.Remove(obj.id);
        }
        if (_backdrops.TryGetValue(obj.id, out BackdropHost plate))
        {
            if (plate.quad != null)
                Destroy(plate.quad.gameObject);
            if (plate.material != null)
                Destroy(plate.material);
            _backdrops.Remove(obj.id);
        }
    }

    void PruneHosts(HashSet<int> alive)
    {
        var stale = new List<int>();
        foreach (int id in _rigs.Keys)
            if (!alive.Contains(id))
                stale.Add(id);
        foreach (int id in _shells.Keys)
            if (!alive.Contains(id) && !stale.Contains(id))
                stale.Add(id);
        foreach (int id in _flows.Keys)
            if (!alive.Contains(id) && !stale.Contains(id))
                stale.Add(id);
        foreach (int id in _backdrops.Keys)
            if (!alive.Contains(id) && !stale.Contains(id))
                stale.Add(id);
        for (int i = 0; i < stale.Count; i++)
        {
            var ghost = new VisualObject { id = stale[i] };
            DestroyHost(ghost);
        }
    }

    void OnDestroy()
    {
        StopVideo();
        if (_stillTexture != null)
            Destroy(_stillTexture);
        if (_videoRt != null)
            Destroy(_videoRt);
        for (int i = _objects.Count - 1; i >= 0; i--)
            DestroyHost(_objects[i]);
        if (_material != null)
            Destroy(_material);
        ReleaseLayerStills();
        ReleaseRt(ref _ping);
        ReleaseRt(ref _pong);
    }

    sealed class BackdropHost
    {
        public MeshRenderer quad;
        public Material material;
    }

    sealed class CachedStill
    {
        public Texture2D tex;
        public Color32[] pixels;
    }

    sealed class PictureRig
    {
        public Material material;
        public MeshRenderer quad;
        public MaterialPropertyBlock paperBlock;
        public ImagePointScatter points;
        public RenderTexture ping;
        public RenderTexture pong;
        public float pointScatter;
        public bool adopted;
        public Texture2D still;
        public Color32[] pixels;
        public float aspect = 1f;
        public string rasterStamp;
    }
}
