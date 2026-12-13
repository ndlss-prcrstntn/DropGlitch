using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Stage on top (80%), control dock along the bottom (20%).
/// Performance mode hides the dock and fills the screen (Esc back).
/// </summary>
public class DropGlitchAppUI : MonoBehaviour
{
    public enum AppMode { Settings, Performance }
    enum DragKind { None, Move, ResizeLeft, ResizeRight, Paint, Gate }

    const float SpectrumCurve = 0.65f;

    const float StageFraction = 0.8f;
    const float DockPad = 10f;
    const float DeckPad = 8f;
    const float StackPad = 8f;

    static readonly Color ColBg = Hex(0x0C0C0E);
    static readonly Color ColPanel = Hex(0x161618);
    static readonly Color ColPanel2 = Hex(0x1C1C1F);
    static readonly Color ColStroke = Hex(0x2A2A2E);
    static readonly Color ColText = Hex(0xF2F2F4);
    static readonly Color ColMuted = Hex(0x9A9AA2);
    static readonly Color ColAccent = Hex(0xE02048);
    static readonly Color ColLive = Hex(0x3DDC6A);
    static readonly Color ColEq = Hex(0xE8E8EC);
    static readonly Color ColEqPeak = Hex(0xFF4D6D);
    static readonly Color ColSpectrumBg = Hex(0x080809);

    BassGlitchVideo _video;
    AudioSpectrumAnalyzer _analyzer;
    ExternalLevelsReader _external;
    FrequencyBarVisualizer _visualizer;
    AudioBandRack _rack;

    AppMode _mode = AppMode.Settings;
    readonly List<string> _library = new List<string>();
    string _status = "";
    int _selectedMedia = -1;
    int _selectedBand;
    readonly HashSet<int> _freqHideObjects = new HashSet<int>();
    readonly HashSet<int> _freqHideLayers = new HashSet<int>();
    int _openObject;
    int _selectedObject;
    int _openLayer = -1;
    int _selectedLayer = -1;
    bool _pickingLayer;
    bool _pickingHide;
    int _hideHostId;
    float _hideListScroll = -1f;
    bool _pickingObject;
    bool _pickingFont;
    bool _fontOwn;
    Vector2 _fontScroll;
    const float TextFitHeight = 194f;
    bool _editingWords;
    const string WordsControl = "object-words";
    int _objectDrag = -1;
    bool _objectDragging;
    float _objectGrab;
    Vector2 _objectPress;
    float _stackOrigin;
    int _layerDrag = -1;
    bool _layerDragging;
    float _layerGrab;
    Vector2 _layerPress;
    int _confirmObjectId = -1;
    int _namingObjectId = -1;
    string _presetDraft = "";
    bool _presetFocus;
    const string PresetControl = "preset-name";
    const string PresetExt = ".dropobject";
    string _galleryDrag;
    int _galleryDragHot;
    Vector2 _galleryDragScroll;
    Vector2 _guiOrigin;
    int _pickObjectId;
    int _pickLayerId;
    readonly List<LayerDrop> _layerDrops = new List<LayerDrop>();
    readonly List<PresetCard> _presets = new List<PresetCard>();
    bool _galleryOpen;
    bool _galleryHot;
    bool _projectMenu;
    bool _settingsMenu;
    string _projectPath;
    Vector2 _galleryScroll;
    Rect _galleryRect;
    Rect _projectMenuRect;
    Rect _projectButtonRect;
    Rect _settingsMenuRect;
    Rect _settingsButtonRect;
    Font _uiFont;
    readonly List<string> _gallery = new List<string>();
    readonly List<string> _thumbWait = new List<string>();
    readonly List<string> _dropped = new List<string>();
    readonly Dictionary<string, Texture2D> _thumbs = new Dictionary<string, Texture2D>();
    readonly List<string> _thumbFail = new List<string>();
    Rect _listRect;
    Rect _glClip;
    bool _glClipOn;
    float _listScroll;
    float _scrollerGrab = -1f;
    int _scrollerId;
    int _listReveal = -2;
    Rect _plotScreen;
    Material _lineMat;
    bool _whitePaper;
    bool _cutWhite;
    bool _cutBlack;
    float _cutThreshold = 0.77f;
    float _lastStageClick;
    bool _orbitDragging;
    bool _orbitMoved;
    bool _spectrumMoved;
    int _objectDragFrom = -1;
    int _objectInsert = -1;
    int _layerDragFrom = -1;
    string _knob;
    float _knobValue;
    float _zoomLogIn = -1f;
    bool _sessionReady;
    float _sessionSaveIn;
    Vector2 _orbitLast;
    Resolution _windowedRes;

    DragKind _drag;
    int _dragBand = -1;
    float _paintStart;
    Rect _spectrumScreen; // window-space for hit testing
    float _spectrumLabelH = 16f;
    float[] _peakHold;

    GUIStyle _h2;
    GUIStyle _body;
    GUIStyle _mono;
    GUIStyle _btnSm;
    GUIStyle _clip;
    GUIStyle _fpsStyle;
    bool _stylesReady;
    float _fps = 60f;

    void Awake()
    {
        UiText.Load();
    }

    public AppMode Mode => _mode;
    public bool IsPerformance => _mode == AppMode.Performance;

    public void Bind(
        BassGlitchVideo video,
        AudioSpectrumAnalyzer analyzer,
        ExternalLevelsReader external,
        FrequencyBarVisualizer visualizer,
        AudioBandRack rack)
    {
        _video = video;
        _analyzer = analyzer;
        _external = external;
        _visualizer = visualizer;
        _rack = rack;
        RefreshLibrary();
        EnterSettings(keepFullscreen: true);
        RestoreSession();
#if !UNITY_EDITOR
        EnterFullscreen();
#endif
        SessionLog.Action("интерфейс готов");
    }

    void RestoreSession()
    {
        _sessionReady = false;
        SessionLog.Action("восстановление сессии");
        DropGlitchSession session = DropGlitchSession.TryRead();
        if (session != null && _video != null)
        {
            ApplySession(session);
            if (!string.IsNullOrEmpty(session.projectPath) && File.Exists(session.projectPath))
            {
                _projectPath = session.projectPath;
                WriteLastProject(_projectPath);
                SessionLog.Action("проект сессии  " + Path.GetFileName(_projectPath));
            }
        }
        else
        {
            string last = ReadLastProject();
            if (!string.IsNullOrEmpty(last))
                TryOpenProject(last, false);
        }

        RefreshGallery();
        _sessionReady = true;
        _sessionSaveIn = 4f;
    }

    void ApplySession(DropGlitchSession session)
    {
        if (session == null || _video == null)
            return;
        if (!string.IsNullOrEmpty(session.mediaPath) && File.Exists(session.mediaPath))
            _video.LoadMedia(session.mediaPath);
        _video.ReadSession(session);
        if (_rack != null)
            _rack.ImportBands(session.bands);
        _cutWhite = session.cutWhite;
        _cutBlack = session.cutBlack;
        _whitePaper = session.whitePaper;
        _cutThreshold = Mathf.Clamp(session.cutThreshold <= 0f ? 0.77f : session.cutThreshold, 0.5f, 0.98f);
        _openObject = 0;
        _selectedObject = 0;
        _openLayer = -1;
        _selectedLayer = -1;
        RefreshLibrary();
    }

    void SaveSession()
    {
        if (!_sessionReady || _video == null)
            return;

        var session = new DropGlitchSession
        {
            cutWhite = _cutWhite,
            cutBlack = _cutBlack,
            whitePaper = _whitePaper,
            cutThreshold = _cutThreshold,
            projectPath = _projectPath
        };
        _video.WriteSession(session);
        if (_rack != null)
            session.bands = _rack.ExportBands();
        session.Write();
        if (string.IsNullOrEmpty(_projectPath))
            return;
        try
        {
            string folder = Path.GetDirectoryName(_projectPath);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);
            File.WriteAllText(_projectPath, JsonUtility.ToJson(session, true));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("DropGlitch: не удалось записать проект. " + e.Message);
        }
    }

    void OnApplicationQuit()
    {
        SaveSession();
    }

    public void RefreshLibrary()
    {
        _library.Clear();
        AddFolder(Application.streamingAssetsPath);
        AddFolder(GalleryFolder());
        string userMedia = Path.Combine(Application.persistentDataPath, "Media");
        NativeFilePicker.EnsureMediaFolder(userMedia);
        AddFolder(userMedia);
        string projectMedia = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Media");
        if (Directory.Exists(projectMedia))
            AddFolder(projectMedia);

        if (_video != null && !string.IsNullOrEmpty(_video.CurrentPath))
        {
            _selectedMedia = _library.FindIndex(p =>
                string.Equals(p, _video.CurrentPath, System.StringComparison.OrdinalIgnoreCase));
        }
    }

    void AddFolder(string folder)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
        string[] files;
        try { files = Directory.GetFiles(folder); }
        catch { return; }

        for (int i = 0; i < files.Length; i++)
        {
            string ext = Path.GetExtension(files[i]).ToLowerInvariant();
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".gif" &&
                ext != ".webp" && ext != ".mp4" && ext != ".mov" && ext != ".webm" && ext != ".m4v")
                continue;
            string full = Path.GetFullPath(files[i]);
            if (!_library.Exists(p => string.Equals(p, full, System.StringComparison.OrdinalIgnoreCase)))
                _library.Add(full);
        }
    }

    public void EnterSettings(bool keepFullscreen)
    {
        _mode = AppMode.Settings;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        if (!keepFullscreen && Screen.fullScreen)
        {
            Screen.fullScreen = false;
            if (_windowedRes.width > 0)
                Screen.SetResolution(_windowedRes.width, _windowedRes.height, false);
        }
        if (_visualizer != null) _visualizer.SetOverlayVisible(false);
        RefreshLibrary();
        SessionLog.Action("режим настроек");
    }

    public void EnterFullscreen()
    {
        Resolution res = Screen.currentResolution;
        Screen.SetResolution(res.width, res.height, FullScreenMode.FullScreenWindow);
        SessionLog.Action("окно на весь экран");
    }

    public void EnterPerformance()
    {
        if (_video == null || !_video.HasMedia)
        {
            _status = UiText.T("pick_media_first");
            SessionLog.Action("полный экран отменён: нет медиафайла");
            return;
        }

        _mode = AppMode.Performance;
        if (!Screen.fullScreen)
        {
            _windowedRes = new Resolution
            {
                width = Screen.width,
                height = Screen.height,
                refreshRate = Screen.currentResolution.refreshRate
            };
        }
        Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
        Screen.fullScreen = true;
        Cursor.visible = false;
        if (_visualizer != null) _visualizer.SetOverlayVisible(false);
        if (_video != null) _video.FitToScreen();
        _status = "";
        SessionLog.Action("полный экран");
    }

    void Update()
    {
        UiText.Load();
        if (!UiText.Chosen)
            return;
        WindowsFileDrop.Install();
        WindowsFileDrop.Poll(_dropped);
        if (_dropped.Count > 0)
        {
            int added = ImportDropped(_dropped);
            _dropped.Clear();
            if (added > 0)
            {
                _galleryOpen = true;
                _status = added == 1 ? UiText.T("in_gallery") : UiText.F("gallery_count", added);
            }
        }
        PumpThumb();

        bool command = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
            || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
        if (_mode == AppMode.Settings && _confirmObjectId < 0 && _namingObjectId < 0 && command && Input.GetKeyDown(KeyCode.S))
        {
            SaveProject();
        }

        bool confirmKey = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace);
        if (_confirmObjectId >= 0 && Input.GetKeyDown(KeyCode.Escape))
        {
            _confirmObjectId = -1;
            SessionLog.Action("удаление отменено");
        }
        else if (_confirmObjectId >= 0 && confirmKey)
        {
            VisualObject pending = _video != null ? _video.FindObject(_confirmObjectId) : null;
            if (pending != null)
                CommitDeleteObject(pending);
            else
                _confirmObjectId = -1;
        }
        else if (_namingObjectId >= 0)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _namingObjectId = -1;
                SessionLog.Action("сохранение объекта отменено");
            }
            else if (Input.GetKeyDown(KeyCode.Return))
                CommitPresetName();
        }
        else if (_editingWords)
        {
            // Return, Delete and Backspace belong to the text field.
        }
        else if (_mode == AppMode.Performance && Input.GetKeyDown(KeyCode.Escape))
            EnterSettings(keepFullscreen: true);
        else if (_mode == AppMode.Settings && Input.GetKeyDown(KeyCode.Return))
            EnterPerformance();
        else if (_mode == AppMode.Settings &&
            (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)))
            DeleteSelectedInterval();

        HandleStageInput();
        if (_zoomLogIn > 0f)
        {
            _zoomLogIn -= Time.unscaledDeltaTime;
            if (_zoomLogIn <= 0f && _video != null)
                SessionLog.Action("масштаб  " + Num(_video.Zoom));
        }
        ApplyViewport();
        UpdatePeakHold();

        if (_sessionReady)
        {
            _sessionSaveIn -= Time.unscaledDeltaTime;
            if (_sessionSaveIn <= 0f)
            {
                SaveSession();
                _sessionSaveIn = 4f;
            }
        }

        float dt = Time.unscaledDeltaTime;
        if (dt > 0.0001f)
        {
            float instant = 1f / dt;
            _fps = Mathf.Lerp(_fps, instant, 1f - Mathf.Exp(-3f * dt));
        }
    }

    float DockHeight()
    {
        return Mathf.Round(Screen.height * (1f - StageFraction));
    }

    void ApplyViewport()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Rect target = new Rect(0f, 0f, 1f, 1f);

        if (cam.rect != target)
            cam.rect = target;

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = _video != null ? _video.BackdropColor() : (_whitePaper ? Color.white : Color.black);
    }

    void HandleStageInput()
    {
        if (_video == null)
            return;

        bool over = PointerOverStage();
        if (over)
        {
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                _video.AddZoom(scroll);
                _zoomLogIn = 0.45f;
            }
        }

        if (Input.GetMouseButtonDown(0) && over)
        {
            _orbitDragging = true;
            _orbitMoved = false;
            _orbitLast = Input.mousePosition;
        }

        if (_orbitDragging && Input.GetMouseButton(0))
        {
            Vector2 now = Input.mousePosition;
            Vector2 delta = now - _orbitLast;
            if (delta.sqrMagnitude > 0.01f)
            {
                if (!_orbitMoved && delta.sqrMagnitude > 9f)
                    _orbitMoved = true;
                if (_orbitMoved)
                    _video.AddOrbit(delta.x * 0.22f, -delta.y * 0.18f);
                _orbitLast = now;
            }
        }

        if (!Input.GetMouseButtonUp(0) || !_orbitDragging)
            return;

        _orbitDragging = false;
        if (_orbitMoved)
        {
            SessionLog.Action("поворот сцены");
            return;
        }
        if (!over)
            return;

        if (Time.unscaledTime - _lastStageClick < 0.28f)
        {
            _video.ResetZoom();
            SessionLog.Action("масштаб сброшен");
            _lastStageClick = 0f;
        }
        else
        {
            _lastStageClick = Time.unscaledTime;
        }
    }

    bool PointerOverStage()
    {
        Vector3 m = Input.mousePosition;
        if (m.x < 0f || m.y < 0f || m.x > Screen.width || m.y > Screen.height)
            return false;
        if (_mode == AppMode.Performance)
            return true;
        float guiY = Screen.height - m.y;
        if (guiY < 52f)
            return false;
        if (_listRect.width > 1f && _listRect.Contains(new Vector2(m.x, guiY)))
            return false;
        if (_galleryRect.width > 1f && _galleryRect.Contains(new Vector2(m.x, guiY)))
            return false;
        if (_projectMenu && _projectMenuRect.width > 1f && _projectMenuRect.Contains(new Vector2(m.x, guiY)))
            return false;
        return guiY < Screen.height - BottomStrip();
    }

    void UpdatePeakHold()
    {
        if (_analyzer == null || _analyzer.Bars == null) return;
        float[] bars = _analyzer.Bars;
        if (_peakHold == null || _peakHold.Length != bars.Length)
            _peakHold = new float[bars.Length];
        float dt = Time.deltaTime;
        for (int i = 0; i < bars.Length; i++)
        {
            float v = Mathf.Clamp01(bars[i]);
            if (v >= _peakHold[i]) _peakHold[i] = v;
            else _peakHold[i] = Mathf.Lerp(_peakHold[i], v, 1f - Mathf.Exp(-1.8f * dt));
        }
    }

    void EnsureStyles()
    {
        if (_stylesReady) return;
        _stylesReady = true;
        _h2 = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16, fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = ColText }
        };
        _body = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16, normal = { textColor = ColMuted }, wordWrap = true
        };
        _mono = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14, normal = { textColor = ColMuted }
        };
        _btnSm = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13, alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            normal = { textColor = ColText, background = null },
            hover = { textColor = Color.white, background = null },
            active = { textColor = ColText, background = null }
        };
        _clip = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13, alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            normal = { textColor = ColMuted }
        };
        _fpsStyle = new GUIStyle(_clip)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleRight
        };
        ApplyLanguageFont();
    }

    void ApplyLanguageFont()
    {
        Font font = UiText.Font;
        if (font == null || font == _uiFont)
            return;
        _uiFont = font;
        _h2.font = font;
        _body.font = font;
        _mono.font = font;
        _btnSm.font = font;
        _clip.font = font;
        _fpsStyle.font = font;
    }

    void OnGUI()
    {
        GUI.depth = -1000;
        EnsureStyles();
        UiText.Load();
        ApplyLanguageFont();
        if (!UiText.Chosen)
        {
            _editingWords = false;
            DrawLanguageGate();
            return;
        }

        FlushKnob();
        if (_mode != AppMode.Settings)
        {
            _editingWords = false;
            return;
        }
        _editingWords = false;
        _guiOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero);

        if (Event.current.type == EventType.MouseDown)
        {
            Vector2 click = Event.current.mousePosition;
            if (_projectMenu && !_projectMenuRect.Contains(click) && !_projectButtonRect.Contains(click))
                _projectMenu = false;
        }

        _galleryHot = false;
        AcceptEditorDrop();
        ConsumeGalleryDrag();

        Color ink = Ink();
        _h2.normal.textColor = ink;
        _clip.normal.textColor = ink;
        _mono.normal.textColor = ink;
        _btnSm.normal.textColor = ink;
        _btnSm.hover.textColor = ink;
        _btnSm.active.textColor = ink;

        if (_video == null || !_video.HasMedia)
        {
            var hint = new GUIStyle(_body) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), UiText.T("open_hint"), hint);
        }

        bool modal = _confirmObjectId >= 0 || _namingObjectId >= 0;
        if (modal)
            GUI.enabled = false;

        float headerH = 36f;
        DrawDockHeader(new Rect(DockPad, 8f, Screen.width - DockPad * 2f, headerH));

        float bottom = BottomStrip();
        float listTop = headerH + 12f;
        DrawLayerList(new Rect(24f, listTop, 300f, Screen.height - bottom - listTop - 12f));
        DrawGallery(new Rect(0f, listTop, Screen.width, Screen.height - bottom - listTop - 12f));
        TrackGalleryDrag();

        Rect spec = new Rect(24f, Screen.height - bottom + 8f, Screen.width - 48f, bottom - 16f);
        _spectrumScreen = spec;
        DrawLiveSpectrum(spec);
        if (!modal)
            HandleSpectrumInput();
        GUI.enabled = true;
        if (_confirmObjectId >= 0 || _namingObjectId >= 0)
        {
            _projectMenu = false;
            _settingsMenu = false;
        }
        DrawProjectMenu();
        DrawSettingsMenu();
        DrawDeleteConfirm();
        DrawPresetName();
        if (!Screen.fullScreen)
            DrawFps();
        FlushPicturePick();
    }

    float Fit(string text, float min, float max)
    {
        float width = _btnSm.CalcSize(new GUIContent(text)).x + 18f;
        return Mathf.Clamp(width, min, max);
    }

    void DrawLanguageGate()
    {
        const float w = 360f;
        const float h = 430f;
        Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        var hits = new Rect[UiText.Codes.Length];
        float y = card.y + 154f;
        for (int i = 0; i < hits.Length; i++)
        {
            hits[i] = new Rect(card.x + 28f, y, card.width - 56f, 44f);
            y += 52f;
        }

        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0)
        {
            for (int i = 0; i < hits.Length; i++)
            {
                if (!hits[i].Contains(e.mousePosition))
                    continue;
                UiText.Choose(UiText.Codes[i]);
                e.Use();
                GUIUtility.hotControl = 0;
                break;
            }
        }

        Fill(new Rect(0f, 0f, Screen.width, Screen.height), ColBg);
        Fill(card, ColPanel);
        Stroke(card, ColStroke, 1f);

        var title = new GUIStyle(_h2) { alignment = TextAnchor.MiddleCenter };
        title.normal.textColor = ColText;
        GUI.Label(new Rect(card.x, card.y + 16f, card.width, 28f), "DropGlitch", title);

        y = card.y + 54f;
        for (int i = 0; i < UiText.Codes.Length; i++)
        {
            var line = new GUIStyle(_clip) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            line.font = UiText.FontFor(i);
            line.normal.textColor = new Color(ColText.r, ColText.g, ColText.b, 0.55f);
            GUI.Label(new Rect(card.x + 20f, y, card.width - 40f, 20f), UiText.Line("pick_language", i), line);
            y += 22f;
        }

        for (int i = 0; i < hits.Length; i++)
        {
            bool over = hits[i].Contains(e.mousePosition);
            Fill(hits[i], over ? ColPanel2 : new Color(1f, 1f, 1f, 0.04f));
            Stroke(hits[i], over ? ColAccent : ColStroke, 1f);
            var row = new GUIStyle(_btnSm) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            row.font = UiText.FontFor(i);
            row.normal.textColor = ColText;
            GUI.Label(hits[i], UiText.NativeNames[i], row);
        }
    }

    void DrawSettingsMenu()
    {
        if (!_settingsMenu)
        {
            _settingsMenuRect = new Rect();
            return;
        }

        const float w = 220f;
        const float item = 34f;
        float h = 18f + 28f + item * UiText.Codes.Length;
        float x = Mathf.Clamp(_settingsButtonRect.x, 8f, Screen.width - w - 8f);
        float y = _settingsButtonRect.yMax + 4f;
        _settingsMenuRect = new Rect(x, y, w, h);
        var hits = new Rect[UiText.Codes.Length];
        float iy = y + 32f;
        for (int i = 0; i < hits.Length; i++)
        {
            hits[i] = new Rect(x, iy, w, item);
            iy += item;
        }

        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0)
        {
            for (int i = 0; i < hits.Length; i++)
            {
                if (!hits[i].Contains(e.mousePosition))
                    continue;
                UiText.Choose(UiText.Codes[i]);
                e.Use();
                GUIUtility.hotControl = 0;
                break;
            }
            if (e.type == EventType.MouseDown
                && !_settingsMenuRect.Contains(e.mousePosition)
                && !_settingsButtonRect.Contains(e.mousePosition))
                _settingsMenu = false;
        }

        Fill(_settingsMenuRect, _whitePaper ? new Color(0.96f, 0.96f, 0.96f, 1f) : ColPanel);
        Stroke(_settingsMenuRect, _whitePaper ? new Color(0f, 0f, 0f, 0.18f) : ColStroke, 1f);

        var label = new GUIStyle(_clip) { fontSize = 12, fontStyle = FontStyle.Bold };
        label.normal.textColor = Ink();
        GUI.Label(new Rect(x + 12f, y + 6f, w - 24f, 22f), UiText.T("language"), label);

        for (int i = 0; i < hits.Length; i++)
        {
            var row = new GUIStyle(_btnSm)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(12, 8, 0, 0)
            };
            row.font = UiText.FontFor(i);
            Color ink = Ink();
            bool on = i == UiText.Index;
            bool over = hits[i].Contains(e.mousePosition);
            if (over)
                Fill(hits[i], new Color(ink.r, ink.g, ink.b, 0.08f));
            row.normal.textColor = on ? ink : new Color(ink.r, ink.g, ink.b, 0.55f);
            GUI.Label(hits[i], UiText.NativeNames[i] + (on ? "  ●" : ""), row);
        }
    }

    void DrawFps()
    {
        Color ink = Ink();
        _fpsStyle.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.55f);
        GUI.Label(new Rect(Screen.width - 96f, 46f, 80f, 18f), Mathf.RoundToInt(_fps) + " fps", _fpsStyle);
    }

    float BottomStrip()
    {
        return Mathf.Clamp(Screen.height * 0.2f, 110f, 200f);
    }

    Color Ink()
    {
        return _whitePaper ? Color.black : Color.white;
    }

    VisualObject SelectedObject()
    {
        if (_video == null || _video.Objects.Count == 0)
            return null;
        _selectedObject = Mathf.Clamp(_selectedObject, 0, _video.Objects.Count - 1);
        return _video.Objects[_selectedObject];
    }

    void DeleteSelectedInterval()
    {
        VisualObject obj = SelectedObject();
        if (obj == null)
            return;
        if (obj.layers == null)
            obj.layers = new List<EffectLayer>();
        if (_selectedLayer < 0 || _selectedLayer >= obj.layers.Count)
        {
            RequestDeleteObject(obj);
            return;
        }

        DeleteLayerAt(_selectedObject, _selectedLayer);
    }

    int EffectCount(VisualObject obj)
    {
        if (obj == null || obj.layers == null)
            return 0;
        int count = 0;
        for (int i = 0; i < obj.layers.Count; i++)
            if (obj.layers[i] != null && !string.IsNullOrEmpty(obj.layers[i].effectId))
                count++;
        return count;
    }

    void RequestDeleteObject(VisualObject obj)
    {
        if (obj == null || _video == null || obj.kind == "backdrop")
            return;
        if (EffectCount(obj) > 0)
        {
            _confirmObjectId = obj.id;
            _objectDrag = -1;
            _objectDragFrom = -1;
            _objectInsert = -1;
            _objectDragging = false;
            _layerDrag = -1;
            _layerDragging = false;
            SessionLog.Action("подтвердить удаление  " + BassGlitchVideo.ObjectTitle(obj.kind));
            return;
        }
        CommitDeleteObject(obj);
    }

    void CommitDeleteObject(VisualObject obj)
    {
        if (obj == null || _video == null)
            return;
        SessionLog.Action("удалён объект  " + BassGlitchVideo.ObjectTitle(obj.kind));
        int index = 0;
        var objects = _video.Objects;
        for (int i = 0; i < objects.Count; i++)
        {
            if (objects[i].id == obj.id)
            {
                index = i;
                break;
            }
        }
        RemoveBandsForObject(obj);
        _video.RemoveObject(obj.id);
        _confirmObjectId = -1;
        _selectedLayer = -1;
        _openLayer = -1;
        _objectDrag = -1;
        _objectDragFrom = -1;
        _objectInsert = -1;
        _objectDragging = false;
        _layerDrag = -1;
        _layerDragging = false;
        if (_video.Objects.Count == 0)
        {
            _selectedObject = 0;
            _openObject = 0;
            return;
        }
        if (_openObject == index)
            _openObject = Mathf.Clamp(index, 0, _video.Objects.Count - 1);
        else if (_openObject > index)
            _openObject--;
        if (_selectedObject == index)
            _selectedObject = Mathf.Clamp(index, 0, _video.Objects.Count - 1);
        else if (_selectedObject > index)
            _selectedObject--;
    }

    void DeleteLayerAt(int objectIndex, int layerIndex)
    {
        if (_video == null)
            return;
        var objects = _video.Objects;
        if (objectIndex < 0 || objectIndex >= objects.Count)
            return;
        VisualObject obj = objects[objectIndex];
        if (obj.layers == null || layerIndex < 0 || layerIndex >= obj.layers.Count || obj.layers[layerIndex] == null)
            return;
        SessionLog.Action("удалён слой  " + _video.TitleOf(obj.layers[layerIndex].effectId));
        RemoveBandsForLayer(obj.layers[layerIndex].id);
        _video.RemoveLayer(obj.layers[layerIndex].id);
        int left = obj.layers.Count;
        if (left <= 0)
        {
            _selectedLayer = -1;
            _openLayer = -1;
            return;
        }
        if (_openLayer == layerIndex)
            _openLayer = Mathf.Clamp(layerIndex, 0, left - 1);
        else if (_openLayer > layerIndex)
            _openLayer--;
        if (_selectedLayer == layerIndex)
            _selectedLayer = Mathf.Clamp(layerIndex, 0, left - 1);
        else if (_selectedLayer > layerIndex)
            _selectedLayer--;
        if (_selectedLayer >= 0 && _selectedLayer < left)
        {
            _selectedBand = FindBandForLayer(obj.layers[_selectedLayer].id);
            if (_selectedBand < 0)
                _selectedBand = 0;
        }
    }

    void RemoveBandsForLayer(int layerId)
    {
        if (_rack == null)
            return;
        for (int i = _rack.Bands.Count - 1; i >= 0; i--)
        {
            AudioBandBinding band = _rack.Bands[i];
            if (band == null || !band.Drives(layerId))
                continue;
            if (band.RemoveListener(layerId))
                _rack.RemoveAt(i);
        }
    }

    void RemoveBandsForObject(VisualObject obj)
    {
        if (obj.layers == null)
            return;
        for (int i = 0; i < obj.layers.Count; i++)
            if (obj.layers[i] != null)
                RemoveBandsForLayer(obj.layers[i].id);
    }

    void OpenLayerForBand(int band)
    {
        if (_video == null || _rack == null || band < 0 || band >= _rack.Bands.Count)
            return;
        int id = _rack.Bands[band].layerId;
        var objects = _video.Objects;
        for (int o = 0; o < objects.Count; o++)
        {
            VisualObject obj = objects[o];
            if (obj.layers == null)
                continue;
            for (int i = 0; i < obj.layers.Count; i++)
            {
                if (obj.layers[i] != null && obj.layers[i].id == id)
                {
                    _selectedObject = o;
                    _openObject = o;
                    _selectedLayer = i;
                    _openLayer = i;
                    return;
                }
            }
        }
    }

    int FindBandForLayer(int layerId)
    {
        if (_rack == null)
            return -1;
        for (int i = 0; i < _rack.Bands.Count; i++)
            if (_rack.Bands[i].Drives(layerId))
                return i;
        return -1;
    }

    int LayerIndexForPaint()
    {
        VisualObject obj = SelectedObject();
        if (obj == null || obj.layers == null || obj.layers.Count == 0)
            return -1;
        if (_selectedLayer >= 0 && _selectedLayer < obj.layers.Count)
            return _selectedLayer;
        return obj.layers.Count - 1;
    }

    void DrawLayerList(Rect area)
    {
        _layerDrops.Clear();
        if (_video == null)
            return;

        if (_pickingObject)
        {
            BeginListClip(area);
            try { DrawObjectCatalog(area); }
            finally { EndListClip(); }
            return;
        }
        if (_pickingFont)
        {
            BeginListClip(area);
            try { DrawFontCatalog(area); }
            finally { EndListClip(); }
            return;
        }
        if (_pickingLayer)
        {
            BeginListClip(area);
            try { DrawLayerCatalog(area); }
            finally { EndListClip(); }
            return;
        }
        if (_pickingHide)
        {
            BeginListClip(area);
            try { DrawHideCatalog(area); }
            finally { EndListClip(); }
            return;
        }

        _scrollerId = GUIUtility.GetControlID(FocusType.Passive);
        var objects = _video.Objects;
        const float rowH = 36f;
        const float layerH = 42f;
        const float gap = 10f;
        float content = rowH;
        for (int i = 0; i < objects.Count; i++)
            content += ObjectBlockHeight(objects[i], i, rowH, layerH, gap);
        float maxScroll = Mathf.Max(0f, content - area.height);
        if (_openObject != _listReveal)
        {
            _listReveal = _openObject;
            if (_openObject >= 0 && _openObject < objects.Count)
                RevealObject(objects, _openObject, rowH, layerH, gap, area.height, maxScroll);
        }
        Event wheel = Event.current;
        Rect wheelHit = new Rect(area.x, area.y, area.width + 36f, area.height);
        if (wheel.type == EventType.ScrollWheel && wheelHit.Contains(wheel.mousePosition))
        {
            _listScroll += wheel.delta.y * 36f;
            wheel.Use();
        }
        _listScroll = Mathf.Clamp(_listScroll, 0f, maxScroll);
        float y = area.y - _listScroll;
        BeginListClip(area);
        try
        {
        ApplyObjectPointer(area, y, rowH);
        int dragIndex = _objectDragging && _objectDrag >= 0 && _objectDrag < objects.Count ? _objectDrag : -1;
        int insert = dragIndex >= 0 ? Mathf.Clamp(_objectInsert, 0, objects.Count - 1) : -1;

        int seen = 0;
        for (int i = 0; i < objects.Count; i++)
        {
            if (i == dragIndex)
                continue;
            float blockH = ObjectBlockHeight(objects[i], i, rowH, layerH, gap);
            if (y + blockH <= area.y)
            {
                y += blockH;
                seen++;
                continue;
            }
            if (y >= area.yMax)
                break;
            if (seen == insert)
                DrawReorderMark(area, y);
            y = DrawObjectBlock(area, objects[i], i, y, rowH, layerH, gap, false);
            seen++;
        }
        if (dragIndex >= 0 && insert >= seen && y <= area.yMax)
            DrawReorderMark(area, y);

        if (dragIndex >= 0)
        {
            float top = Mathf.Clamp(Event.current.mousePosition.y - _objectGrab, area.y, Mathf.Max(area.y, y - rowH));
            Rect head = new Rect(area.x + DeckPad, top, area.width - DeckPad * 2f, rowH);
            DrawDeckChrome(new Rect(area.x, top - DeckPad, area.width, rowH + DeckPad * 2f), false);
            DrawObjectRow(head, objects[dragIndex], dragIndex, head.y, rowH, true);
        }

        if (y < area.yMax)
        {
            var add = new GUIStyle(_btnSm) { fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 0, 0) };
            add.normal.textColor = new Color(Ink().r, Ink().g, Ink().b, 0.7f);
            add.hover.textColor = Ink();
            if (GUI.Button(new Rect(area.x, y, area.width, rowH), UiText.T("add_object"), add))
            {
                _pickingObject = true;
                _pickingLayer = false;
                CloseHidePick();
            }
        }

        }
        finally
        {
            EndListClip();
        }
        StrokeDropTarget();
        Rect scroller = DrawListScroller(area, content);
        float shown = Mathf.Min(content, area.height);
        float right = scroller.width > 1f ? scroller.xMax : area.xMax;
        _listRect = new Rect(area.x - 8f, area.y - 8f, right - area.x + 16f, shown + 16f);
    }

    void BeginListClip(Rect area)
    {
        _glClip = area;
        _glClipOn = true;
        GUI.BeginGroup(area);
        GUI.BeginGroup(new Rect(-area.x, -area.y, Screen.width + area.x, Screen.height + area.y));
    }

    void EndListClip()
    {
        GUI.EndGroup();
        GUI.EndGroup();
        _glClipOn = false;
    }

    void RevealObject(System.Collections.Generic.IReadOnlyList<VisualObject> objects, int index, float rowH, float layerH, float gap, float viewH, float maxScroll)
    {
        float top = 0f;
        for (int i = 0; i < index && i < objects.Count; i++)
            top += ObjectBlockHeight(objects[i], i, rowH, layerH, gap);
        float block = ObjectBlockHeight(objects[index], index, rowH, layerH, gap);
        if (block >= viewH)
            _listScroll = top;
        else if (top < _listScroll)
            _listScroll = top;
        else if (top + block > _listScroll + viewH)
            _listScroll = top + block - viewH;
        _listScroll = Mathf.Clamp(_listScroll, 0f, maxScroll);
    }

    Rect DrawListScroller(Rect view, float contentH)
    {
        float max = contentH - view.height;
        if (max <= 1f)
        {
            _listScroll = 0f;
            return new Rect();
        }
        _listScroll = Mathf.Clamp(_listScroll, 0f, max);
        const float hitW = 28f;
        Rect track = new Rect(view.xMax + 6f, view.y, hitW, view.height);
        float thumbH = Mathf.Clamp(view.height * view.height / contentH, 64f, view.height);
        float travel = Mathf.Max(1f, view.height - thumbH);
        float thumbY = view.y + (_listScroll / max) * travel;
        int id = _scrollerId;
        float x = track.center.x;
        Color ink = Ink();
        Color groove = ink;
        groove.a = 0.22f;
        DrawLine(new Vector2(x, track.y + 8f), new Vector2(x, track.yMax - 8f), groove);
        bool held = GUIUtility.hotControl == id;
        Color thumb = ink;
        thumb.a = held || track.Contains(Event.current.mousePosition) ? 1f : 0.72f;
        const float cap = 5f;
        DrawLine(new Vector2(x, thumbY + cap), new Vector2(x, thumbY + thumbH - cap), thumb);
        DrawDisc(new Vector2(x, thumbY + cap), cap, thumb);
        DrawDisc(new Vector2(x, thumbY + thumbH - cap), cap, thumb);

        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && track.Contains(e.mousePosition))
        {
            GUIUtility.hotControl = id;
            _scrollerGrab = e.mousePosition.y - thumbY;
            if (e.mousePosition.y < thumbY || e.mousePosition.y > thumbY + thumbH)
                _scrollerGrab = thumbH * 0.5f;
            _listScroll = Mathf.Clamp01((e.mousePosition.y - _scrollerGrab - track.y) / travel) * max;
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
        {
            _listScroll = Mathf.Clamp01((e.mousePosition.y - _scrollerGrab - track.y) / travel) * max;
            e.Use();
        }
        else if ((e.type == EventType.MouseUp || e.rawType == EventType.MouseUp) && GUIUtility.hotControl == id)
        {
            GUIUtility.hotControl = 0;
            _scrollerGrab = -1f;
            e.Use();
        }
        return track;
    }

    float DrawObjectBlock(Rect area, VisualObject obj, int index, float y, float rowH, float layerH, float gap, bool floating)
    {
        bool open = index == _openObject && !floating;
        bool live = open && _layerDragging && _selectedObject == index && obj.layers != null
            && _layerDrag >= 0 && _layerDrag < obj.layers.Count;
        bool sketch = BassGlitchVideo.IsSketch(obj.kind);
        bool picture = obj.kind == "picture";
        bool words = obj.kind == "text";
        bool backdrop = obj.kind == "backdrop";
        float fitH = picture ? 22f + CutBlock(obj.cutAuto) + 30f : words ? TextFitHeight : backdrop ? 90f : 0f;
        float stackH = open ? StackDrawHeight(obj, layerH, live) : 0f;
        float block = DeckPad + rowH + (open ? 4f + 30f + 26f + 6f + (sketch ? 18f : 0f) + fitH + stackH : 0f) + DeckPad;
        if (picture && !floating)
            NoteDrop(new Rect(area.x, y, area.width, block), obj.id, 0);
        DrawDeckChrome(new Rect(area.x, y, area.width, block), false);

        Rect row = new Rect(area.x + DeckPad, y + DeckPad, area.width - DeckPad * 2f, rowH);
        DrawObjectRow(row, obj, index, row.y, rowH, floating);
        if (!open)
            return y + block + gap;

        float cy = row.yMax + 4f;
        cy = DrawLineSlider(new Rect(row.x, cy, row.width, 28f), UiText.T("density"), ref obj.opacity, 0f, 1f);
        obj.opacity = Mathf.Clamp01(obj.opacity);
        cy = DrawObjectSave(row, cy, obj);
        if (sketch)
        {
            var note = new GUIStyle(_clip) { fontSize = 12 };
            note.normal.textColor = new Color(Ink().r, Ink().g, Ink().b, 0.55f);
            GUI.Label(new Rect(row.x, cy, row.width, 16f), UiText.T("sketch_note"), note);
            cy += 18f;
        }
        if (picture)
        {
            cy = DrawPictureSource(row, cy, obj);
            if (obj.scale < 0.05f)
                obj.scale = 1f;
            cy = DrawLineSlider(new Rect(row.x, cy, row.width, 28f), UiText.T("scale"), ref obj.scale, 0.25f, 3f);
        }
        else if (words)
        {
            if (obj.text == null)
                obj.text = "TEXT";
            cy = DrawWords(row, cy, ref obj.text);
            cy = DrawFontChoice(row, cy, obj);
            cy = DrawPlace(row, cy, ref obj.placeX, ref obj.placeY);
            if (obj.scale < 0.05f)
                obj.scale = 1f;
            cy = DrawLineSlider(new Rect(row.x, cy, row.width, 28f), UiText.T("scale"), ref obj.scale, 0.25f, 3f);
        }
        else if (backdrop)
            cy = DrawColor(row, cy, UiText.T("color"), ref obj.color);
        cy += 6f;

        if (obj.layers == null)
            obj.layers = new List<EffectLayer>();
        Rect stack = new Rect(row.x, cy, row.width, stackH);
        DrawDeckChrome(stack, true);

        const float layerGap = 14f;
        float pitch = layerH + layerGap;
        Rect stackContent = new Rect(stack.x + StackPad, stack.y + StackPad, stack.width - StackPad * 2f, Mathf.Max(0f, stackH - StackPad * 2f));
        float ly = stackContent.y;
        _stackOrigin = ly;
        ApplyLayerPointer(stackContent, obj.layers, ly, layerH, layerGap, pitch);
        live = open && _layerDragging && _selectedObject == index && obj.layers != null
            && _layerDrag >= 0 && _layerDrag < obj.layers.Count;

        int floatIndex = live ? _layerDrag : -1;
        for (int i = 0; i < obj.layers.Count; i++)
        {
            if (i == floatIndex)
            {
                ly += pitch;
                continue;
            }
            float span = live ? pitch : LayerBlockSpan(obj.layers[i], i, layerH, layerGap);
            if (ly + span <= area.y)
            {
                ly += span;
                continue;
            }
            if (ly >= area.yMax && !live)
                break;
            DrawLayerRow(stackContent, obj.layers[i], i, ly, layerH, false);
            ly += span;
        }
        if (floatIndex >= 0)
        {
            float top = Mathf.Clamp(Event.current.mousePosition.y - _layerGrab, _stackOrigin, _stackOrigin + Mathf.Max(0, obj.layers.Count - 1) * pitch);
            DrawLayerRow(stackContent, obj.layers[floatIndex], floatIndex, top, layerH, true);
        }
        if (ly < area.yMax)
        {
            var add = new GUIStyle(_btnSm) { fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 0, 0) };
            add.normal.textColor = new Color(Ink().r, Ink().g, Ink().b, 0.55f);
            add.hover.textColor = Ink();
            if (GUI.Button(new Rect(stackContent.x, ly, stackContent.width, layerH), UiText.T("add_layer"), add))
            {
                _selectedObject = index;
                _pickingLayer = true;
                CloseHidePick();
            }
        }
        return y + block + gap;
    }

    void DrawObjectRow(Rect area, VisualObject obj, int index, float y, float rowH, bool floating)
    {
        bool open = index == _openObject && !floating;
        string caption = BassGlitchVideo.ObjectTitle(obj.kind) + "    " + (index + 1);
        if (BassGlitchVideo.IsSketch(obj.kind))
            caption += "  ·  " + UiText.T("sketch");
        var name = new GUIStyle(_btnSm)
        {
            fontSize = 16,
            alignment = TextAnchor.MiddleLeft,
            fontStyle = open || floating ? FontStyle.Bold : FontStyle.Normal,
            padding = new RectOffset(2, 8, 0, 0)
        };
        Color ink = Ink();
        float fade = !obj.enabled ? 0.35f : 1f;
        name.normal.textColor = new Color(ink.r, ink.g, ink.b, fade);
        GUI.Label(new Rect(area.x + 56f, y, area.width - 90f, rowH), caption, name);

        var mark = new GUIStyle(_btnSm) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        mark.normal.textColor = obj.enabled ? ink : new Color(ink.r, ink.g, ink.b, 0.35f);
        mark.hover.textColor = ink;
        Rect toggle = new Rect(area.x + 26f, y, 30f, rowH);
        if (!_objectDragging && GUI.Button(toggle, obj.enabled ? "●" : "○", mark))
        {
            obj.enabled = !obj.enabled;
            SessionLog.Action((obj.enabled ? "включён объект  " : "выключен объект  ") + BassGlitchVideo.ObjectTitle(obj.kind));
        }
        else if (_objectDragging)
            GUI.Label(toggle, obj.enabled ? "●" : "○", mark);
        DrawGrip(new Rect(area.x, y, 24f, rowH), ink, floating);
        if (obj.kind != "backdrop" && DrawDismiss(new Rect(area.x, y, area.width, rowH), !floating && _confirmObjectId < 0))
        {
            RequestDeleteObject(obj);
            if (_confirmObjectId < 0)
                GUIUtility.ExitGUI();
        }
    }

    float ObjectBlockHeight(VisualObject obj, int index, float rowH, float layerH, float gap)
    {
        float h = DeckPad + rowH;
        if (index != _openObject)
            return h + DeckPad + gap;
        if (BassGlitchVideo.IsSketch(obj.kind))
            h += 18f;
        if (obj.kind == "picture")
            h += 22f + CutBlock(obj.cutAuto) + 30f;
        else if (obj.kind == "text")
            h += TextFitHeight;
        else if (obj.kind == "backdrop")
            h += 90f;
        h += 4f + 30f + 26f + 6f + StackDrawHeight(obj, layerH, false) + DeckPad;
        return h + gap;
    }

    float StackDrawHeight(VisualObject obj, float layerH, bool live)
    {
        const float layerGap = 14f;
        float pitch = layerH + layerGap;
        float h = StackPad;
        if (obj.layers != null)
        {
            for (int i = 0; i < obj.layers.Count; i++)
                h += live ? pitch : LayerBlockSpan(obj.layers[i], i, layerH, layerGap);
        }
        h += layerH + StackPad;
        return h;
    }

    void ApplyObjectPointer(Rect area, float startY, float rowH)
    {
        var objects = _video.Objects;
        Event e = Event.current;
        if (_confirmObjectId >= 0)
            return;
        if (_objectDrag >= 0 && e.type == EventType.Repaint && !Input.GetMouseButton(0))
        {
            FinishObjectDrag();
            return;
        }
        if (e.button != 0 && e.type != EventType.Repaint)
            return;

        if (e.type == EventType.MouseDown && _objectDrag < 0 && _layerDrag < 0)
        {
            float y = startY;
            for (int i = 0; i < objects.Count; i++)
            {
                Rect row = new Rect(area.x + DeckPad, y + DeckPad, area.width - DeckPad * 2f, rowH);
                Rect toggle = new Rect(row.x + 26f, row.y, 30f, row.height);
                Rect dismiss = new Rect(row.xMax - 30f, row.y, 30f, row.height);
                if (row.Contains(e.mousePosition) && !toggle.Contains(e.mousePosition) && !dismiss.Contains(e.mousePosition))
                {
                    _objectDrag = i;
                    _objectDragFrom = i;
                    _objectInsert = i;
                    _objectDragging = false;
                    _objectPress = e.mousePosition;
                    _objectGrab = e.mousePosition.y - row.y;
                    _selectedObject = i;
                    _selectedLayer = -1;
                    e.Use();
                    break;
                }
                y += ObjectBlockHeight(objects[i], i, rowH, 42f, 10f);
            }
            return;
        }

        if (_objectDrag < 0 || _objectDrag >= objects.Count)
            return;

        if (e.type == EventType.MouseDrag)
        {
            if (!_objectDragging && (e.mousePosition - _objectPress).sqrMagnitude > 9f)
                _objectDragging = true;
            if (_objectDragging)
            {
                float pointer = e.mousePosition.y - _objectGrab + rowH * 0.5f;
                _objectInsert = ObjectInsertIndex(startY, pointer, rowH, _objectDrag);
            }
            e.Use();
        }
        else if (e.type == EventType.MouseUp)
        {
            FinishObjectDrag();
            e.Use();
        }
    }

    void FinishObjectDrag()
    {
        int index = _objectDrag;
        bool dragged = _objectDragging;
        int from = _objectDragFrom;
        int insert = _objectInsert;
        _objectDrag = -1;
        _objectDragFrom = -1;
        _objectInsert = -1;
        _objectDragging = false;
        if (_video == null)
            return;
        var objects = _video.Objects;
        if (dragged && from >= 0 && insert >= 0 && from != insert && from < objects.Count
            && objects[from].kind != "backdrop")
        {
            _video.MoveObject(from, insert);
            _openObject = RemapIndex(_openObject, from, insert);
            _selectedObject = RemapIndex(_selectedObject, from, insert);
            if (insert >= 0 && insert < objects.Count)
                SessionLog.Action("объект «" + BassGlitchVideo.ObjectTitle(objects[insert].kind) + "»  " + (from + 1) + " → " + (insert + 1));
            return;
        }
        if (dragged || index < 0 || index >= objects.Count)
            return;
        bool wasOpen = _openObject == index;
        _openObject = wasOpen ? -1 : index;
        _selectedObject = index;
        _selectedLayer = -1;
        _openLayer = -1;
        SessionLog.Action((wasOpen ? "закрыт объект  " : "открыт объект  ") + BassGlitchVideo.ObjectTitle(objects[index].kind));
    }

    void DrawReorderMark(Rect area, float y)
    {
        DrawLine(new Vector2(area.x + 8f, y), new Vector2(area.xMax - 8f, y), ColAccent);
    }

    void DrawObjectCatalog(Rect area)
    {
        string[] kinds = { "picture", "text", "shell", "flow" };
        const float rowH = 42f;
        const float gap = 10f;
        float y = area.y;
        Color ink = Ink();
        for (int i = 0; i < kinds.Length; i++)
        {
            var name = new GUIStyle(_btnSm)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 0, 0)
            };
            name.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.85f);
            name.hover.textColor = ink;
            string label = BassGlitchVideo.ObjectTitle(kinds[i]);
            if (BassGlitchVideo.IsSketch(kinds[i]))
                label += "    " + UiText.T("sketch");
            if (GUI.Button(new Rect(area.x, y, area.width, rowH), label, name) && _video != null)
            {
                VisualObject created = _video.AddObject(kinds[i]);
                SessionLog.Action("добавлен объект  " + BassGlitchVideo.ObjectTitle(kinds[i]));
                _selectedObject = _video.Objects.Count - 1;
                _openObject = _selectedObject;
                _selectedLayer = -1;
                _openLayer = -1;
                _pickingObject = false;
                if (kinds[i] == "picture" && created != null)
                    _pickObjectId = created.id;
            }
            y += rowH + gap;
        }
        var back = new GUIStyle(_btnSm) { fontSize = 14, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 0, 0) };
        back.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.45f);
        back.hover.textColor = ink;
        if (GUI.Button(new Rect(area.x, y, area.width, rowH), UiText.T("back"), back))
            _pickingObject = false;
        y += rowH;
        _listRect = new Rect(area.x - 8f, area.y - 8f, area.width + 16f, Mathf.Max(rowH, y - area.y) + 16f);
    }

    float LayerStackHeight(System.Collections.Generic.IReadOnlyList<EffectLayer> layers, float rowH, float gap)
    {
        float h = 0f;
        for (int i = 0; i < layers.Count; i++)
            h += LayerBlockSpan(layers[i], i, rowH, gap);
        h += rowH;
        return h;
    }

    float LayerBlockSpan(EffectLayer layer, int index, float rowH, float gap)
    {
        const float sliderPitch = 30f;
        float h = rowH + gap;
        if (index != _openLayer)
            return h;
        if (!OpenIsBackdrop())
        {
            h += 22f;
            if (!string.IsNullOrEmpty(layer.mediaPath))
                h += CutBlock(layer.cutAuto);
        }
        h += BandBlockHeight(layer);
        string id = layer.effectId;
        if (id == "blink")
        {
            bool band = FindBandForLayer(layer.id) >= 0;
            h += band ? 7 * sliderPitch : 26f + 2f * sliderPitch;
            h += 90f;
            h += 8f;
            return h;
        }
        if (id == "hide")
        {
            bool band = FindBandForLayer(layer.id) >= 0;
            h += sliderPitch;
            h += band ? sliderPitch : 26f;
            h += (HideRuleCount(layer) + 1) * 30f;
            h += 8f;
            return h;
        }
        if (id == "move")
        {
            h += 3 * sliderPitch + 8f;
            return h;
        }
        if (id == "snap")
        {
            h += 5 * sliderPitch + 128f + 8f;
            return h;
        }
        if (id == "extrude")
        {
            bool still = layer.extrudeStatic;
            bool band = !still && FindBandForLayer(layer.id) >= 0;
            if (still)
                h += 4 * sliderPitch;
            else if (band)
                h += 9 * sliderPitch;
            else
                h += 26f + 4 * sliderPitch;
            h += 8f;
            return h;
        }
        bool hasBand = FindBandForLayer(layer.id) >= 0;
        int sliders = hasBand ? (id == "invert" ? 2 : id == "camera" ? 4 : 5) : 0;
        if (hasBand && id == "rgb" && layer.rgbMono)
            sliders -= 1;
        if (id == "points" || id == "camera")
            sliders += 1;
        if (id == "points")
            sliders += 1;
        if (id == "rgb")
            sliders += layer.rgbMono ? 2 : (layer.rgbSolid ? 3 : 4);
        h += hasBand ? sliders * sliderPitch : 26f + sliders * sliderPitch;
        h += 8f;
        return h;
    }

    void DrawLayerRow(Rect area, EffectLayer layer, int index, float y, float rowH, bool floating)
    {
        bool open = index == _openLayer && !floating && !_layerDragging;
        string caption = _video.TitleOf(layer.effectId) + "    " + (index + 1);
        Rect row = new Rect(area.x, y, area.width, rowH);
        var name = new GUIStyle(_btnSm)
        {
            fontSize = 16,
            alignment = TextAnchor.MiddleLeft,
            fontStyle = open || floating ? FontStyle.Bold : FontStyle.Normal,
            padding = new RectOffset(2, 8, 0, 0)
        };
        Color ink = Ink();
        float fade = !layer.enabled ? 0.35f : floating ? 1f : open ? 1f : 0.78f;
        name.normal.textColor = new Color(ink.r, ink.g, ink.b, fade);
        GUI.Label(new Rect(row.x + 56f, row.y, row.width - 90f, row.height), caption, name);

        var mark = new GUIStyle(_btnSm) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        mark.normal.textColor = layer.enabled ? ink : new Color(ink.r, ink.g, ink.b, 0.35f);
        mark.hover.textColor = ink;
        Rect toggle = new Rect(row.x + 26f, row.y, 30f, row.height);
        if (!_layerDragging && GUI.Button(toggle, layer.enabled ? "●" : "○", mark))
        {
            layer.enabled = !layer.enabled;
            SessionLog.Action((layer.enabled ? "включён слой  " : "выключен слой  ") + _video.TitleOf(layer.effectId));
        }
        else if (_layerDragging)
            GUI.Label(toggle, layer.enabled ? "●" : "○", mark);

        DrawGrip(new Rect(row.x, row.y, 24f, row.height), ink, floating);
        if (DrawDismiss(row, !floating && _confirmObjectId < 0))
        {
            DeleteLayerAt(_openObject, index);
            GUIUtility.ExitGUI();
        }

        bool plate = OpenIsBackdrop();
        if (!plate && !floating)
        {
            float span = LayerBlockSpan(layer, index, rowH, 14f);
            Rect drop = new Rect(row.x, row.y, row.width, Mathf.Max(row.height, span - 14f));
            int objectId = _openObject >= 0 && _video != null && _openObject < _video.Objects.Count
                ? _video.Objects[_openObject].id : 0;
            NoteDrop(drop, objectId, layer.id);
        }

        if (!open)
            return;

        float body = y + rowH + 14f;
        if (!plate)
        {
            body = DrawLayerImage(area, body, layer);
            if (!string.IsNullOrEmpty(layer.mediaPath))
                body = DrawImageCut(area, body, ref layer.cutWhite, ref layer.cutBlack, ref layer.whiteCut, ref layer.blackCut, ref layer.cutAuto);
        }
        body = DrawBandLink(area, body, layer);
        Rect line = new Rect(area.x, body, area.width, 28f);
        if (layer.effectId == "blink")
        {
            int bi = FindBandForLayer(layer.id);
            if (bi >= 0 && _rack != null)
            {
                var b = _rack.Bands[bi];
                float bandY = DrawLineSlider(line, UiText.T("atk"), ref b.attack, 0.05f, 1f);
                line.y = bandY;
                bandY = DrawLineSlider(line, UiText.T("decay"), ref b.decay, 0f, 1f);
                line.y = bandY;
                bandY = DrawLineSlider(line, UiText.T("sens"), ref b.sens, 0.2f, 3f);
                line.y = bandY;
                bandY = DrawLineSlider(line, UiText.T("gate"), ref b.gate, 0f, 0.9f);
                line.y = bandY;
                bandY = DrawLineSlider(line, UiText.T("hold"), ref b.hold, 0f, 1f);
                line.y = bandY;
            }
            else
            {
                var hint = new GUIStyle(_clip) { alignment = TextAnchor.MiddleLeft, fontSize = 12, padding = new RectOffset(58, 8, 0, 0) };
                hint.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.55f);
                GUI.Label(new Rect(area.x, body, area.width, 22f), UiText.T("drag_band"), hint);
                line.y = body + 26f;
            }
            float after = DrawLineSlider(line, UiText.T("force"), ref layer.intensity, 0f, 1.5f);
            line.y = after;
            after = DrawLineSlider(line, UiText.T("flash_span"), ref layer.blinkSpan, 0f, 0.5f);
            if (layer.blinkColor.a < 0.01f)
                layer.blinkColor = Color.white;
            DrawColor(area, after, UiText.T("flash"), ref layer.blinkColor);
            return;
        }
        float next = line.y;
        if (layer.effectId == "hide")
        {
            next = DrawPair(line, UiText.T("mode"), UiText.T("reveal"), UiText.T("conceal"), ref layer.hideShow);
            line.y = next;
            int bi = FindBandForLayer(layer.id);
            if (bi >= 0 && _rack != null)
                next = DrawLineSlider(line, UiText.T("gate"), ref _rack.Bands[bi].gate, 0f, 0.9f);
            else
            {
                var hint = new GUIStyle(_clip) { alignment = TextAnchor.MiddleLeft, fontSize = 12, padding = new RectOffset(58, 8, 0, 0) };
                hint.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.55f);
                GUI.Label(new Rect(area.x, next, area.width, 22f), UiText.T("drag_band"), hint);
                next += 26f;
            }
            DrawHideRules(area, next, layer);
            return;
        }
        if (layer.effectId == "move")
        {
            next = DrawLineSlider(line, UiText.T("horiz"), ref layer.panX, 0f, 40f);
            line.y = next;
            next = DrawLineSlider(line, UiText.T("vert"), ref layer.panY, 0f, 40f);
            line.y = next;
            DrawLineSlider(line, UiText.T("speed"), ref layer.intensity, 0f, 1f);
            return;
        }

        if (layer.effectId == "snap")
        {
            next = DrawLineSlider(line, UiText.T("force"), ref layer.intensity, 0f, 2f);
            line.y = next;
            next = DrawLineSlider(line, UiText.T("wind"), ref layer.snapSpeed, 0f, 1f);
            line.y = next;
            next = DrawAngleDial(new Rect(area.x, line.y, area.width, 124f), ref layer.snapAngle);
            line.y = next;
            next = DrawLineSlider(line, UiText.T("edge"), ref layer.snapEdge, 0f, 1f);
            line.y = next;
            next = DrawLineSlider(line, UiText.T("hold"), ref layer.snapHold, 0f, 1f);
            line.y = next;
            DrawToggle(line, UiText.T("along"), ref layer.snapReturn);
            return;
        }

        bool volume = layer.effectId == "extrude";
        if (!(volume && layer.extrudeStatic))
        {
            int bi = FindBandForLayer(layer.id);
            if (bi >= 0 && _rack != null)
            {
                var b = _rack.Bands[bi];
                if (layer.effectId == "invert")
                {
                    next = DrawLineSlider(line, UiText.T("decay"), ref b.decay, 0f, 1f);
                    line.y = next;
                    next = DrawLineSlider(line, UiText.T("gate"), ref b.gate, 0f, 0.9f);
                    line.y = next;
                }
                else if (layer.effectId == "camera")
                {
                    next = DrawLineSlider(line, UiText.T("atk"), ref b.attack, 0.05f, 1f);
                    line.y = next;
                    next = DrawLineSlider(line, UiText.T("decay"), ref b.decay, 0f, 1f);
                    line.y = next;
                    next = DrawLineSlider(line, UiText.T("sens"), ref b.sens, 0.2f, 3f);
                    line.y = next;
                    next = DrawLineSlider(line, UiText.T("gate"), ref b.gate, 0f, 0.9f);
                    line.y = next;
                }
                else
                {
                    next = DrawLineSlider(line, UiText.T("atk"), ref b.attack, 0.05f, 1f);
                    line.y = next;
                    next = DrawLineSlider(line, UiText.T("decay"), ref b.decay, 0f, 1f);
                    line.y = next;
                    next = DrawLineSlider(line, UiText.T("sens"), ref b.sens, 0.2f, 3f);
                    line.y = next;
                    next = DrawLineSlider(line, UiText.T("gate"), ref b.gate, 0f, 0.9f);
                    line.y = next;
                    if (!(layer.effectId == "rgb" && layer.rgbMono))
                    {
                        next = DrawLineSlider(line, UiText.T("hold"), ref b.hold, 0f, 1f);
                        line.y = next;
                    }
                }
            }
            else
            {
                var hint = new GUIStyle(_clip) { alignment = TextAnchor.MiddleLeft, fontSize = 12, padding = new RectOffset(58, 8, 0, 0) };
                hint.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.55f);
                GUI.Label(new Rect(area.x, next, area.width, 22f), UiText.T("drag_band"), hint);
                next += 26f;
                line.y = next;
            }
        }

        if (volume)
        {
            bool light = !layer.extrudeDark;
            next = DrawPair(line, UiText.T("invert"), UiText.T("light"), UiText.T("dark"), ref light);
            layer.extrudeDark = !light;
            line.y = next;
            int aim = layer.extrudeSplit ? 2 : (layer.extrudeIn ? 1 : 0);
            next = DrawTrio(line, UiText.T("aim"), UiText.T("outward"), UiText.T("inward"), UiText.T("mixed"), ref aim);
            layer.extrudeSplit = aim == 2;
            layer.extrudeIn = aim == 1;
            line.y = next;
            next = DrawPair(line, UiText.T("mode"), UiText.T("still"), UiText.T("band"), ref layer.extrudeStatic);
            line.y = next;
            DrawLineSlider(line, UiText.T("depth"), ref layer.intensity, 0f, 1.5f);
            return;
        }

        if (layer.effectId == "rgb")
        {
            next = DrawToggle(line, UiText.T("bw"), ref layer.rgbMono);
            line.y = next;
            if (layer.rgbMono)
                DrawLineSlider(line, UiText.T("bw_level"), ref layer.rgbThreshold, 0f, 1f);
            else
            {
                bool gradient = !layer.rgbSolid;
                next = DrawPair(line, UiText.T("spectrum"), UiText.T("gradient"), UiText.T("color"), ref gradient);
                layer.rgbSolid = !gradient;
                line.y = next;
                if (layer.rgbSolid)
                    DrawHueSlider(line, UiText.T("color"), ref layer.rgbHue0);
                else
                {
                    next = DrawHueSlider(line, UiText.T("hue_from"), ref layer.rgbHue0);
                    line.y = next;
                    DrawHueSlider(line, UiText.T("hue_to"), ref layer.rgbHue1);
                }
            }
        }

        if (layer.effectId == "camera" || layer.effectId == "points")
        {
            string amt = layer.effectId == "camera" ? UiText.T("far") : UiText.T("force");
            next = DrawLineSlider(line, amt, ref layer.intensity, 0f, 1.5f);
            if (layer.effectId == "points")
            {
                line.y = next;
                DrawToggle(line, UiText.T("keep_flying"), ref layer.pointsFree);
            }
        }
    }

    void ApplyLayerPointer(Rect area, System.Collections.Generic.IReadOnlyList<EffectLayer> layers, float startY, float rowH, float gap, float pitch)
    {
        int pointerId = GUIUtility.GetControlID(FocusType.Passive);
        Event e = Event.current;
        if (_confirmObjectId >= 0)
            return;
        bool pointerUp = e.type == EventType.MouseUp || e.rawType == EventType.MouseUp;
        if (_layerDrag >= 0 && (pointerUp || (e.type == EventType.Repaint && !Input.GetMouseButton(0))))
        {
            FinishLayerDrag(layers);
            if (GUIUtility.hotControl == pointerId)
                GUIUtility.hotControl = 0;
            if (pointerUp)
                e.Use();
            return;
        }
        if (e.button != 0 && e.type != EventType.Repaint)
            return;

        if (e.type == EventType.MouseDown && _layerDrag < 0)
        {
            float y = startY;
            for (int i = 0; i < layers.Count; i++)
            {
                Rect row = new Rect(area.x, y, area.width, rowH);
                Rect toggle = new Rect(row.x + 26f, row.y, 30f, row.height);
                Rect dismiss = new Rect(row.xMax - 30f, row.y, 30f, row.height);
                if (row.Contains(e.mousePosition) && !toggle.Contains(e.mousePosition) && !dismiss.Contains(e.mousePosition))
                {
                    _layerDrag = i;
                    _layerDragFrom = i;
                    _layerDragging = false;
                    _layerPress = e.mousePosition;
                    _layerGrab = e.mousePosition.y - y;
                    _selectedLayer = i;
                    GUIUtility.hotControl = pointerId;
                    e.Use();
                    break;
                }
                y += LayerBlockSpan(layers[i], i, rowH, gap);
            }
            return;
        }

        if (_layerDrag < 0 || _layerDrag >= layers.Count)
            return;

        if (e.type == EventType.MouseDrag)
        {
            if (!_layerDragging && (e.mousePosition - _layerPress).sqrMagnitude > 9f)
                _layerDragging = true;
            if (_layerDragging)
            {
                float top = e.mousePosition.y - _layerGrab;
                int target = Mathf.Clamp(Mathf.RoundToInt((top - _stackOrigin) / pitch), 0, layers.Count - 1);
                if (target != _layerDrag)
                    MoveLayerSelection(_layerDrag, target);
            }
            e.Use();
        }
    }

    void FinishLayerDrag(System.Collections.Generic.IReadOnlyList<EffectLayer> layers)
    {
        int index = _layerDrag;
        bool dragged = _layerDragging;
        int from = _layerDragFrom;
        _layerDrag = -1;
        _layerDragFrom = -1;
        _layerDragging = false;
        if (dragged && from >= 0 && from != index && layers != null && index >= 0 && index < layers.Count && layers[index] != null)
            SessionLog.Action("слой «" + _video.TitleOf(layers[index].effectId) + "»  " + (from + 1) + " → " + (index + 1));
        if (!dragged)
            ToggleLayerOpen(index);
    }

    void ToggleLayerOpen(int index)
    {
        VisualObject obj = SelectedObject();
        if (obj == null || obj.layers == null || index < 0 || index >= obj.layers.Count)
            return;
        _selectedLayer = index;
        bool close = _openLayer == index;
        _openLayer = close ? -1 : index;
        SessionLog.Action((close ? "закрыт слой  " : "открыт слой  ") + _video.TitleOf(obj.layers[index].effectId));
        int band = FindBandForLayer(obj.layers[index].id);
        if (band >= 0)
            _selectedBand = band;
    }

    void MoveLayerSelection(int from, int to)
    {
        VisualObject obj = SelectedObject();
        if (obj == null)
            return;
        _video.MoveLayer(obj.id, from, to);
        _openLayer = RemapIndex(_openLayer, from, to);
        _selectedLayer = RemapIndex(_selectedLayer, from, to);
        _layerDrag = to;
    }

    static int RemapIndex(int index, int from, int to)
    {
        if (index < 0)
            return index;
        if (index == from)
            return to;
        if (from < to && index > from && index <= to)
            return index - 1;
        if (to < from && index >= to && index < from)
            return index + 1;
        return index;
    }

    int ObjectInsertIndex(float startY, float pointerY, float rowH, int from)
    {
        var objects = _video.Objects;
        const float layerH = 42f;
        const float gap = 10f;
        float cursor = startY;
        int placedBefore = 0;
        for (int i = 0; i < objects.Count; i++)
        {
            if (i == from)
                continue;
            float h = ObjectBlockHeight(objects[i], i, rowH, layerH, gap);
            if (pointerY > cursor + h * 0.5f)
                placedBefore++;
            cursor += h;
        }
        return placedBefore;
    }

    void DrawDeckChrome(Rect r, bool nested)
    {
        Color fill;
        Color stroke;
        if (_whitePaper)
        {
            fill = new Color(0f, 0f, 0f, nested ? 0.045f : 0.03f);
            stroke = new Color(0f, 0f, 0f, nested ? 0.28f : 0.16f);
        }
        else
        {
            fill = new Color(1f, 1f, 1f, nested ? 0.05f : 0.035f);
            stroke = new Color(1f, 1f, 1f, nested ? 0.24f : 0.14f);
        }
        Fill(r, fill);
        Stroke(r, stroke, 1f);
    }

    bool DrawDismiss(Rect row, bool armed)
    {
        Rect hit = new Rect(row.xMax - 26f, row.y + (row.height - 22f) * 0.5f, 22f, 22f);
        var style = new GUIStyle(_btnSm)
        {
            fontSize = 16,
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Normal
        };
        Color ink = Ink();
        style.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.42f);
        style.hover.textColor = ColAccent;
        style.active.textColor = ColAccent;
        if (!armed)
        {
            if (Event.current.type == EventType.Repaint)
                GUI.Label(hit, "×", style);
            return false;
        }
        return GUI.Button(hit, "×", style);
    }

    void DrawDeleteConfirm()
    {
        if (_confirmObjectId < 0 || _video == null)
            return;
        VisualObject obj = _video.FindObject(_confirmObjectId);
        if (obj == null)
        {
            _confirmObjectId = -1;
            return;
        }

        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, _whitePaper ? 0.28f : 0.55f));
        Rect card = new Rect((Screen.width - 400f) * 0.5f, (Screen.height - 160f) * 0.5f, 400f, 160f);
        Fill(card, _whitePaper ? new Color(0.96f, 0.96f, 0.96f, 1f) : ColPanel);
        Stroke(card, _whitePaper ? new Color(0f, 0f, 0f, 0.2f) : ColStroke, 1f);

        var title = new GUIStyle(_body)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
        title.normal.textColor = Ink();
        string name = BassGlitchVideo.ObjectTitle(obj.kind);
        GUI.Label(new Rect(card.x + 18f, card.y + 16f, card.width - 36f, 56f),
            UiText.F("delete_ask", name), title);

        float bw = 120f;
        float by = card.yMax - 52f;
        Rect yes = new Rect(card.x + 28f, by, bw, 32f);
        Rect no = new Rect(card.xMax - 28f - bw, by, bw, 32f);
        Stroke(yes, ColAccent, 1f);
        Stroke(no, new Color(Ink().r, Ink().g, Ink().b, 0.35f), 1f);

        var yesStyle = new GUIStyle(_btnSm) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
        yesStyle.normal.textColor = ColAccent;
        yesStyle.hover.textColor = ColAccent;
        yesStyle.active.textColor = ColAccent;
        var noStyle = new GUIStyle(_btnSm) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
        Color ink = Ink();
        noStyle.normal.textColor = ink;
        noStyle.hover.textColor = ink;
        noStyle.active.textColor = ink;
        if (GUI.Button(yes, UiText.T("delete"), yesStyle))
        {
            CommitDeleteObject(obj);
            GUIUtility.ExitGUI();
        }
        if (GUI.Button(no, UiText.T("cancel"), noStyle))
        {
            _confirmObjectId = -1;
            SessionLog.Action("удаление отменено");
        }

        Event e = Event.current;
        if (e.type == EventType.MouseDown && !card.Contains(e.mousePosition))
        {
            _confirmObjectId = -1;
            e.Use();
        }
    }

    void DrawGrip(Rect r, Color ink, bool hot)
    {
        float cx = r.x + r.width * 0.5f;
        float cy = r.y + r.height * 0.5f;
        Color dot = ink;
        dot.a = hot ? 0.95f : 0.4f;
        const float dx = 3.4f;
        const float dy = 4.4f;
        for (int col = 0; col < 2; col++)
        {
            for (int row = 0; row < 3; row++)
            {
                float x = cx + (col - 0.5f) * dx;
                float y = cy + (row - 1f) * dy;
                DrawDisc(new Vector2(x, y), 1.6f, dot);
            }
        }
    }

    void DrawLayerCatalog(Rect area)
    {
        const float rowH = 42f;
        const float gap = 10f;
        int count = BassGlitchVideo.CatalogCount + 1;
        float total = count * rowH + (count - 1) * gap;
        float y = total <= area.height ? area.y + (area.height - total) * 0.5f : area.y;
        float top = y;
        float backLimit = area.yMax - rowH;
        Color ink = Ink();
        for (int i = 0; i < BassGlitchVideo.CatalogCount; i++)
        {
            if (y > backLimit - rowH - gap)
                break;
            var name = new GUIStyle(_btnSm)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 0, 0)
            };
            name.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.85f);
            name.hover.textColor = ink;
            string effectId = BassGlitchVideo.CatalogId(i);
            VisualObject owner = SelectedObject();
            if (owner != null && !BassGlitchVideo.EffectFits(owner.kind, effectId))
                continue;
            if (GUI.Button(new Rect(area.x, y, area.width, rowH), BassGlitchVideo.CatalogTitle(i), name) && _video != null && owner != null)
            {
                _video.AddLayer(owner.id, effectId);
                SessionLog.Action("добавлен слой  " + BassGlitchVideo.CatalogTitle(i));
                _selectedObject = _openObject >= 0 ? _openObject : _selectedObject;
                owner = SelectedObject();
                _selectedLayer = owner != null && owner.layers != null ? owner.layers.Count - 1 : 0;
                _openLayer = _selectedLayer;
                _pickingLayer = false;
            }
            y += rowH + gap;
        }

        var back = new GUIStyle(_btnSm)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(8, 8, 0, 0)
        };
        back.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.45f);
        back.hover.textColor = ink;
        if (y <= area.yMax - rowH && GUI.Button(new Rect(area.x, y, area.width, rowH), UiText.T("back"), back))
            _pickingLayer = false;
        y += rowH;
        _listRect = new Rect(area.x - 8f, top - 8f, area.width + 16f, Mathf.Max(rowH, y - top) + 16f);
    }

    void DrawHideCatalog(Rect area)
    {
        const float rowH = 42f;
        const float gap = 10f;
        var rows = new List<EffectLayer>();
        var objects = _video != null ? _video.Objects : null;
        if (objects != null)
        {
            for (int o = 0; o < objects.Count; o++)
            {
                VisualObject obj = objects[o];
                if (obj == null || obj.layers == null)
                    continue;
                for (int i = 0; i < obj.layers.Count; i++)
                {
                    EffectLayer layer = obj.layers[i];
                    if (layer != null && layer.effectId == "hide" && layer.id != _hideHostId)
                        rows.Add(layer);
                }
            }
        }
        int count = rows.Count + 1;
        float content = count * rowH + Mathf.Max(0, count - 1) * gap;
        Event wheel = Event.current;
        if (wheel.type == EventType.ScrollWheel && area.Contains(wheel.mousePosition))
        {
            _listScroll += wheel.delta.y * 36f;
            wheel.Use();
        }
        _listScroll = Mathf.Clamp(_listScroll, 0f, Mathf.Max(0f, content - area.height));
        float y = area.y - _listScroll;
        Color ink = Ink();
        var name = new GUIStyle(_btnSm)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(8, 8, 0, 0),
            clipping = TextClipping.Clip
        };
        name.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.85f);
        name.hover.textColor = ink;
        if (rows.Count == 0 && y < area.yMax)
        {
            var hint = new GUIStyle(_clip) { fontSize = 13, wordWrap = true };
            hint.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.55f);
            GUI.Label(new Rect(area.x, y, area.width, rowH), UiText.T("hide_none"), hint);
            y += rowH + gap;
        }
        for (int i = 0; i < rows.Count; i++)
        {
            if (y + rowH <= area.y)
            {
                y += rowH + gap;
                continue;
            }
            if (y >= area.yMax)
                break;
            EffectLayer layer = rows[i];
            if (GUI.Button(new Rect(area.x, y, area.width, rowH), HideRuleLabel(layer.id, true), name))
            {
                AddHideWatch(_hideHostId, layer.id);
                CloseHidePick();
            }
            y += rowH + gap;
        }
        var back = new GUIStyle(_btnSm) { fontSize = 14, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 0, 0) };
        back.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.45f);
        back.hover.textColor = ink;
        if (y < area.yMax && GUI.Button(new Rect(area.x, y, area.width, rowH), UiText.T("back"), back))
            CloseHidePick();
        y += rowH;
        _listRect = new Rect(area.x - 8f, area.y - 8f, area.width + 16f, area.height + 16f);
    }

    static int HideRuleCount(EffectLayer layer)
    {
        if (layer == null || layer.hideWatch == null)
            return 0;
        int n = 0;
        for (int i = 0; i < layer.hideWatch.Length; i++)
            if (layer.hideWatch[i] > 0)
                n++;
        return n;
    }

    float DrawHideRules(Rect area, float y, EffectLayer layer)
    {
        if (layer == null)
            return y;
        if (layer.hideWatch != null)
        {
            for (int i = 0; i < layer.hideWatch.Length; i++)
            {
                if (layer.hideWatch[i] <= 0)
                    continue;
                bool when = layer.hideWhen == null || i >= layer.hideWhen.Length || layer.hideWhen[i];
                string label = HideRuleLabel(layer.hideWatch[i], when);
                float killW = 22f;
                var row = new GUIStyle(_btnSm)
                {
                    fontSize = 13,
                    alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Clip,
                    padding = new RectOffset(2, 4, 0, 0)
                };
                Color ink = Ink();
                row.normal.textColor = ink;
                row.hover.textColor = ink;
                if (GUI.Button(new Rect(area.x, y, Mathf.Max(40f, area.width - killW - 4f), 26f), label, row))
                {
                    EnsureHideWhen(layer);
                    layer.hideWhen[i] = !when;
                    SessionLog.Action(layer.hideWhen[i] ? "условие скрытия  работает" : "условие скрытия  молчит");
                }
                if (GUI.Button(new Rect(area.xMax - killW, y, killW, 26f), "×", _btnSm))
                {
                    RemoveHideWatch(layer, i);
                    GUIUtility.ExitGUI();
                }
                y += 30f;
            }
        }
        string bind = UiText.T("hide_bind");
        float w = Mathf.Min(area.width, Fit(bind, 96f, area.width));
        if (GUI.Button(new Rect(area.x, y, w, 26f), bind, _btnSm))
        {
            _hideHostId = layer.id;
            _hideListScroll = _listScroll;
            _listScroll = 0f;
            _pickingHide = true;
            _pickingLayer = false;
            _pickingObject = false;
            _pickingFont = false;
            SessionLog.Action("выбор скрытия");
        }
        return y + 30f;
    }

    string HideRuleLabel(int layerId, bool when)
    {
        string who = "";
        if (_video != null && layerId > 0)
        {
            VisualObject owner = _video.OwnerOf(layerId);
            string home = owner != null ? BassGlitchVideo.ObjectTitle(owner.kind) : "";
            int objectNumber = 0;
            var objects = _video.Objects;
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i] == owner)
                    objectNumber = i + 1;
            }
            int number = _video.LayerNumber(layerId);
            string effect = _video.TitleOf("hide");
            if (objectNumber > 0)
                home = home + " " + objectNumber;
            who = number > 0 ? home + "  " + effect + " " + number : home + "  " + effect;
        }
        string state = UiText.T(when ? "hide_works" : "hide_idle");
        return string.IsNullOrEmpty(who) ? state : who + "  ·  " + state;
    }

    void AddHideWatch(int hostId, int otherId)
    {
        if (_video == null || hostId <= 0 || otherId <= 0 || hostId == otherId)
            return;
        EffectLayer host = FindLayer(hostId);
        if (host == null || host.effectId != "hide")
            return;
        int n = host.hideWatch == null ? 0 : host.hideWatch.Length;
        for (int i = 0; i < n; i++)
            if (host.hideWatch[i] == otherId)
                return;
        var ids = new int[n + 1];
        var when = new bool[n + 1];
        for (int i = 0; i < n; i++)
        {
            ids[i] = host.hideWatch[i];
            when[i] = host.hideWhen == null || i >= host.hideWhen.Length || host.hideWhen[i];
        }
        ids[n] = otherId;
        when[n] = true;
        host.hideWatch = ids;
        host.hideWhen = when;
        SessionLog.Action("скрытие привязано  " + HideRuleLabel(otherId, true));
    }

    static void EnsureHideWhen(EffectLayer layer)
    {
        int n = layer.hideWatch == null ? 0 : layer.hideWatch.Length;
        if (layer.hideWhen != null && layer.hideWhen.Length == n)
            return;
        var when = new bool[n];
        for (int i = 0; i < n; i++)
            when[i] = layer.hideWhen == null || i >= layer.hideWhen.Length || layer.hideWhen[i];
        layer.hideWhen = when;
    }

    static void RemoveHideWatch(EffectLayer layer, int index)
    {
        if (layer == null || layer.hideWatch == null || index < 0 || index >= layer.hideWatch.Length)
            return;
        int n = layer.hideWatch.Length - 1;
        if (n <= 0)
        {
            layer.hideWatch = null;
            layer.hideWhen = null;
            SessionLog.Action("привязка скрытия снята");
            return;
        }
        var ids = new int[n];
        var when = new bool[n];
        int w = 0;
        for (int i = 0; i < layer.hideWatch.Length; i++)
        {
            if (i == index)
                continue;
            ids[w] = layer.hideWatch[i];
            when[w] = layer.hideWhen == null || i >= layer.hideWhen.Length || layer.hideWhen[i];
            w++;
        }
        layer.hideWatch = ids;
        layer.hideWhen = when;
        SessionLog.Action("привязка скрытия снята");
    }

    void CloseHidePick()
    {
        if (!_pickingHide && _hideListScroll < 0f)
            return;
        _pickingHide = false;
        _hideHostId = 0;
        if (_hideListScroll >= 0f)
            _listScroll = _hideListScroll;
        _hideListScroll = -1f;
    }

    EffectLayer FindLayer(int layerId)
    {
        if (_video == null)
            return null;
        VisualObject owner = _video.OwnerOf(layerId);
        if (owner == null || owner.layers == null)
            return null;
        for (int i = 0; i < owner.layers.Count; i++)
            if (owner.layers[i] != null && owner.layers[i].id == layerId)
                return owner.layers[i];
        return null;
    }

    float DrawLineSlider(Rect r, string label, ref float value, float min, float max)
    {
        Color ink = Ink();
        const float labelW = 96f;
        var lab = new GUIStyle(_clip)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft
        };
        lab.normal.textColor = ink;
        GUI.Label(new Rect(r.x, r.y, labelW, r.height), label.ToUpperInvariant(), lab);

        float x0 = r.x + labelW;
        float x1 = r.xMax - 7f;
        float cy = r.y + r.height * 0.5f;
        Color track = ink;
        track.a = 0.45f;
        DrawLine(new Vector2(x0, cy), new Vector2(x1, cy), track);

        float t = Mathf.InverseLerp(min, max, Mathf.Clamp(value, min, max));
        DrawDisc(new Vector2(Mathf.Lerp(x0, x1, t), cy), 5.5f, ink);

        Rect hit = new Rect(x0 - 6f, r.y, (x1 - x0) + 14f, r.height);
        Event e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && hit.Contains(e.mousePosition))
        {
            value = Mathf.Lerp(min, max, Mathf.Clamp01(Mathf.InverseLerp(x0, x1, e.mousePosition.x)));
            NoteKnob(label, value);
            e.Use();
        }

        return r.yMax + 2f;
    }

    float DrawAngleDial(Rect r, ref float degrees)
    {
        Color ink = Ink();
        const float labelW = 96f;
        var lab = new GUIStyle(_clip)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft
        };
        lab.normal.textColor = ink;
        GUI.Label(new Rect(r.x, r.y, labelW, r.height), UiText.T("aim").ToUpperInvariant(), lab);

        float side = Mathf.Min(r.height - 8f, r.width - labelW);
        float radius = Mathf.Max(8f, side * 0.5f - 10f);
        float cx = r.x + labelW + side * 0.5f;
        float cy = r.y + r.height * 0.5f;
        DrawRing(new Vector2(cx, cy), radius, ink);

        float rad = degrees * Mathf.Deg2Rad;
        var thumb = new Vector2(cx + Mathf.Cos(rad) * radius, cy - Mathf.Sin(rad) * radius);
        Color spoke = ink;
        spoke.a = 0.45f;
        DrawLine(new Vector2(cx, cy), thumb, spoke);
        DrawDisc(thumb, 5.5f, ink);

        Event e = Event.current;
        Vector2 m = e.mousePosition;
        float dx = m.x - cx;
        float dy = m.y - cy;
        bool hit = dx * dx + dy * dy <= (radius + 16f) * (radius + 16f);
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && hit)
        {
            float deg = Mathf.Atan2(-dy, dx) * Mathf.Rad2Deg;
            if (deg < 0f)
                deg += 360f;
            degrees = deg;
            NoteKnob("aim", degrees);
            e.Use();
        }

        return r.yMax + 2f;
    }

    void DrawRing(Vector2 c, float radius, Color ink)
    {
        EnsureLine();
        if (_lineMat == null)
            return;

        ink.a = 0.45f;
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
        _lineMat.SetPass(0);
        GL.Begin(GL.LINES);
        GL.Color(ink);
        const int steps = 48;
        for (int i = 0; i < steps; i++)
        {
            float a0 = (i / (float)steps) * Mathf.PI * 2f;
            float a1 = ((i + 1) / (float)steps) * Mathf.PI * 2f;
            Vector2 p0 = new Vector2(c.x + Mathf.Cos(a0) * radius, c.y + Mathf.Sin(a0) * radius);
            Vector2 p1 = new Vector2(c.x + Mathf.Cos(a1) * radius, c.y + Mathf.Sin(a1) * radius);
            if (!ClipSeg(ref p0, ref p1))
                continue;
            GL.Vertex3(p0.x, p0.y, 0f);
            GL.Vertex3(p1.x, p1.y, 0f);
        }
        GL.End();
        GL.PopMatrix();
    }

    float DrawToggle(Rect r, string label, ref bool on)
    {
        Color ink = Ink();
        var style = new GUIStyle(_btnSm)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(2, 8, 0, 0)
        };
        style.normal.textColor = on ? ink : new Color(ink.r, ink.g, ink.b, 0.38f);
        style.hover.textColor = ink;
        style.active.textColor = ink;
        if (GUI.Button(r, (on ? label + " ●" : label).ToUpperInvariant(), style))
        {
            on = !on;
            SessionLog.Action(label + (on ? "  включено" : "  выключено"));
        }
        return r.yMax + 2f;
    }

    float DrawHueSlider(Rect r, string label, ref float value)
    {
        Color ink = Ink();
        const float labelW = 96f;
        var lab = new GUIStyle(_clip)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft
        };
        lab.normal.textColor = ink;
        GUI.Label(new Rect(r.x, r.y, labelW, r.height), label.ToUpperInvariant(), lab);

        float x0 = r.x + labelW;
        float x1 = r.xMax - 7f;
        float cy = r.y + r.height * 0.5f;
        DrawHueTrack(new Vector2(x0, cy), new Vector2(x1, cy));

        float t = Mathf.Repeat(value, 1f);
        var thumb = new Vector2(Mathf.Lerp(x0, x1, t), cy);
        DrawDisc(thumb, 6.4f, ink);
        DrawDisc(thumb, 4.2f, Color.HSVToRGB(t, 1f, 1f));

        Rect hit = new Rect(x0 - 6f, r.y, (x1 - x0) + 14f, r.height);
        Event e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && hit.Contains(e.mousePosition))
        {
            value = Mathf.Clamp01(Mathf.InverseLerp(x0, x1, e.mousePosition.x));
            NoteKnob(label, value);
            e.Use();
        }

        return r.yMax + 2f;
    }

    void DrawHueTrack(Vector2 a, Vector2 b)
    {
        EnsureLine();
        if (_lineMat == null)
            return;

        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
        _lineMat.SetPass(0);
        GL.Begin(GL.LINES);
        const int steps = 28;
        for (int i = 0; i < steps; i++)
        {
            float t0 = i / (float)steps;
            float t1 = (i + 1) / (float)steps;
            Vector2 p0 = Vector2.Lerp(a, b, t0);
            Vector2 p1 = Vector2.Lerp(a, b, t1);
            if (!ClipSeg(ref p0, ref p1))
                continue;
            GL.Color(Color.HSVToRGB(t0, 1f, 1f));
            GL.Vertex3(p0.x, p0.y, 0f);
            GL.Vertex3(p1.x, p1.y, 0f);
        }
        GL.End();
        GL.PopMatrix();
    }

    float DrawPair(Rect r, string label, string left, string right, ref bool leftOn)
    {
        Color ink = Ink();
        const float labelW = 96f;
        var lab = new GUIStyle(_clip)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft
        };
        lab.normal.textColor = ink;
        GUI.Label(new Rect(r.x, r.y, labelW, r.height), label.ToUpperInvariant(), lab);

        float gap = 6f;
        float x0 = r.x + labelW;
        float w = Mathf.Max(36f, (r.xMax - x0 - gap) * 0.5f);
        var option = new GUIStyle(_btnSm)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(2, 2, 0, 0)
        };
        option.hover.textColor = ink;
        option.active.textColor = ink;
        string leftLabel = (leftOn ? left + " ●" : left).ToUpperInvariant();
        string rightLabel = (leftOn ? right : right + " ●").ToUpperInvariant();
        option.normal.textColor = leftOn ? ink : new Color(ink.r, ink.g, ink.b, 0.38f);
        if (GUI.Button(new Rect(x0, r.y, w, r.height), leftLabel, option) && !leftOn)
        {
            leftOn = true;
            SessionLog.Action(label + "  " + left);
        }
        option.normal.textColor = leftOn ? new Color(ink.r, ink.g, ink.b, 0.38f) : ink;
        if (GUI.Button(new Rect(x0 + w + gap, r.y, w, r.height), rightLabel, option) && leftOn)
        {
            leftOn = false;
            SessionLog.Action(label + "  " + right);
        }
        return r.yMax + 2f;
    }

    float DrawTrio(Rect r, string label, string a, string b, string c, ref int pick)
    {
        Color ink = Ink();
        const float labelW = 44f;
        var lab = new GUIStyle(_clip)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft
        };
        lab.normal.textColor = ink;
        GUI.Label(new Rect(r.x, r.y, labelW, r.height), label.ToUpperInvariant(), lab);

        float gap = 4f;
        float x0 = r.x + labelW;
        float w = Mathf.Max(28f, (r.xMax - x0 - gap * 2f) / 3f);
        var option = new GUIStyle(_btnSm)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        option.hover.textColor = ink;
        option.active.textColor = ink;
        string[] names = { a, b, c };
        for (int i = 0; i < 3; i++)
        {
            bool on = pick == i;
            option.normal.textColor = on ? ink : new Color(ink.r, ink.g, ink.b, 0.38f);
            string caption = (on ? names[i] + " ●" : names[i]).ToUpperInvariant();
            if (GUI.Button(new Rect(x0 + i * (w + gap), r.y, w, r.height), caption, option) && !on)
            {
                pick = i;
                SessionLog.Action(label + "  " + names[i]);
            }
        }
        return r.yMax + 2f;
    }

    void DrawDockHeader(Rect r)
    {
        float h = r.height;
        string fullLabel = UiText.T("fullscreen");
        string paperLabel = UiText.T(_whitePaper ? "paper_white" : "paper_black");
        string frontLabel = UiText.T("front");
        string soundLabel = UiText.T("sound");
        float fullW = Fit(fullLabel, 96f, 168f);
        float liveW = 72f;
        float paperW = Fit(paperLabel, 88f, 140f);
        float homeW = Fit(frontLabel, 56f, 96f);
        float soundW = Fit(soundLabel, 48f, 88f);
        Rect full = new Rect(r.xMax - fullW, r.y, fullW, h);
        Rect live = new Rect(full.x - 8f - liveW, r.y, liveW, h);
        Rect paper = new Rect(live.x - 8f - paperW, r.y, paperW, h);
        Rect home = new Rect(paper.x - 6f - homeW, r.y, homeW, h);
        float captionEnd = home.x - 8f;

        float x = r.x;
        GUI.Label(new Rect(x, r.y, 118f, h), "DropGlitch", _h2);
        x += 122f;

        string fileLabel = UiText.T("file");
        float fileW = Fit(fileLabel, 64f, 120f);
        if (GUI.Button(new Rect(x, r.y, fileW, h), fileLabel, _btnSm))
            BrowseAndLoad();
        x += fileW + 4f;

        string galleryLabel = UiText.T(_galleryOpen ? "gallery_on" : "gallery");
        float galleryW = Fit(galleryLabel, 72f, 130f);
        if (GUI.Button(new Rect(x, r.y, galleryW, h), galleryLabel, _btnSm))
        {
            _galleryOpen = !_galleryOpen;
            SessionLog.Action(_galleryOpen ? "галерея открыта" : "галерея закрыта");
        }
        x += galleryW + 4f;

        string projectLabel = UiText.T("project");
        float projectW = Fit(projectLabel, 64f, 120f);
        _projectButtonRect = new Rect(x, r.y, projectW, h);
        if (GUI.Button(_projectButtonRect, projectLabel, _btnSm))
        {
            _projectMenu = !_projectMenu;
            if (_projectMenu)
                _settingsMenu = false;
        }
        x += projectW + 4f;

        string settingsLabel = UiText.T("settings");
        float settingsW = Fit(settingsLabel, 72f, 140f);
        _settingsButtonRect = new Rect(x, r.y, settingsW, h);
        if (GUI.Button(_settingsButtonRect, settingsLabel, _btnSm))
        {
            _settingsMenu = !_settingsMenu;
            if (_settingsMenu)
                _projectMenu = false;
        }
        x += settingsW + 6f;

        if (_library.Count > 1 && x + 56f < captionEnd)
        {
            if (GUI.Button(new Rect(x, r.y, 24f, h), "‹", _btnSm))
                StepMedia(-1);
            x += 28f;
            if (GUI.Button(new Rect(x, r.y, 24f, h), "›", _btnSm))
                StepMedia(1);
            x += 28f;
        }

        if (captionEnd - x > 220f)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            float bx = captionEnd - soundW;
            if (GUI.Button(new Rect(bx, r.y, soundW, h), soundLabel, _btnSm))
            {
                if (_external != null) _external.RestartTap();
                _status = UiText.T("capture_restarted");
                SessionLog.Action("перезапуск захвата звука");
            }
#else
            float bx = captionEnd - 64f - 6f - soundW;
            if (GUI.Button(new Rect(bx, r.y, soundW, h), soundLabel, _btnSm))
            {
                if (_external != null) _external.EnsureHelperRunning();
                _status = UiText.T("tap_restarted");
                SessionLog.Action("перезапуск захвата звука");
            }
            if (GUI.Button(new Rect(bx + soundW + 6f, r.y, 64f, h), "Loop", _btnSm))
            {
                SessionLog.Action("настройка Loop");
                SetupMultiOut();
            }
#endif
            captionEnd = bx - 8f;
        }

        string caption = !string.IsNullOrEmpty(_status)
            ? _status
            : CurrentMediaName();
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (_external != null && !string.IsNullOrEmpty(_external.TapError))
            caption = _external.TapError;
#endif
        GUI.Label(new Rect(x, r.y, Mathf.Max(0f, captionEnd - x), h), caption, _clip);

        var paperStyle = new GUIStyle(_btnSm);
        paperStyle.normal.textColor = _whitePaper ? Color.black : Color.white;
        paperStyle.hover.textColor = paperStyle.normal.textColor;
        paperStyle.active.textColor = paperStyle.normal.textColor;
        if (GUI.Button(home, frontLabel, _btnSm) && _video != null)
        {
            _video.ResetOrbit();
            SessionLog.Action("вид прямо");
        }
        if (GUI.Button(paper, paperLabel, paperStyle))
        {
            _whitePaper = !_whitePaper;
            if (_video != null)
                _video.SetBackdropColor(_whitePaper ? Color.white : Color.black);
            SessionLog.Action(_whitePaper ? "фон белый" : "фон чёрный");
        }

        bool fresh = _external != null && _external.HasFreshData;
        var liveStyle = new GUIStyle(_clip)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
        liveStyle.normal.textColor = fresh ? ColLive : new Color(1f, 0.55f, 0.3f);
        GUI.Label(live, fresh ? "LIVE" : "TAP", liveStyle);

        if (GUI.Button(full, fullLabel, _btnSm))
            EnterPerformance();
    }

    GUIStyle CutStyle(bool on)
    {
        Color ink = Ink();
        var style = new GUIStyle(_btnSm);
        style.normal.textColor = on ? ink : new Color(ink.r, ink.g, ink.b, 0.38f);
        style.hover.textColor = ink;
        style.active.textColor = ink;
        return style;
    }

    string CurrentMediaName()
    {
        if (_selectedMedia >= 0 && _selectedMedia < _library.Count)
            return Path.GetFileName(_library[_selectedMedia]);
        if (_video != null && !string.IsNullOrEmpty(_video.CurrentPath))
            return Path.GetFileName(_video.CurrentPath);
        return UiText.T("no_file");
    }

    void StepMedia(int delta)
    {
        if (_library.Count == 0 || _video == null) return;
        int index = _selectedMedia;
        if (index < 0) index = 0;
        index = (index + delta + _library.Count) % _library.Count;
        _selectedMedia = index;
        if (_video.LoadMedia(_library[index]))
            _status = Path.GetFileName(_library[index]);
    }

    bool IntervalOnFrequencies(AudioBandBinding b)
    {
        if (b == null || _video == null)
            return true;
        bool any = false;
        if (ListenerVisible(b.layerId))
            any = true;
        if (b.share != null)
        {
            for (int i = 0; i < b.share.Length; i++)
                if (ListenerVisible(b.share[i]))
                    any = true;
        }
        return any;
    }

    bool ListenerVisible(int layerId)
    {
        if (layerId <= 0 || _video == null)
            return false;
        VisualObject owner = _video.OwnerOf(layerId);
        if (owner != null && _freqHideObjects.Contains(owner.id))
            return false;
        return !_freqHideLayers.Contains(layerId);
    }

    bool BandLive(AudioBandBinding band)
    {
        if (band == null)
            return false;
        if (LayerEnabled(band.layerId))
            return true;
        if (band.share == null)
            return false;
        for (int i = 0; i < band.share.Length; i++)
            if (LayerEnabled(band.share[i]))
                return true;
        return false;
    }

    string BandCaption(AudioBandBinding band)
    {
        if (band == null || _video == null)
            return "";
        string text = ListenerLabel(band.layerId);
        if (band.share == null)
            return text;
        for (int i = 0; i < band.share.Length; i++)
        {
            if (band.share[i] <= 0 || band.share[i] == band.layerId)
                continue;
            string next = ListenerLabel(band.share[i]);
            if (string.IsNullOrEmpty(next))
                continue;
            text = string.IsNullOrEmpty(text) ? next : text + "  ·  " + next;
        }
        return text;
    }

    string ListenerLabel(int layerId)
    {
        if (_video == null || layerId <= 0)
            return "";
        VisualObject owner = _video.OwnerOf(layerId);
        string home = owner != null ? BassGlitchVideo.ObjectTitle(owner.kind) : "";
        string effect = "";
        if (owner != null && owner.layers != null)
        {
            for (int i = 0; i < owner.layers.Count; i++)
            {
                EffectLayer layer = owner.layers[i];
                if (layer != null && layer.id == layerId)
                {
                    effect = _video.TitleOf(layer.effectId);
                    break;
                }
            }
        }
        int number = _video.LayerNumber(layerId);
        if (number > 0 && !string.IsNullOrEmpty(effect))
            return home + "  " + effect + " " + number;
        return string.IsNullOrEmpty(effect) ? home : effect;
    }

    static bool TakesBand(EffectLayer layer)
    {
        if (layer == null)
            return false;
        if (layer.effectId == "move" || layer.effectId == "snap")
            return false;
        return !(layer.effectId == "extrude" && layer.extrudeStatic);
    }

    EffectLayer PaintLayer()
    {
        int index = LayerIndexForPaint();
        VisualObject obj = SelectedObject();
        if (obj == null || obj.layers == null || index < 0 || index >= obj.layers.Count)
            return null;
        return obj.layers[index];
    }

    float BandBlockHeight(EffectLayer layer)
    {
        if (!TakesBand(layer) || _rack == null)
            return 0f;
        int n = 0;
        for (int i = 0; i < _rack.Bands.Count; i++)
            if (_rack.Bands[i] != null)
                n++;
        if (n == 0)
            return 0f;
        return 18f + n * 24f;
    }

    float DrawBandLink(Rect area, float y, EffectLayer layer)
    {
        if (BandBlockHeight(layer) <= 0f)
            return y;
        Color ink = Ink();
        var caption = new GUIStyle(_clip) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
        caption.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.55f);
        GUI.Label(new Rect(area.x, y, area.width, 16f), UiText.T("bands_of").ToUpperInvariant(), caption);
        y += 18f;

        const float row = 22f;
        var name = new GUIStyle(_btnSm)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(2, 2, 0, 0)
        };
        name.hover.textColor = ink;
        name.active.textColor = ink;
        for (int i = 0; i < _rack.Bands.Count; i++)
        {
            AudioBandBinding band = _rack.Bands[i];
            if (band == null)
                continue;
            bool mine = band.Drives(layer.id);
            Rect line = new Rect(area.x, y, area.width, row);
            if (mine)
            {
                var lab = new GUIStyle(_clip) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
                lab.normal.textColor = ink;
                float xw = 22f;
                GUI.Label(new Rect(line.x, line.y, line.width - xw - 4f, row), band.RangeLabel, lab);
                if (GUI.Button(new Rect(line.xMax - xw, line.y, xw, row), "×", _btnSm))
                {
                    DetachBand(layer, i);
                    GUIUtility.ExitGUI();
                }
            }
            else
            {
                name.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.55f);
                if (GUI.Button(line, "+  " + band.RangeLabel, name))
                {
                    BindExtra(layer, band);
                    GUIUtility.ExitGUI();
                }
            }
            y += 24f;
        }
        return y;
    }

    void BindExtra(EffectLayer layer, AudioBandBinding target)
    {
        if (layer == null || target == null || _rack == null || !TakesBand(layer))
            return;
        if (!target.AddListener(layer.id))
            return;
        _freqHideLayers.Remove(layer.id);
        VisualObject owner = _video != null ? _video.OwnerOf(layer.id) : null;
        if (owner != null)
            _freqHideObjects.Remove(owner.id);
        _status = UiText.T("band_bound");
        SessionLog.Action("привязан диапазон  " + (_video != null ? _video.TitleOf(layer.effectId) : layer.effectId) + "  " + target.RangeLabel);
    }

    void DetachBand(EffectLayer layer, int bandIndex)
    {
        if (layer == null || _rack == null || bandIndex < 0 || bandIndex >= _rack.Bands.Count)
            return;
        AudioBandBinding band = _rack.Bands[bandIndex];
        if (band == null)
            return;
        string range = band.RangeLabel;
        if (band.RemoveListener(layer.id))
            _rack.RemoveAt(bandIndex);
        _status = UiText.T("band_free");
        SessionLog.Action("снят диапазон  " + (_video != null ? _video.TitleOf(layer.effectId) : layer.effectId) + "  " + range);
    }

    void ToggleCouple(int bandIndex)
    {
        if (_rack == null || bandIndex < 0 || bandIndex >= _rack.Bands.Count)
            return;
        EffectLayer layer = PaintLayer();
        if (layer == null)
        {
            _status = UiText.T("add_layer_first");
            SessionLog.Action("сцепка без слоя");
            return;
        }
        if (!TakesBand(layer))
        {
            if (layer.effectId == "move")
                _status = UiText.T("move_no_band");
            else if (layer.effectId == "snap")
                _status = UiText.T("snap_no_band");
            else
                _status = UiText.T("static_no_band");
            SessionLog.Action(_status);
            return;
        }
        AudioBandBinding target = _rack.Bands[bandIndex];
        _selectedBand = bandIndex;
        if (target.Drives(layer.id))
            Uncouple(layer);
        else
            Couple(layer, target);
    }

    void Couple(EffectLayer layer, AudioBandBinding target)
    {
        if (layer == null || target == null || _rack == null)
            return;
        for (int i = _rack.Bands.Count - 1; i >= 0; i--)
        {
            AudioBandBinding band = _rack.Bands[i];
            if (band == null || ReferenceEquals(band, target) || !band.Drives(layer.id))
                continue;
            if (band.RemoveListener(layer.id))
                _rack.RemoveAt(i);
        }
        target.AddListener(layer.id);
        for (int i = 0; i < _rack.Bands.Count; i++)
        {
            if (ReferenceEquals(_rack.Bands[i], target))
                _selectedBand = i;
        }
        _freqHideLayers.Remove(layer.id);
        VisualObject owner = _video != null ? _video.OwnerOf(layer.id) : null;
        if (owner != null)
            _freqHideObjects.Remove(owner.id);
        _status = UiText.T("coupled");
        SessionLog.Action("сцеплен слой  " + (_video != null ? _video.TitleOf(layer.effectId) : layer.effectId) + "  " + target.RangeLabel);
    }

    void Uncouple(EffectLayer layer)
    {
        if (layer == null || _rack == null)
            return;
        int index = FindBandForLayer(layer.id);
        if (index < 0)
            return;
        AudioBandBinding band = _rack.Bands[index];
        if (band.ListenerCount <= 1)
            return;
        if (band.RemoveListener(layer.id))
            _rack.RemoveAt(index);
        _status = UiText.T("uncouple");
        SessionLog.Action("отцеплен слой  " + (_video != null ? _video.TitleOf(layer.effectId) : layer.effectId));
    }

    static bool HasFreqLayers(System.Collections.Generic.IReadOnlyList<VisualObject> objects)
    {
        if (objects == null)
            return false;
        for (int oi = 0; oi < objects.Count; oi++)
        {
            VisualObject obj = objects[oi];
            if (obj == null || obj.layers == null)
                continue;
            for (int li = 0; li < obj.layers.Count; li++)
                if (obj.layers[li] != null && !string.IsNullOrEmpty(obj.layers[li].effectId))
                    return true;
        }
        return false;
    }

    bool AllFreqHidden(System.Collections.Generic.IReadOnlyList<VisualObject> objects)
    {
        bool any = false;
        for (int oi = 0; oi < objects.Count; oi++)
        {
            VisualObject obj = objects[oi];
            if (obj == null || obj.layers == null)
                continue;
            bool objHidden = _freqHideObjects.Contains(obj.id);
            for (int li = 0; li < obj.layers.Count; li++)
            {
                EffectLayer layer = obj.layers[li];
                if (layer == null || string.IsNullOrEmpty(layer.effectId))
                    continue;
                any = true;
                if (!objHidden && !_freqHideLayers.Contains(layer.id))
                    return false;
            }
        }
        return any;
    }

    void SetAllFreqHidden(System.Collections.Generic.IReadOnlyList<VisualObject> objects, bool hidden)
    {
        if (!hidden)
        {
            _freqHideObjects.Clear();
            _freqHideLayers.Clear();
            SessionLog.Action("на спектре показаны все слои");
            return;
        }
        for (int oi = 0; oi < objects.Count; oi++)
        {
            VisualObject obj = objects[oi];
            if (obj == null || obj.layers == null)
                continue;
            bool listed = false;
            for (int li = 0; li < obj.layers.Count; li++)
            {
                EffectLayer layer = obj.layers[li];
                if (layer == null || string.IsNullOrEmpty(layer.effectId))
                    continue;
                listed = true;
                _freqHideLayers.Add(layer.id);
            }
            if (listed)
                _freqHideObjects.Add(obj.id);
        }
        SessionLog.Action("на спектре скрыты все слои");
    }

    float DrawFreqLayers(Rect spectrum)
    {
        if (_video == null)
            return 0f;
        var objects = _video.Objects;
        const float rowH = 20f;
        const float rowGap = 2f;
        const float gap = 4f;
        const float group = 12f;
        float maxBottom = spectrum.y + rowH * 2f + rowGap;
        float x = spectrum.x;
        float y = spectrum.y;
        bool any = false;
        bool stop = false;
        if (HasFreqLayers(objects))
        {
            bool hidden = AllFreqHidden(objects);
            string toggle = UiText.T(hidden ? "freq_show_all" : "freq_hide_all");
            if (PlaceFreqChip(spectrum, ref x, ref y, rowH, rowGap, maxBottom, toggle, hidden ? 0.45f : 0.95f, out bool toggleClick))
            {
                any = true;
                if (toggleClick)
                    SetAllFreqHidden(objects, !hidden);
                x += gap;
            }
            else
                stop = true;
        }
        for (int oi = 0; oi < objects.Count && !stop; oi++)
        {
            VisualObject obj = objects[oi];
            if (obj == null || obj.layers == null || obj.layers.Count == 0)
                continue;
            bool objHidden = _freqHideObjects.Contains(obj.id);
            string objLabel = (objHidden ? "○ " : "● ") + BassGlitchVideo.ObjectTitle(obj.kind) + "  " + (oi + 1);
            if (!PlaceFreqChip(spectrum, ref x, ref y, rowH, rowGap, maxBottom, objLabel, objHidden ? 0.34f : 0.95f, out bool objClick))
            {
                stop = true;
                break;
            }
            any = true;
            if (objClick)
            {
                if (objHidden)
                    _freqHideObjects.Remove(obj.id);
                else
                    _freqHideObjects.Add(obj.id);
                SessionLog.Action((objHidden ? "показан на спектре  " : "скрыт на спектре  ") + BassGlitchVideo.ObjectTitle(obj.kind));
            }
            x += gap;
            for (int li = 0; li < obj.layers.Count; li++)
            {
                EffectLayer layer = obj.layers[li];
                if (layer == null || string.IsNullOrEmpty(layer.effectId))
                    continue;
                bool layerHidden = _freqHideLayers.Contains(layer.id);
                bool dim = objHidden || layerHidden;
                string layerLabel = (dim ? "○ " : "● ") + _video.TitleOf(layer.effectId) + " " + (li + 1);
                if (!PlaceFreqChip(spectrum, ref x, ref y, rowH, rowGap, maxBottom, layerLabel, dim ? 0.32f : 0.72f, out bool layerClick))
                {
                    stop = true;
                    break;
                }
                if (layerClick)
                {
                    if (dim)
                        ShowFreqLayer(obj, layer);
                    else
                        _freqHideLayers.Add(layer.id);
                    SessionLog.Action((dim ? "показан на спектре  " : "скрыт на спектре  ") + _video.TitleOf(layer.effectId));
                }
                x += gap;
            }
            x += group;
        }
        if (!any)
            return 0f;
        return Mathf.Min(maxBottom, y + rowH) - spectrum.y;
    }

    // A hidden object dims every layer. Showing one lifts that blanket and keeps the others hidden.
    void ShowFreqLayer(VisualObject obj, EffectLayer layer)
    {
        if (layer == null)
            return;
        _freqHideLayers.Remove(layer.id);
        if (obj == null || !_freqHideObjects.Contains(obj.id))
            return;
        _freqHideObjects.Remove(obj.id);
        if (obj.layers == null)
            return;
        for (int i = 0; i < obj.layers.Count; i++)
        {
            EffectLayer other = obj.layers[i];
            if (other == null || other.id == layer.id || string.IsNullOrEmpty(other.effectId))
                continue;
            _freqHideLayers.Add(other.id);
        }
    }

    bool PlaceFreqChip(Rect spectrum, ref float x, ref float y, float rowH, float rowGap, float maxBottom, string label, float alpha, out bool clicked)
    {
        clicked = false;
        var style = new GUIStyle(_btnSm) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
        float w = Mathf.Clamp(style.CalcSize(new GUIContent(label)).x + 8f, 52f, 188f);
        if (x > spectrum.x && x + w > spectrum.xMax)
        {
            x = spectrum.x;
            y += rowH + rowGap;
        }
        if (y + rowH > maxBottom + 0.5f)
            return false;
        Color ink = Ink();
        style.normal.textColor = new Color(ink.r, ink.g, ink.b, alpha);
        style.hover.textColor = ink;
        style.active.textColor = ink;
        clicked = GUI.Button(new Rect(x, y, w, rowH), label, style);
        x += w;
        return true;
    }

    void DrawLiveSpectrum(Rect rect)
    {
        float labelH = Mathf.Clamp(rect.height * 0.18f, 12f, 16f);
        _spectrumLabelH = labelH;
        const float captionH = 16f;
        float layersH = DrawFreqLayers(rect);
        float head = (layersH > 0f ? layersH + 2f : 0f) + captionH;
        Rect plot = new Rect(rect.x, rect.y + head, rect.width, Mathf.Max(8f, rect.height - labelH - head));
        _plotScreen = plot;
        Color ink = Ink();

        float[] bars = _analyzer != null ? _analyzer.Bars : null;
        int n = bars != null ? bars.Length : 0;
        if (n > 1)
            DrawSpectrumLine(plot, bars, ink);
        else
        {
            var empty = new GUIStyle(_body) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            empty.normal.textColor = ink;
            GUI.Label(plot,
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
                UiText.T("no_signal"),
#else
                UiText.T("no_signal_mac"),
#endif
                empty);
        }

        if (_rack != null)
        {
            int selectedPass = -1;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < _rack.Bands.Count; i++)
                {
                    bool selected = i == _selectedBand;
                    if (pass == 0 && selected)
                    {
                        selectedPass = i;
                        continue;
                    }
                    if (pass == 1 && i != selectedPass)
                        continue;
                    var b = _rack.Bands[i];
                    if (!b.enabled || !IntervalOnFrequencies(b)) continue;
                    float x0 = Mathf.Lerp(plot.x, plot.xMax, b.StartNorm);
                    float x1 = Mathf.Lerp(plot.x, plot.xMax, b.EndNorm);
                    bool layerOn = BandLive(b);
                    Color frame = ink;
                    frame.a = !layerOn ? 0.22f : selected ? 1f : 0.4f;
                    Stroke(new Rect(x0, plot.y, Mathf.Max(2f, x1 - x0), plot.height), frame, 1f);
                    DrawIntervalGate(plot, x0, x1, b.gate, frame);
                    DrawIntervalCaption(rect, x0, x1, b, selected, layerOn, rect.y + head - captionH);
                }
            }
        }

        // Hz axis
        DrawHz(rect, 0f, "20 Hz");
        DrawHz(rect, 0.25f, "100");
        DrawHz(rect, 0.45f, "500");
        DrawHz(rect, 0.62f, "2k");
        DrawHz(rect, 0.8f, "8k");
        DrawHz(rect, 1f, "20k");
    }

    bool LayerEnabled(int layerId)
    {
        if (_video == null)
            return true;
        return _video.LayerEnabled(layerId);
    }

    void DrawIntervalGate(Rect plot, float x0, float x1, float gate, Color ink)
    {
        float y = GateToY(plot, gate);
        float left = x0 + 2f;
        float right = Mathf.Max(left + 2f, x1 - 2f);
        DrawLine(new Vector2(left, y), new Vector2(right, y), ink);
        if (right - left > 16f)
            DrawDisc(new Vector2((left + right) * 0.5f, y), 4.5f, ink);
    }

    float GateToY(Rect plot, float gate)
    {
        float visual = Mathf.Pow(Mathf.Clamp01(gate), SpectrumCurve);
        return plot.yMax - Mathf.Max(1f, visual * (plot.height - 4f));
    }

    float YToGate(Rect plot, float y)
    {
        float span = Mathf.Max(1f, plot.height - 4f);
        float visual = Mathf.Clamp01((plot.yMax - y) / span);
        return Mathf.Clamp(Mathf.Pow(visual, 1f / SpectrumCurve), 0f, 0.9f);
    }

    void DrawIntervalCaption(Rect spectrum, float x0, float x1, AudioBandBinding b, bool selected, bool layerOn, float captionY)
    {
        if (_video == null)
            return;
        string text = BandCaption(b);
        var cap = new GUIStyle(_clip) { alignment = TextAnchor.MiddleCenter, fontSize = 12, clipping = TextClipping.Clip };
        Color ink = Ink();
        cap.normal.textColor = new Color(ink.r, ink.g, ink.b, !layerOn ? 0.28f : selected ? 1f : 0.55f);
        const float lw = 420f;
        float mid = (x0 + x1) * 0.5f;
        float lx = Mathf.Clamp(mid - lw * 0.5f, spectrum.x, Mathf.Max(spectrum.x, spectrum.xMax - lw));
        GUI.Label(new Rect(lx, captionY, lw, 16f), text, cap);
    }

    void DrawHz(Rect spectrum, float t, string text)
    {
        float px = Mathf.Lerp(spectrum.x, spectrum.xMax, t);
        var s = new GUIStyle(_mono) { alignment = TextAnchor.UpperCenter, fontSize = 11 };
        GUI.Label(new Rect(px - 28f, spectrum.yMax - _spectrumLabelH, 56f, _spectrumLabelH), text, s);
    }

    void HandleSpectrumInput()
    {
        if (_rack == null || _spectrumScreen.width < 8f) return;

        Event e = Event.current;
        Vector2 m = e.mousePosition;
        Rect plot = _plotScreen;
        if (plot.width < 8f)
            return;
        if (!plot.Contains(m) && _drag == DragKind.None) return;

        float norm = Mathf.Clamp01(Mathf.InverseLerp(plot.x, plot.xMax, m.x));

        if (e.type == EventType.MouseDown && e.button == 0 && plot.Contains(m))
        {
            int hit = HitBand(norm, m, plot, out DragKind kind);
            if (hit >= 0)
            {
                if (e.shift)
                {
                    ToggleCouple(hit);
                    e.Use();
                    return;
                }
                _dragBand = hit;
                _selectedBand = hit;
                _drag = kind;
                _spectrumMoved = false;
                OpenLayerForBand(hit);
            }
            else
            {
                int li = LayerIndexForPaint();
                if (li < 0 || _video == null)
                {
                    _status = UiText.T("add_layer_first");
                    SessionLog.Action("интервал не задан: нет слоя");
                    e.Use();
                    return;
                }
                _drag = DragKind.Paint;
                _spectrumMoved = false;
                _paintStart = norm;
                _selectedLayer = li;
                VisualObject paintObject = SelectedObject();
                EffectLayer layer = paintObject != null && paintObject.layers != null && li < paintObject.layers.Count
                    ? paintObject.layers[li]
                    : null;
                if (layer == null)
                {
                    e.Use();
                    return;
                }
                if (layer.effectId == "move" || layer.effectId == "snap" || (layer.effectId == "extrude" && layer.extrudeStatic))
                {
                    _drag = DragKind.None;
                    if (layer.effectId == "move")
                        _status = UiText.T("move_no_band");
                    else if (layer.effectId == "snap")
                        _status = UiText.T("snap_no_band");
                    else
                        _status = UiText.T("static_no_band");
                    SessionLog.Action(_status);
                    e.Use();
                    return;
                }
                _freqHideLayers.Remove(layer.id);
                if (paintObject != null)
                    _freqHideObjects.Remove(paintObject.id);
                int existing = FindBandForLayer(layer.id);
                if (existing >= 0)
                {
                    var have = _rack.Bands[existing];
                    have.startNorm = norm;
                    have.endNorm = Mathf.Min(1f, norm + 0.03f);
                    have.effectId = layer.effectId;
                    _dragBand = existing;
                }
                else
                {
                    var b = _rack.AddPreset(layer.effectId, AudioBandBinding.NormToHz(norm), AudioBandBinding.NormToHz(norm), layer.effectId, layer.id);
                    b.startNorm = norm;
                    b.endNorm = Mathf.Min(1f, norm + 0.03f);
                    _dragBand = _rack.Bands.Count - 1;
                }
                _selectedBand = _dragBand;
            }
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && _drag != DragKind.None && _dragBand >= 0 && _dragBand < _rack.Bands.Count)
        {
            _spectrumMoved = true;
            var b = _rack.Bands[_dragBand];
            if (_drag == DragKind.Move)
            {
                float width = b.EndNorm - b.StartNorm;
                b.startNorm = Mathf.Clamp01(norm - width * 0.5f);
                b.endNorm = Mathf.Clamp01(b.startNorm + width);
                if (b.endNorm > 1f - 0.0001f) b.startNorm = 1f - width;
            }
            else if (_drag == DragKind.ResizeLeft)
                b.startNorm = Mathf.Min(norm, b.EndNorm - 0.012f);
            else if (_drag == DragKind.ResizeRight)
                b.endNorm = Mathf.Max(norm, b.StartNorm + 0.012f);
            else if (_drag == DragKind.Gate)
                b.gate = YToGate(plot, m.y);
            else if (_drag == DragKind.Paint)
            {
                b.startNorm = Mathf.Min(_paintStart, norm);
                b.endNorm = Mathf.Max(_paintStart, norm);
            }
            e.Use();
        }
        else if (e.type == EventType.MouseUp)
        {
            LogSpectrumRelease();
            _drag = DragKind.None;
            _dragBand = -1;
            _spectrumMoved = false;
        }
    }

    void LogSpectrumRelease()
    {
        if (_drag == DragKind.None || _rack == null || _dragBand < 0 || _dragBand >= _rack.Bands.Count)
            return;
        AudioBandBinding b = _rack.Bands[_dragBand];
        string title = _video != null ? _video.TitleOf(b.effectId) : b.effectId;
        string what;
        if (_drag == DragKind.Paint)
            what = "интервал";
        else if (!_spectrumMoved)
            what = "выбран интервал";
        else if (_drag == DragKind.Move)
            what = "сдвиг интервала";
        else if (_drag == DragKind.Gate)
            what = "порог интервала  " + Num(b.gate);
        else
            what = "край интервала";
        if (_drag == DragKind.Gate)
            SessionLog.Action(what + "  " + title);
        else
            SessionLog.Action(what + "  " + title + "  " + b.RangeLabel);
    }

    void NoteKnob(string name, float value)
    {
        _knob = name;
        _knobValue = value;
    }

    void FlushKnob()
    {
        Event e = Event.current;
        if (e == null || e.type != EventType.MouseUp || e.button != 0 || string.IsNullOrEmpty(_knob))
            return;
        SessionLog.Action("параметр  " + _knob + "  " + Num(_knobValue));
        _knob = null;
    }

    static string Num(float value)
    {
        return value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    int HitBand(float norm, Vector2 mouse, Rect plot, out DragKind kind)
    {
        kind = DragKind.None;
        const float edge = 12f;
        for (int i = _rack.Bands.Count - 1; i >= 0; i--)
        {
            var b = _rack.Bands[i];
            if (!IntervalOnFrequencies(b))
                continue;
            float x0 = Mathf.Lerp(plot.x, plot.xMax, b.StartNorm);
            float x1 = Mathf.Lerp(plot.x, plot.xMax, b.EndNorm);
            if (Mathf.Abs(mouse.x - x0) <= edge) { kind = DragKind.ResizeLeft; return i; }
            if (Mathf.Abs(mouse.x - x1) <= edge) { kind = DragKind.ResizeRight; return i; }
            float gateY = GateToY(plot, b.gate);
            if (mouse.x > x0 && mouse.x < x1 && Mathf.Abs(mouse.y - gateY) <= 10f)
            {
                kind = DragKind.Gate;
                return i;
            }
            if (norm >= b.StartNorm && norm <= b.EndNorm) { kind = DragKind.Move; return i; }
        }
        return -1;
    }

    float Slider(Rect r, float value, float min, float max)
    {
        Fill(r, Hex(0x0A0A0B));
        float t = Mathf.InverseLerp(min, max, value);
        Fill(new Rect(r.x, r.y, r.width * t, r.height), Hex(0x5A5A62));
        float tx = Mathf.Lerp(r.x, r.xMax, t);
        float thumb = Mathf.Clamp(r.height, 8f, 14f);
        Fill(new Rect(tx - thumb * 0.5f, r.y, thumb, r.height), ColText);

        Event e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && r.Contains(e.mousePosition))
        {
            value = Mathf.Lerp(min, max, Mathf.Clamp01(Mathf.InverseLerp(r.x, r.xMax, e.mousePosition.x)));
            e.Use();
            GUI.changed = true;
        }
        return value;
    }

    void BrowseAndLoad()
    {
        string[] picked = NativeFilePicker.PickMediaFiles();
        if (picked == null || picked.Length == 0)
        {
            _status = UiText.T("no_file_picked");
            SessionLog.Action("выбор файла отменён");
            return;
        }
        SessionLog.Action(picked.Length == 1 ? "выбран файл" : "выбрано файлов  " + picked.Length);

        string open = null;
        int added = 0;
        for (int i = 0; i < picked.Length; i++)
        {
            string dest = ImportToGallery(ToFullPath(picked[i]));
            if (string.IsNullOrEmpty(dest))
                continue;
            added++;
            open = dest;
        }
        RefreshGallery();
        RefreshLibrary();
        if (open != null && _video != null && _video.LoadMedia(open))
        {
            _selectedMedia = _library.FindIndex(p =>
                string.Equals(p, open, System.StringComparison.OrdinalIgnoreCase));
            _status = Path.GetFileName(open);
            _galleryOpen = true;
            return;
        }
        _status = added > 0 ? UiText.T("in_gallery") : UiText.T("open_failed");
    }

    void ImportPicked()
    {
        string[] picked = NativeFilePicker.PickMediaFiles();
        if (picked == null || picked.Length == 0)
        {
            _status = UiText.T("no_file_picked");
            SessionLog.Action("выбор файла отменён");
            return;
        }
        int added = 0;
        for (int i = 0; i < picked.Length; i++)
        {
            if (ImportToGallery(ToFullPath(picked[i])) != null)
                added++;
        }
        RefreshGallery();
        RefreshLibrary();
        _status = added > 0
            ? (added == 1 ? UiText.T("in_gallery") : UiText.F("gallery_count", added))
            : UiText.T("open_failed");
        if (added > 0)
            _galleryOpen = true;
    }

    void DrawGallery(Rect band)
    {
        if (!_galleryOpen)
        {
            _galleryRect = new Rect();
            return;
        }

        Rect panel = new Rect(band.xMax - 16f - 228f, band.y, 228f, band.height);
        _galleryRect = panel;
        Fill(panel, _whitePaper ? new Color(1f, 1f, 1f, 0.92f) : new Color(0.05f, 0.05f, 0.06f, 0.92f));
        Stroke(panel, _galleryHot ? ColAccent : (_whitePaper ? new Color(0f, 0f, 0f, 0.2f) : new Color(1f, 1f, 1f, 0.16f)), 1f);

        Color ink = Ink();
        var title = new GUIStyle(_clip) { fontStyle = FontStyle.Bold, fontSize = 13 };
        title.normal.textColor = ink;
        GUI.Label(new Rect(panel.x + 10f, panel.y + 4f, panel.width - 52f, 24f), UiText.T("gallery"), title);
        if (GUI.Button(new Rect(panel.xMax - 36f, panel.y + 2f, 28f, 24f), "+", _btnSm))
            ImportPicked();

        if (_gallery.Count == 0 && _presets.Count == 0)
        {
            var hint = new GUIStyle(_body) { alignment = TextAnchor.MiddleCenter, fontSize = 13, wordWrap = true };
            hint.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.55f);
            GUI.Label(new Rect(panel.x + 12f, panel.y + 40f, panel.width - 24f, panel.height - 52f),
                UiText.T("gallery_drop"), hint);
            return;
        }

        const float gap = 8f;
        float innerW = panel.width - 12f - 16f;
        float colW = (innerW - gap) * 0.5f;
        float cellH = colW + 18f;
        int rows = _gallery.Count == 0 ? 0 : (_gallery.Count + 1) / 2;
        float imagesH = _gallery.Count == 0 ? 0f : rows * (cellH + gap) + 4f;
        float presetsH = _presets.Count == 0 ? 0f : 24f + _presets.Count * 28f;
        float contentH = Mathf.Max(8f, imagesH + presetsH);
        Rect view = new Rect(panel.x + 6f, panel.y + 30f, panel.width - 12f, Mathf.Max(8f, panel.height - 38f));
        if (!string.IsNullOrEmpty(_galleryDrag))
            _galleryScroll = _galleryDragScroll;
        _galleryScroll = GUI.BeginScrollView(view, _galleryScroll, new Rect(0f, 0f, innerW, Mathf.Max(contentH, view.height)));
        if (!string.IsNullOrEmpty(_galleryDrag))
            _galleryScroll = _galleryDragScroll;

        for (int i = 0; i < _gallery.Count; i++)
        {
            int col = i % 2;
            int row = i / 2;
            Rect cell = new Rect(col * (colW + gap), 4f + row * (cellH + gap), colW, cellH);
            string path = _gallery[i];
            bool on = LayerMarks(path);
            bool dragging = !string.IsNullOrEmpty(_galleryDrag)
                && string.Equals(_galleryDrag, path, System.StringComparison.OrdinalIgnoreCase);
            Rect thumb = new Rect(cell.x, cell.y, cell.width, colW);
            Fill(thumb, _whitePaper ? new Color(0f, 0f, 0f, 0.06f) : new Color(1f, 1f, 1f, 0.06f));
            if (_thumbs.TryGetValue(path, out Texture2D tex) && tex != null)
                GUI.DrawTexture(thumb, tex, ScaleMode.ScaleToFit);
            else
            {
                QueueThumb(path);
                var ext = new GUIStyle(_clip) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
                ext.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.7f);
                GUI.Label(thumb, Path.GetExtension(path).TrimStart('.').ToUpperInvariant(), ext);
            }
            Stroke(thumb, on || dragging ? ColAccent : new Color(ink.r, ink.g, ink.b, 0.18f), on || dragging ? 2f : 1f);

            Rect kill = new Rect(thumb.xMax - 18f, thumb.y + 2f, 16f, 16f);
            var killStyle = new GUIStyle(_btnSm) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
            killStyle.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.7f);
            killStyle.hover.textColor = ColAccent;
            bool remove = GUI.Button(kill, "×", killStyle);

            var name = new GUIStyle(_clip) { fontSize = 10, alignment = TextAnchor.MiddleLeft };
            name.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.8f);
            GUI.Label(new Rect(cell.x, thumb.yMax, cell.width, 18f), Path.GetFileName(path), name);

            if (!remove)
                ArmGalleryDrag(thumb, kill, path);
            if (remove)
            {
                RemoveGalleryFile(path);
                GUIUtility.ExitGUI();
            }
        }

        if (_presets.Count > 0)
        {
            float py = imagesH;
            var head = new GUIStyle(_clip) { fontStyle = FontStyle.Bold, fontSize = 12 };
            head.normal.textColor = ink;
            GUI.Label(new Rect(0f, py, innerW, 20f), UiText.T("gallery_objects"), head);
            py += 22f;
            for (int i = 0; i < _presets.Count; i++)
            {
                PresetCard card = _presets[i];
                Rect hit = new Rect(0f, py, innerW - 22f, 26f);
                Rect kill = new Rect(innerW - 20f, py, 18f, 26f);
                var rowStyle = new GUIStyle(_btnSm)
                {
                    fontSize = 13,
                    alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Clip
                };
                rowStyle.normal.textColor = ink;
                rowStyle.hover.textColor = ink;
                if (GUI.Button(hit, card.name, rowStyle))
                    SpawnPreset(card.path);
                var killStyle = new GUIStyle(_btnSm) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
                killStyle.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.7f);
                killStyle.hover.textColor = ColAccent;
                if (GUI.Button(kill, "×", killStyle))
                {
                    RemovePreset(card.path);
                    GUIUtility.ExitGUI();
                }
                py += 28f;
            }
        }

        GUI.EndScrollView();
    }

    void AcceptEditorDrop()
    {
#if UNITY_EDITOR
        string[] paths = UnityEditor.DragAndDrop.paths;
        if (paths == null || paths.Length == 0)
            return;
        Event e = Event.current;
        if (e.type == EventType.DragExited)
        {
            _galleryHot = false;
            return;
        }
        if (e.type != EventType.DragUpdated && e.type != EventType.DragPerform)
            return;
        bool media = false;
        for (int i = 0; i < paths.Length; i++)
        {
            string full = ToFullPath(paths[i]);
            if (string.IsNullOrEmpty(full))
                continue;
            if (IsMediaFile(full) || FolderHasMedia(full))
                media = true;
        }
        if (!media)
            return;
        _galleryOpen = true;
        _galleryHot = true;
        UnityEditor.DragAndDrop.visualMode = UnityEditor.DragAndDropVisualMode.Copy;
        if (e.type == EventType.DragPerform)
        {
            UnityEditor.DragAndDrop.AcceptDrag();
            int added = ImportDropped(paths);
            _status = added > 0 ? (added == 1 ? UiText.T("in_gallery") : UiText.F("gallery_count", added)) : UiText.T("no_media");
            _galleryHot = false;
        }
        e.Use();
#endif
    }

    int ImportDropped(System.Collections.Generic.IList<string> paths)
    {
        if (paths == null)
            return 0;
        int added = 0;
        for (int i = 0; i < paths.Count; i++)
        {
            string full = ToFullPath(paths[i]);
            if (string.IsNullOrEmpty(full))
                continue;
            if (Directory.Exists(full))
            {
                string[] files;
                try { files = Directory.GetFiles(full); }
                catch { continue; }
                for (int n = 0; n < files.Length; n++)
                    if (ImportToGallery(files[n]) != null)
                        added++;
                continue;
            }
            if (ImportToGallery(full) != null)
                added++;
        }
        if (added > 0)
        {
            RefreshGallery();
            RefreshLibrary();
            SessionLog.Action(added == 1 ? "файл в галерее" : "в галерею  " + added);
        }
        return added;
    }

    string ImportToGallery(string source)
    {
        if (string.IsNullOrEmpty(source) || !File.Exists(source) || !IsMediaFile(source))
            return null;
        source = Path.GetFullPath(source);
        string root = GalleryFolder();
        if (InGallery(source))
            return source;

        string dest = Path.Combine(root, Path.GetFileName(source));
        try
        {
            if (File.Exists(dest))
            {
                var srcInfo = new FileInfo(source);
                var dstInfo = new FileInfo(dest);
                if (srcInfo.Length == dstInfo.Length)
                    return dest;
                string stem = Path.GetFileNameWithoutExtension(dest);
                string ext = Path.GetExtension(dest);
                int n = 2;
                do
                {
                    dest = Path.Combine(root, stem + " " + n + ext);
                    n++;
                }
                while (File.Exists(dest) && n < 1000);
            }
            File.Copy(source, dest);
            return dest;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("DropGlitch: не удалось добавить в галерею. " + e.Message);
            return null;
        }
    }

    float DrawFontChoice(Rect row, float cy, VisualObject obj)
    {
        Color ink = Ink();
        string caption = UiText.T("font");
        var style = new GUIStyle(_btnSm)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(2, 8, 0, 0),
            richText = false
        };
        style.normal.textColor = ink;
        style.hover.textColor = ink;
        float capW = style.CalcSize(new GUIContent(caption)).x + 16f;
        Rect hit = new Rect(row.x, cy, row.width, 26f);
        if (GUI.Button(hit, caption, style))
        {
            _pickingFont = true;
            CloseHidePick();
            _fontOwn = TypeShelf.IsOwn(obj.fontId);
            _pickingObject = false;
            _pickingLayer = false;
            _fontScroll = Vector2.zero;
        }
        DrawTypeSample(new Rect(hit.x + capW, hit.y, Mathf.Max(8f, hit.width - capW), hit.height), obj.fontId, ink, 18);
        return cy + 32f;
    }

    float DrawPlace(Rect row, float cy, ref float placeX, ref float placeY)
    {
        Color ink = Ink();
        var lab = new GUIStyle(_clip) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
        lab.normal.textColor = ink;
        GUI.Label(new Rect(row.x, cy, row.width, 16f), UiText.T("place").ToUpperInvariant(), lab);

        const float cell = 22f;
        const float gap = 6f;
        float x0 = row.x;
        float y0 = cy + 20f;
        var ghost = new GUIStyle(GUIStyle.none);
        for (int iy = 0; iy < 3; iy++)
        {
            for (int ix = 0; ix < 3; ix++)
            {
                float vx = ix - 1f;
                float vy = 1f - iy;
                Rect hit = new Rect(x0 + ix * (cell + gap), y0 + iy * (cell + gap), cell, cell);
                bool on = Mathf.Abs(placeX - vx) < 0.5f && Mathf.Abs(placeY - vy) < 0.5f;
                if (GUI.Button(hit, GUIContent.none, ghost))
                {
                    placeX = vx;
                    placeY = vy;
                    SessionLog.Action("место  " + vx.ToString("0") + " " + vy.ToString("0"));
                }
                DrawDisc(new Vector2(hit.center.x, hit.center.y), on ? 5.5f : 2.2f, on ? ink : new Color(ink.r, ink.g, ink.b, 0.4f));
            }
        }
        return y0 + cell * 3f + gap * 2f + 6f;
    }

    void DrawFontCatalog(Rect area)
    {
        const float rowH = 58f;
        const float gap = 6f;
        const float tabH = 28f;
        const float backH = 32f;
        const float addH = 28f;
        VisualObject obj = null;
        if (_video != null)
        {
            var objects = _video.Objects;
            if (_openObject >= 0 && _openObject < objects.Count && objects[_openObject].kind == "text")
                obj = objects[_openObject];
        }
        Color ink = Ink();
        float tabW = (area.width - 8f) * 0.5f;
        if (DrawShelfTab(new Rect(area.x, area.y, tabW, tabH), UiText.T("font_shelf"), !_fontOwn, ink) && _fontOwn)
        {
            _fontOwn = false;
            _fontScroll = Vector2.zero;
            GUIUtility.ExitGUI();
        }
        if (DrawShelfTab(new Rect(area.x + tabW + 8f, area.y, tabW, tabH), UiText.T("font_own"), _fontOwn, ink) && !_fontOwn)
        {
            _fontOwn = true;
            _fontScroll = Vector2.zero;
            GUIUtility.ExitGUI();
        }

        float y = area.y + tabH + 8f;
        if (_fontOwn)
        {
            var add = new GUIStyle(_btnSm) { fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(2, 8, 0, 0) };
            add.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.8f);
            add.hover.textColor = ink;
            if (GUI.Button(new Rect(area.x, y, area.width, addH), UiText.T("font_add"), add))
                AddOwnFonts(obj);
            y += addH + 6f;
        }

        Rect list = new Rect(area.x, y, area.width, Mathf.Max(40f, area.yMax - y - backH - 8f));
        if (_fontOwn)
            DrawOwnFonts(list, obj, rowH, gap, ink);
        else
            DrawLibraryFonts(list, obj, rowH, gap, ink);

        var back = new GUIStyle(_btnSm) { fontSize = 14, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(2, 8, 0, 0) };
        back.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.45f);
        back.hover.textColor = ink;
        if (GUI.Button(new Rect(area.x, list.yMax + 8f, area.width, backH), UiText.T("back"), back))
            _pickingFont = false;
        _listRect = new Rect(area.x - 8f, area.y - 8f, area.width + 16f, area.height + 16f);
    }

    bool DrawShelfTab(Rect rect, string label, bool on, Color ink)
    {
        var style = new GUIStyle(_btnSm)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(2, 4, 0, 0),
            richText = false
        };
        style.normal.textColor = new Color(ink.r, ink.g, ink.b, on ? 1f : 0.4f);
        style.hover.textColor = ink;
        float mark = Mathf.Min(rect.width - 4f, style.CalcSize(new GUIContent(label)).x);
        bool hit = GUI.Button(rect, label, style);
        if (on)
            Fill(new Rect(rect.x + 2f, rect.yMax - 2f, Mathf.Max(12f, mark), 2f), ink);
        return hit;
    }

    void DrawLibraryFonts(Rect list, VisualObject obj, float rowH, float gap, Color ink)
    {
        TypeShelf.Ensure();
        string current = CurrentFontId(obj);
        int count = TypeShelf.Count;
        float inner = list.width - 18f;
        float contentH = Mathf.Max(rowH, count * (rowH + gap));
        _fontScroll = GUI.BeginScrollView(list, _fontScroll, new Rect(0f, 0f, inner, contentH));
        for (int i = 0; i < count; i++)
        {
            string id = TypeShelf.Id(i);
            Font face = TypeShelf.Face(i);
            if (face != null && !string.IsNullOrEmpty(id))
                face.RequestCharactersInTexture(id, 26, FontStyle.Normal);
            bool on = id == current;
            var name = new GUIStyle(_btnSm)
            {
                font = face != null ? face : _btnSm.font,
                fontSize = 26,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                richText = false,
                padding = new RectOffset(14, 8, 0, 0)
            };
            name.normal.textColor = new Color(ink.r, ink.g, ink.b, on ? 1f : 0.72f);
            name.hover.textColor = ink;
            Rect hit = new Rect(0f, i * (rowH + gap), inner, rowH);
            if (GUI.Button(hit, id, name) && obj != null && !string.IsNullOrEmpty(id))
            {
                GUI.EndScrollView();
                TakeFont(obj, id);
            }
            if (on)
                Fill(new Rect(hit.x, hit.y + 10f, 2f, hit.height - 20f), ink);
        }
        GUI.EndScrollView();
    }

    void DrawOwnFonts(Rect list, VisualObject obj, float rowH, float gap, Color ink)
    {
        int count = TypeShelf.OwnCount;
        if (count == 0)
        {
            var empty = new GUIStyle(_clip) { fontSize = 14, wordWrap = true };
            empty.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.55f);
            GUI.Label(new Rect(list.x, list.y, list.width, 36f), UiText.T("font_empty"), empty);
            return;
        }
        string current = obj != null ? obj.fontId : "";
        string remove = UiText.T("font_remove");
        float removeW = Mathf.Clamp(_btnSm.CalcSize(new GUIContent(remove)).x + 8f, 52f, 88f);
        float inner = list.width - 18f;
        float contentH = Mathf.Max(rowH, count * (rowH + gap));
        _fontScroll = GUI.BeginScrollView(list, _fontScroll, new Rect(0f, 0f, inner, contentH));
        var cut = new GUIStyle(_btnSm) { fontSize = 13, alignment = TextAnchor.MiddleRight, richText = false };
        cut.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.4f);
        cut.hover.textColor = ink;
        for (int i = 0; i < count; i++)
        {
            string id = TypeShelf.OwnId(i);
            bool on = id == current;
            float y = i * (rowH + gap);
            Rect hit = new Rect(0f, y, inner - removeW - 4f, rowH);
            if (GUI.Button(hit, GUIContent.none, _btnSm) && obj != null && !string.IsNullOrEmpty(id))
            {
                GUI.EndScrollView();
                TakeFont(obj, id);
            }
            if (on)
                Fill(new Rect(hit.x, hit.y + 10f, 2f, hit.height - 20f), ink);
            DrawTypeSample(new Rect(hit.x + 12f, hit.y + 4f, hit.width - 16f, hit.height - 8f), id, new Color(ink.r, ink.g, ink.b, on ? 1f : 0.8f), 22);
            if (GUI.Button(new Rect(hit.xMax + 4f, y, removeW, rowH), remove, cut))
            {
                string title = TypeShelf.Title(id);
                if (TypeShelf.Remove(id))
                {
                    if (obj != null && obj.fontId == id)
                        obj.fontId = "";
                    SessionLog.Action("убран шрифт  " + title);
                    GUI.EndScrollView();
                    GUIUtility.ExitGUI();
                }
                _status = UiText.T("remove_failed");
            }
        }
        GUI.EndScrollView();
    }

    void AddOwnFonts(VisualObject obj)
    {
        string[] picks = NativeFilePicker.PickFontFiles();
        if (picks == null || picks.Length == 0)
            return;
        int ok = 0;
        int bad = 0;
        string last = null;
        for (int i = 0; i < picks.Length; i++)
        {
            if (TypeShelf.Install(picks[i], out string id))
            {
                ok++;
                last = id;
                SessionLog.Action("свой шрифт  " + Path.GetFileName(picks[i]));
            }
            else
                bad++;
        }
        if (ok == 1 && obj != null)
            obj.fontId = last;
        if (bad > 0)
            _status = UiText.T("font_failed");
        else if (ok > 0)
            _status = UiText.T("font_added");
    }

    string CurrentFontId(VisualObject obj)
    {
        if (obj == null || TypeShelf.IsOwn(obj.fontId))
            return "";
        Font face = TypeShelf.Resolve(obj.fontId);
        return face != null ? face.name : "";
    }

    void TakeFont(VisualObject obj, string id)
    {
        if (obj == null || string.IsNullOrEmpty(id))
            return;
        obj.fontId = id;
        SessionLog.Action("шрифт  " + TypeShelf.Title(id));
        _pickingFont = false;
        GUIUtility.ExitGUI();
    }

    void DrawTypeSample(Rect rect, string id, Color ink, int pixels)
    {
        if (TypeShelf.IsOwn(id))
        {
            Texture2D mark = TypeShelf.Mark(id, Color.white);
            if (mark != null)
            {
                float aspect = mark.height > 0 ? (float)mark.width / Mathf.Max(1, mark.height) : 1f;
                float w = Mathf.Min(rect.width, rect.height * aspect);
                Color prev = GUI.color;
                GUI.color = new Color(ink.r, ink.g, ink.b, ink.a);
                GUI.DrawTexture(new Rect(rect.x, rect.y, w, rect.height), mark, ScaleMode.ScaleToFit, true);
                GUI.color = prev;
                return;
            }
        }
        string title = TypeShelf.Title(id);
        Font font = TypeShelf.IsOwn(id) ? null : TypeShelf.Resolve(id);
        if (font != null && !string.IsNullOrEmpty(title))
            font.RequestCharactersInTexture(title, pixels, FontStyle.Normal);
        var style = new GUIStyle(_btnSm)
        {
            font = font != null ? font : _btnSm.font,
            fontSize = pixels,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            richText = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        style.normal.textColor = ink;
        GUI.Label(rect, title, style);
    }

    float DrawWords(Rect row, float cy, ref string value)
    {
        if (value == null)
            value = "";
        GUI.SetNextControlName(WordsControl);
        var style = new GUIStyle(GUI.skin.textField)
        {
            font = UiText.Font != null ? UiText.Font : _clip.font,
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(2, 2, 0, 0)
        };
        Color ink = Ink();
        style.normal.textColor = ink;
        style.focused.textColor = ink;
        style.hover.textColor = ink;
        style.active.textColor = ink;
        style.normal.background = null;
        style.focused.background = null;
        style.hover.background = null;
        style.active.background = null;
        Rect field = new Rect(row.x, cy, row.width, 22f);
        string edited = GUI.TextField(field, value, 120, style);
        if (edited != value)
            value = edited;
        bool focused = GUI.GetNameOfFocusedControl() == WordsControl;
        if (focused)
            _editingWords = true;
        Color line = ink;
        line.a = focused ? 0.9f : 0.35f;
        DrawLine(new Vector2(field.x, field.yMax + 1f), new Vector2(field.xMax, field.yMax + 1f), line);
        return cy + 28f;
    }

    float DrawPictureSource(Rect row, float cy, VisualObject obj)
    {
        bool own = !string.IsNullOrEmpty(obj.mediaPath);
        string label = own ? Path.GetFileName(obj.mediaPath) : UiText.T("shared_frame");
        var lab = new GUIStyle(_clip) { fontSize = 12, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
        lab.normal.textColor = Ink();
        string choose = UiText.T("choose_image");
        string shared = UiText.T("shared");
        float chooseW = Fit(choose, 72f, 108f);
        float sharedW = own ? Fit(shared, 52f, 80f) : 0f;
        float gap = 4f;
        float used = chooseW + (own ? gap + sharedW : 0f);
        GUI.Label(new Rect(row.x, cy, Mathf.Max(24f, row.width - used - gap), 20f), label, lab);
        float x = row.xMax - used;
        if (GUI.Button(new Rect(x, cy, chooseW, 20f), choose, _btnSm))
            _pickObjectId = obj.id;
        if (own && _video != null && GUI.Button(new Rect(row.xMax - sharedW, cy, sharedW, 20f), shared, _btnSm))
            _video.ClearPicture(obj.id);
        return DrawImageCut(row, cy + 22f, ref obj.cutWhite, ref obj.cutBlack, ref obj.whiteCut, ref obj.blackCut, ref obj.cutAuto);
    }

    static float CutBlock(bool auto)
    {
        return auto ? 30f : 90f;
    }

    bool OpenIsBackdrop()
    {
        if (_video == null || _openObject < 0)
            return false;
        var objects = _video.Objects;
        return _openObject < objects.Count && objects[_openObject].kind == "backdrop";
    }

    float DrawImageCut(Rect area, float y, ref bool cutWhite, ref bool cutBlack, ref float whiteCut, ref float blackCut, ref bool cutAuto)
    {
        if (cutAuto)
        {
            Color paper = _video != null ? _video.BackdropColor() : Color.black;
            ImageCut.Resolve(cutWhite, cutBlack, whiteCut, blackCut, true, paper,
                out bool white, out _, out float whiteLevel, out float blackLevel);
            string which = white ? UiText.T("white") : UiText.T("black");
            float level = white ? whiteLevel : blackLevel;
            string label = UiText.T("cut_auto") + "  " + which + " " + Num(level);
            return DrawToggle(new Rect(area.x, y, area.width, 28f), label, ref cutAuto);
        }
        y = DrawCutSide(area, y, UiText.T("white"), ref cutWhite, ref whiteCut, 0.5f, 0.98f);
        y = DrawCutSide(area, y, UiText.T("black"), ref cutBlack, ref blackCut, 0.02f, 0.5f);
        return DrawToggle(new Rect(area.x, y, area.width, 28f), UiText.T("cut_auto"), ref cutAuto);
    }

    float DrawCutSide(Rect area, float y, string label, ref bool on, ref float level, float min, float max)
    {
        const float labelW = 96f;
        Rect row = new Rect(area.x, y, area.width, 28f);
        bool flag = on;
        DrawToggle(new Rect(row.x, row.y, labelW, row.height), label, ref flag);
        on = flag;
        float shown = Mathf.Clamp(level <= 0f ? (min > 0.4f ? 0.77f : 0.23f) : level, min, max);
        Color ink = Ink();
        float x0 = row.x + labelW;
        float x1 = row.xMax - 7f;
        float cy = row.y + row.height * 0.5f;
        Color track = ink;
        track.a = 0.45f;
        DrawLine(new Vector2(x0, cy), new Vector2(x1, cy), track);
        float t = Mathf.InverseLerp(min, max, shown);
        DrawDisc(new Vector2(Mathf.Lerp(x0, x1, t), cy), 5.5f, ink);
        Rect hit = new Rect(x0 - 6f, row.y, (x1 - x0) + 14f, row.height);
        Event e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && hit.Contains(e.mousePosition))
        {
            shown = Mathf.Lerp(min, max, Mathf.Clamp01(Mathf.InverseLerp(x0, x1, e.mousePosition.x)));
            NoteKnob(label, shown);
            e.Use();
        }
        level = shown;
        return y + 30f;
    }

    float DrawColor(Rect area, float y, string label, ref Color color)
    {
        Color.RGBToHSV(color, out float hue, out float sat, out float light);
        y = DrawHueSlider(new Rect(area.x, y, area.width, 28f), label, ref hue);
        y = DrawLineSlider(new Rect(area.x, y, area.width, 28f), UiText.T("sat"), ref sat, 0f, 1f);
        float next = DrawLineSlider(new Rect(area.x, y, area.width, 28f), UiText.T("lightness"), ref light, 0f, 1f);
        color = Color.HSVToRGB(Mathf.Repeat(hue, 1f), Mathf.Clamp01(sat), Mathf.Clamp01(light));
        color.a = 1f;
        return next;
    }

    static bool IsStillPath(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".gif" || ext == ".webp";
    }

    float DrawObjectSave(Rect row, float cy, VisualObject obj)
    {
        string save = UiText.T("save");
        string saveAs = UiText.T("save_as");
        const float gap = 8f;
        float w2 = Fit(saveAs, 96f, Mathf.Max(96f, row.width * 0.58f));
        float w1 = Mathf.Min(Fit(save, 72f, row.width * 0.42f), Mathf.Max(72f, row.width - gap - w2));
        if (w1 + gap + w2 > row.width)
            w2 = Mathf.Max(72f, row.width - gap - w1);
        if (GUI.Button(new Rect(row.x, cy, w1, 22f), save, _btnSm))
            SaveObject(obj, false);
        if (GUI.Button(new Rect(row.x + w1 + gap, cy, w2, 22f), saveAs, _btnSm))
            SaveObject(obj, true);
        return cy + 26f;
    }

    float DrawLayerImage(Rect area, float y, EffectLayer layer)
    {
        bool own = !string.IsNullOrEmpty(layer.mediaPath);
        string label = own ? Path.GetFileName(layer.mediaPath) : UiText.T("layer_frame");
        var lab = new GUIStyle(_clip) { fontSize = 12, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
        lab.normal.textColor = Ink();
        string choose = UiText.T("choose_image");
        string clear = UiText.T("layer_clear");
        float chooseW = Fit(choose, 72f, 108f);
        float clearW = own ? Fit(clear, 64f, 96f) : 0f;
        float gap = 4f;
        float used = chooseW + (own ? gap + clearW : 0f);
        GUI.Label(new Rect(area.x, y, Mathf.Max(24f, area.width - used - gap), 20f), label, lab);
        float x = area.xMax - used;
        if (GUI.Button(new Rect(x, y, chooseW, 20f), choose, _btnSm))
            _pickLayerId = layer.id;
        if (own && GUI.Button(new Rect(area.xMax - clearW, y, clearW, 20f), clear, _btnSm))
        {
            layer.mediaPath = null;
            SessionLog.Action("кадр слоя сброшен  " + (_video != null ? _video.TitleOf(layer.effectId) : layer.effectId));
        }
        return y + 22f;
    }

    void NoteDrop(Rect local, int objectId, int layerId)
    {
        if (objectId <= 0 || !TryWindowDrop(local, out Rect window))
            return;
        _layerDrops.Add(new LayerDrop
        {
            rect = window,
            objectId = objectId,
            layerId = layerId
        });
    }

    void StrokeDropTarget()
    {
        if (string.IsNullOrEmpty(_galleryDrag))
            return;
        Vector2 mouse = WindowMouse();
        for (int i = _layerDrops.Count - 1; i >= 0; i--)
        {
            Rect hit = _layerDrops[i].rect;
            if (!hit.Contains(mouse))
                continue;
            Stroke(hit, ColAccent, 2f);
            return;
        }
    }

    bool TryWindowDrop(Rect local, out Rect window)
    {
        window = WindowRect(local);
        if (_glClipOn)
        {
            float x0 = Mathf.Max(window.x, _glClip.x);
            float y0 = Mathf.Max(window.y, _glClip.y);
            float x1 = Mathf.Min(window.xMax, _glClip.xMax);
            float y1 = Mathf.Min(window.yMax, _glClip.yMax);
            window = new Rect(x0, y0, x1 - x0, y1 - y0);
        }
        return window.width >= 8f && window.height >= 8f;
    }

    Rect WindowRect(Rect local)
    {
        Vector2 min = WindowPoint(new Vector2(local.xMin, local.yMin));
        Vector2 max = WindowPoint(new Vector2(local.xMax, local.yMax));
        return Rect.MinMaxRect(
            Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y),
            Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
    }

    Vector2 WindowPoint(Vector2 gui)
    {
        return GUIUtility.GUIToScreenPoint(gui) - _guiOrigin;
    }

    Vector2 WindowMouse()
    {
        return WindowPoint(Event.current.mousePosition);
    }

    void ConsumeGalleryDrag()
    {
        if (string.IsNullOrEmpty(_galleryDrag))
            return;
        Event e = Event.current;
        bool up = e.type == EventType.MouseUp || (e.rawType == EventType.MouseUp && (e.button == 0 || e.button == -1));
        if (up)
        {
            bool hit = DropGalleryImage(_galleryDrag, WindowMouse());
            if (!hit)
                _status = UiText.T("drop_on_layer");
            EndGalleryDrag();
            e.Use();
            return;
        }
        if (e.type == EventType.MouseDrag)
            e.Use();
    }

    void ArmGalleryDrag(Rect thumb, Rect kill, string path)
    {
        if (!IsStillPath(path) || _confirmObjectId >= 0 || _namingObjectId >= 0)
            return;
        Event e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 0)
            return;
        Vector2 mouse = WindowMouse();
        if (!WindowRect(thumb).Contains(mouse) || WindowRect(kill).Contains(mouse))
            return;
        _galleryDrag = path;
        _galleryDragScroll = _galleryScroll;
        _galleryDragHot = GUIUtility.GetControlID(FocusType.Passive);
        GUIUtility.hotControl = _galleryDragHot;
        e.Use();
    }

    void TrackGalleryDrag()
    {
        if (string.IsNullOrEmpty(_galleryDrag))
            return;
        Event e = Event.current;
        if (e.type != EventType.Repaint)
            return;
        bool was = GUI.enabled;
        GUI.enabled = true;
        Vector2 at = WindowMouse() + new Vector2(16f, 18f);
        if (_thumbs.TryGetValue(_galleryDrag, out Texture2D tex) && tex != null)
        {
            var thumb = new Rect(at.x, at.y, 72f, 72f);
            Fill(thumb, _whitePaper ? new Color(1f, 1f, 1f, 0.92f) : new Color(0.05f, 0.05f, 0.06f, 0.92f));
            GUI.DrawTexture(thumb, tex, ScaleMode.ScaleToFit);
            Stroke(thumb, ColAccent, 2f);
            at.y += 76f;
        }
        string caption = Path.GetFileName(_galleryDrag);
        var ghost = new GUIStyle(_clip) { fontSize = 12, fontStyle = FontStyle.Bold };
        ghost.normal.textColor = Ink();
        GUI.Label(new Rect(at.x, at.y, 220f, 20f), caption, ghost);
        GUI.enabled = was;
        if (!Input.GetMouseButton(0))
            EndGalleryDrag();
    }

    void EndGalleryDrag()
    {
        _galleryDrag = null;
        if (_galleryDragHot != 0 && GUIUtility.hotControl == _galleryDragHot)
            GUIUtility.hotControl = 0;
        _galleryDragHot = 0;
    }

    bool DropGalleryImage(string path, Vector2 mouse)
    {
        for (int i = _layerDrops.Count - 1; i >= 0; i--)
        {
            LayerDrop hit = _layerDrops[i];
            if (!hit.rect.Contains(mouse))
                continue;
            if (hit.layerId <= 0)
                AssignObjectStill(hit.objectId, path);
            else
                AssignLayerStill(hit.objectId, hit.layerId, path);
            return true;
        }
        return false;
    }

    void FlushPicturePick()
    {
        if (_video == null)
        {
            _pickObjectId = 0;
            _pickLayerId = 0;
            return;
        }
        if (_pickObjectId > 0)
        {
            VisualObject obj = _video.FindObject(_pickObjectId);
            _pickObjectId = 0;
            _pickLayerId = 0;
            ChooseObjectPicture(obj);
            return;
        }
        if (_pickLayerId > 0)
        {
            EffectLayer layer = null;
            VisualObject owner = _video.OwnerOf(_pickLayerId);
            if (owner != null && owner.layers != null)
            {
                for (int i = 0; i < owner.layers.Count; i++)
                {
                    if (owner.layers[i] != null && owner.layers[i].id == _pickLayerId)
                        layer = owner.layers[i];
                }
            }
            _pickLayerId = 0;
            ChooseLayerPicture(layer);
        }
    }

    void ChooseObjectPicture(VisualObject obj)
    {
        if (obj == null || obj.kind != "picture")
            return;
        string path = NativeFilePicker.PickImageFile();
        if (string.IsNullOrEmpty(path))
        {
            _status = UiText.T("no_file_picked");
            SessionLog.Action("выбор изображения отменён");
            return;
        }
        AssignObjectStill(obj.id, ToFullPath(path));
    }

    void ChooseLayerPicture(EffectLayer layer)
    {
        if (layer == null)
            return;
        string path = NativeFilePicker.PickImageFile();
        if (string.IsNullOrEmpty(path))
        {
            _status = UiText.T("no_file_picked");
            SessionLog.Action("выбор изображения отменён");
            return;
        }
        AssignLayerStill(0, layer.id, ToFullPath(path));
    }

    void AssignObjectStill(int objectId, string path)
    {
        if (_video == null || string.IsNullOrEmpty(path) || !_video.AssignPicture(objectId, path))
        {
            _status = UiText.T("open_failed");
            SessionLog.Action("не открылось изображение");
            return;
        }
        _status = Path.GetFileName(path);
        SessionLog.Action("кадр объекта  " + _status);
    }

    void AssignLayerStill(int objectId, int layerId, string path)
    {
        if (_video == null || string.IsNullOrEmpty(path))
            return;
        VisualObject obj = objectId > 0 ? _video.FindObject(objectId) : _video.OwnerOf(layerId);
        if (obj == null || obj.layers == null)
            return;
        for (int i = 0; i < obj.layers.Count; i++)
        {
            EffectLayer layer = obj.layers[i];
            if (layer == null || layer.id != layerId)
                continue;
            if (!File.Exists(path) || !IsStillPath(path))
            {
                _status = UiText.T("open_failed");
                SessionLog.Action("не открылось изображение");
                return;
            }
            layer.mediaPath = path;
            _status = Path.GetFileName(path);
            SessionLog.Action("кадр слоя  " + _video.TitleOf(layer.effectId) + "  " + Path.GetFileName(path));
            return;
        }
    }

    bool LayerMarks(string path)
    {
        if (_video == null || string.IsNullOrEmpty(path) || _openObject < 0)
            return false;
        var objects = _video.Objects;
        if (_openObject >= objects.Count || objects[_openObject].layers == null)
            return false;
        var layers = objects[_openObject].layers;
        for (int i = 0; i < layers.Count; i++)
        {
            string own = layers[i] != null ? layers[i].mediaPath : null;
            if (!string.IsNullOrEmpty(own) && string.Equals(own, path, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    void SaveObject(VisualObject obj, bool asNew)
    {
        if (obj == null)
            return;
        if (!asNew && !string.IsNullOrEmpty(obj.presetPath))
        {
            string name = ReadPresetName(obj.presetPath);
            if (string.IsNullOrEmpty(name))
                name = Path.GetFileNameWithoutExtension(obj.presetPath);
            if (WritePreset(obj, obj.presetPath, name))
                return;
        }
        BeginPresetName(obj);
    }

    void BeginPresetName(VisualObject obj)
    {
        _namingObjectId = obj.id;
        string existing = !string.IsNullOrEmpty(obj.presetPath) ? ReadPresetName(obj.presetPath) : null;
        _presetDraft = string.IsNullOrEmpty(existing) ? BassGlitchVideo.ObjectTitle(obj.kind) : existing;
        _presetFocus = true;
        _projectMenu = false;
        _settingsMenu = false;
    }

    void CommitPresetName()
    {
        VisualObject obj = _video != null ? _video.FindObject(_namingObjectId) : null;
        string name = (_presetDraft ?? "").Trim();
        if (obj == null)
        {
            _namingObjectId = -1;
            return;
        }
        if (string.IsNullOrEmpty(SafeFileStem(name)))
        {
            _status = UiText.T("name_needed");
            return;
        }
        string path = UniquePresetPath(name);
        _namingObjectId = -1;
        WritePreset(obj, path, name);
    }

    void DrawPresetName()
    {
        if (_namingObjectId < 0 || _video == null)
            return;
        if (_video.FindObject(_namingObjectId) == null)
        {
            _namingObjectId = -1;
            return;
        }

        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, _whitePaper ? 0.28f : 0.55f));
        Rect card = new Rect((Screen.width - 420f) * 0.5f, (Screen.height - 188f) * 0.5f, 420f, 188f);
        Fill(card, _whitePaper ? new Color(0.96f, 0.96f, 0.96f, 1f) : ColPanel);
        Stroke(card, _whitePaper ? new Color(0f, 0f, 0f, 0.2f) : ColStroke, 1f);

        Color ink = Ink();
        var title = new GUIStyle(_body) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
        title.normal.textColor = ink;
        GUI.Label(new Rect(card.x + 18f, card.y + 14f, card.width - 36f, 24f), UiText.T("save_as"), title);
        var lab = new GUIStyle(_clip) { fontSize = 12 };
        lab.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.7f);
        GUI.Label(new Rect(card.x + 28f, card.y + 46f, card.width - 56f, 18f), UiText.T("preset_name"), lab);

        var field = new GUIStyle(GUI.skin.textField)
        {
            font = UiText.Font != null ? UiText.Font : _clip.font,
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft
        };
        field.normal.textColor = ink;
        field.focused.textColor = ink;
        GUI.SetNextControlName(PresetControl);
        if (_presetFocus)
            GUI.FocusControl(PresetControl);
        _presetDraft = GUI.TextField(new Rect(card.x + 28f, card.y + 68f, card.width - 56f, 26f), _presetDraft ?? "", 80, field);
        if (Event.current.type == EventType.Repaint)
            _presetFocus = false;

        float bw = 120f;
        float by = card.yMax - 52f;
        Rect yes = new Rect(card.x + 28f, by, bw, 32f);
        Rect no = new Rect(card.xMax - 28f - bw, by, bw, 32f);
        Stroke(yes, ColAccent, 1f);
        Stroke(no, new Color(ink.r, ink.g, ink.b, 0.35f), 1f);
        var yesStyle = new GUIStyle(_btnSm) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
        yesStyle.normal.textColor = ColAccent;
        var noStyle = new GUIStyle(_btnSm) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
        noStyle.normal.textColor = ink;
        if (GUI.Button(yes, UiText.T("save"), yesStyle))
            CommitPresetName();
        if (GUI.Button(no, UiText.T("cancel"), noStyle))
        {
            _namingObjectId = -1;
            SessionLog.Action("сохранение объекта отменено");
        }
    }

    bool WritePreset(VisualObject obj, string path, string name)
    {
        if (obj == null || string.IsNullOrEmpty(path))
            return false;
        var file = new GalleryObjectFile
        {
            name = name,
            kind = obj.kind,
            opacity = obj.opacity,
            scale = obj.scale,
            text = obj.text,
            fontId = obj.fontId,
            placeX = obj.placeX,
            placeY = obj.placeY,
            mediaPath = obj.mediaPath,
            color = obj.color,
            cutWhite = obj.cutWhite,
            cutBlack = obj.cutBlack,
            whiteCut = obj.whiteCut,
            blackCut = obj.blackCut,
            cutAuto = obj.cutAuto,
            layers = obj.layers != null ? obj.layers.ToArray() : new EffectLayer[0],
            bands = BandsFor(obj)
        };
        try
        {
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                Directory.CreateDirectory(folder);
            File.WriteAllText(path, JsonUtility.ToJson(file, true));
        }
        catch (System.Exception e)
        {
            _status = UiText.T("not_saved");
            Debug.LogWarning("DropGlitch: не удалось сохранить объект. " + e.Message);
            return false;
        }
        obj.presetPath = path;
        RefreshGallery();
        _galleryOpen = true;
        _status = UiText.T("saved");
        SessionLog.Action("объект в галерее  " + name);
        return true;
    }

    AudioBandBinding[] BandsFor(VisualObject obj)
    {
        if (_rack == null || obj == null || obj.layers == null)
            return new AudioBandBinding[0];
        var ids = new HashSet<int>();
        for (int i = 0; i < obj.layers.Count; i++)
        {
            if (obj.layers[i] != null)
                ids.Add(obj.layers[i].id);
        }
        var list = new List<AudioBandBinding>();
        var bands = _rack.Bands;
        for (int i = 0; i < bands.Count; i++)
        {
            AudioBandBinding band = bands[i];
            if (band == null)
                continue;
            if (ids.Contains(band.layerId) || ShareHits(band, ids))
                list.Add(band);
        }
        return list.ToArray();
    }

    static void RemapHideWatch(EffectLayer layer, Dictionary<int, int> map)
    {
        if (layer == null || layer.hideWatch == null || map == null)
            return;
        var ids = new List<int>();
        var when = new List<bool>();
        for (int i = 0; i < layer.hideWatch.Length; i++)
        {
            if (!map.TryGetValue(layer.hideWatch[i], out int id) || id == layer.id)
                continue;
            ids.Add(id);
            when.Add(layer.hideWhen == null || i >= layer.hideWhen.Length || layer.hideWhen[i]);
        }
        layer.hideWatch = ids.Count > 0 ? ids.ToArray() : null;
        layer.hideWhen = ids.Count > 0 ? when.ToArray() : null;
    }

    static bool ShareHits(AudioBandBinding band, HashSet<int> ids)
    {
        if (band == null || band.share == null || ids == null)
            return false;
        for (int i = 0; i < band.share.Length; i++)
            if (ids.Contains(band.share[i]))
                return true;
        return false;
    }

    void SpawnPreset(string path)
    {
        GalleryObjectFile file = ReadPreset(path);
        if (file == null || _video == null)
        {
            _status = UiText.T("open_failed");
            return;
        }
        string kind = string.IsNullOrEmpty(file.kind) ? "picture" : file.kind;
        if (kind == "backdrop")
            _video.EnsureBackdrop();
        VisualObject obj = _video.AddObject(kind);
        if (kind == "backdrop" && obj.layers != null)
        {
            for (int i = obj.layers.Count - 1; i >= 0; i--)
            {
                if (obj.layers[i] == null)
                    continue;
                RemoveBandsForLayer(obj.layers[i].id);
                _video.RemoveLayer(obj.layers[i].id);
            }
        }
        obj.opacity = Mathf.Clamp01(file.opacity);
        obj.scale = file.scale < 0.05f ? 1f : file.scale;
        obj.text = file.text;
        obj.fontId = file.fontId;
        obj.placeX = file.placeX;
        obj.placeY = file.placeY;
        obj.color = file.color.a < 0.01f ? Color.black : file.color;
        obj.cutWhite = file.cutWhite;
        obj.cutBlack = file.cutBlack;
        obj.whiteCut = file.whiteCut;
        obj.blackCut = file.blackCut;
        obj.cutAuto = file.cutAuto;
        obj.presetPath = path;
        obj.layers = new List<EffectLayer>();
        var map = new Dictionary<int, int>();
        if (file.layers != null)
        {
            for (int i = 0; i < file.layers.Length; i++)
            {
                EffectLayer source = file.layers[i];
                if (source == null || string.IsNullOrEmpty(source.effectId))
                    continue;
                int oldId = source.id;
                EffectLayer copy = _video.CopyLayer(source);
                if (copy == null)
                    continue;
                obj.layers.Add(copy);
                map[oldId] = copy.id;
            }
            for (int i = 0; i < obj.layers.Count; i++)
                RemapHideWatch(obj.layers[i], map);
        }
        if (obj.kind == "picture" && !string.IsNullOrEmpty(file.mediaPath) && File.Exists(file.mediaPath))
            _video.AssignPicture(obj.id, file.mediaPath);
        if (file.bands != null && _rack != null)
        {
            for (int i = 0; i < file.bands.Length; i++)
            {
                AudioBandBinding band = file.bands[i];
                if (band == null)
                    continue;
                bool havePrimary = map.TryGetValue(band.layerId, out int layerId);
                var extras = new List<int>();
                if (band.share != null)
                {
                    for (int s = 0; s < band.share.Length; s++)
                    {
                        if (map.TryGetValue(band.share[s], out int shared) && shared != layerId)
                            extras.Add(shared);
                    }
                }
                if (!havePrimary && extras.Count == 0)
                    continue;
                if (!havePrimary)
                {
                    layerId = extras[0];
                    extras.RemoveAt(0);
                }
                AudioBandBinding clone = JsonUtility.FromJson<AudioBandBinding>(JsonUtility.ToJson(band));
                if (clone == null)
                    continue;
                clone.layerId = layerId;
                clone.share = extras.Count > 0 ? extras.ToArray() : null;
                _rack.AddBand(clone);
            }
        }
        int index = _video.Objects.Count - 1;
        for (int i = 0; i < _video.Objects.Count; i++)
        {
            if (_video.Objects[i].id == obj.id)
            {
                index = i;
                break;
            }
        }
        _selectedObject = index;
        _openObject = index;
        _selectedLayer = -1;
        _openLayer = -1;
        _pickingObject = false;
        _pickingLayer = false;
        CloseHidePick();
        _status = string.IsNullOrEmpty(file.name) ? UiText.T("preset_added") : file.name;
        SessionLog.Action("объект из галереи  " + (string.IsNullOrEmpty(file.name) ? kind : file.name));
    }

    void RemovePreset(string path)
    {
        if (_video != null)
        {
            var objects = _video.Objects;
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i] != null && string.Equals(objects[i].presetPath, path, System.StringComparison.OrdinalIgnoreCase))
                    objects[i].presetPath = null;
            }
        }
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (System.Exception e)
        {
            _status = UiText.T("remove_failed");
            Debug.LogWarning(e.Message);
            return;
        }
        RefreshGallery();
        _status = UiText.T("removed");
        SessionLog.Action("убран объект галереи  " + Path.GetFileNameWithoutExtension(path));
    }

    void RefreshPresets()
    {
        _presets.Clear();
        string folder = GalleryFolder();
        if (!Directory.Exists(folder))
            return;
        string[] files;
        try { files = Directory.GetFiles(folder, "*" + PresetExt); }
        catch { return; }
        System.Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
        for (int i = 0; i < files.Length; i++)
        {
            string full = Path.GetFullPath(files[i]);
            string name = ReadPresetName(full);
            if (string.IsNullOrEmpty(name))
                name = Path.GetFileNameWithoutExtension(full);
            _presets.Add(new PresetCard { path = full, name = name });
        }
    }

    GalleryObjectFile ReadPreset(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return null;
        try
        {
            return JsonUtility.FromJson<GalleryObjectFile>(File.ReadAllText(path));
        }
        catch
        {
            return null;
        }
    }

    string ReadPresetName(string path)
    {
        GalleryObjectFile file = ReadPreset(path);
        return file != null ? file.name : null;
    }

    string UniquePresetPath(string name)
    {
        string stem = SafeFileStem(name);
        string folder = GalleryFolder();
        string dest = Path.Combine(folder, stem + PresetExt);
        int n = 2;
        while (File.Exists(dest) && n < 1000)
        {
            dest = Path.Combine(folder, stem + " " + n + PresetExt);
            n++;
        }
        return dest;
    }

    static string SafeFileStem(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "";
        char[] bad = Path.GetInvalidFileNameChars();
        string trimmed = name.Trim();
        var chars = trimmed.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] < 32 || System.Array.IndexOf(bad, chars[i]) >= 0)
                chars[i] = ' ';
        }
        string stem = new string(chars).Trim();
        if (stem.EndsWith(PresetExt, System.StringComparison.OrdinalIgnoreCase))
            stem = stem.Substring(0, stem.Length - PresetExt.Length).Trim();
        if (stem.Length > 80)
            stem = stem.Substring(0, 80).Trim();
        return stem;
    }

    void RemoveGalleryFile(string path)
    {
        if (_video != null && _video.UsesMedia(path))
        {
            _status = UiText.T("file_open");
            SessionLog.Action("убрать из галереи нельзя: файл открыт  " + Path.GetFileName(path));
            return;
        }
        if (!OwnedFile(path))
            return;
        if (_thumbs.TryGetValue(path, out Texture2D tex) && tex != null)
            Destroy(tex);
        _thumbs.Remove(path);
        _thumbFail.Remove(path);
        SessionLog.Action("убрать из галереи  " + Path.GetFileName(path));
        try
        {
            File.Delete(path);
        }
        catch (System.Exception e)
        {
            _status = UiText.T("remove_failed");
            Debug.LogWarning(e.Message);
            return;
        }
        RefreshGallery();
        RefreshLibrary();
        _status = UiText.T("removed");
    }

    void RefreshGallery()
    {
        var found = new List<string>();
        CollectGallery(GalleryFolder(), found);
        CollectGallery(Path.Combine(Application.persistentDataPath, "Media"), found);
        found.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
        _gallery.Clear();
        _gallery.AddRange(found);

        var dead = new List<string>();
        foreach (var pair in _thumbs)
        {
            bool keep = false;
            for (int i = 0; i < _gallery.Count; i++)
            {
                if (string.Equals(_gallery[i], pair.Key, System.StringComparison.OrdinalIgnoreCase))
                {
                    keep = true;
                    break;
                }
            }
            if (!keep)
                dead.Add(pair.Key);
        }
        for (int i = 0; i < dead.Count; i++)
        {
            if (_thumbs.TryGetValue(dead[i], out Texture2D tex) && tex != null)
                Destroy(tex);
            _thumbs.Remove(dead[i]);
        }
        RefreshPresets();
    }

    string GalleryFolder()
    {
        string folder = Path.Combine(Application.persistentDataPath, "Gallery");
        if (!Directory.Exists(folder))
            Directory.CreateDirectory(folder);
        return folder;
    }

    static void CollectGallery(string folder, List<string> found)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            return;
        string[] files;
        try { files = Directory.GetFiles(folder); }
        catch { return; }
        for (int i = 0; i < files.Length; i++)
        {
            if (!IsMediaFile(files[i]))
                continue;
            string full = Path.GetFullPath(files[i]);
            bool have = false;
            for (int n = 0; n < found.Count; n++)
            {
                if (string.Equals(found[n], full, System.StringComparison.OrdinalIgnoreCase))
                {
                    have = true;
                    break;
                }
            }
            if (!have)
                found.Add(full);
        }
    }

    bool OwnedFile(string path)
    {
        return InFolder(path, GalleryFolder())
            || InFolder(path, Path.Combine(Application.persistentDataPath, "Media"));
    }

    bool InGallery(string path)
    {
        return InFolder(path, GalleryFolder());
    }

    static bool InFolder(string path, string folder)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            return false;
        string root = Path.GetFullPath(folder);
        string full = Path.GetFullPath(path);
        if (!root.EndsWith(Path.DirectorySeparatorChar.ToString()))
            root += Path.DirectorySeparatorChar;
        return full.StartsWith(root, System.StringComparison.OrdinalIgnoreCase);
    }

    static bool FolderHasMedia(string folder)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            return false;
        string[] files;
        try { files = Directory.GetFiles(folder); }
        catch { return false; }
        for (int i = 0; i < files.Length; i++)
            if (IsMediaFile(files[i]))
                return true;
        return false;
    }

    static bool IsMediaFile(string path)
    {
        if (string.IsNullOrEmpty(path) || Directory.Exists(path))
            return false;
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".gif"
            || ext == ".webp" || ext == ".mp4" || ext == ".mov" || ext == ".webm" || ext == ".m4v";
    }

    static string ToFullPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        if (Path.IsPathRooted(path))
            return Path.GetFullPath(path);
        string root = Directory.GetParent(Application.dataPath).FullName;
        return Path.GetFullPath(Path.Combine(root, path));
    }

    void QueueThumb(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext != ".jpg" && ext != ".jpeg" && ext != ".png")
            return;
        if (_thumbs.ContainsKey(path) || _thumbWait.Contains(path) || _thumbFail.Contains(path))
            return;
        _thumbWait.Add(path);
    }

    void PumpThumb()
    {
        if (_thumbWait.Count == 0)
            return;
        string path = _thumbWait[0];
        _thumbWait.RemoveAt(0);
        if (!File.Exists(path) || _thumbs.ContainsKey(path))
            return;
        Texture2D tex = MakeThumb(path);
        if (tex == null)
        {
            _thumbFail.Add(path);
            return;
        }
        _thumbs[path] = tex;
    }

    static Texture2D MakeThumb(string path)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(src, bytes))
            {
                UnityEngine.Object.Destroy(src);
                return null;
            }
            const int max = 160;
            if (src.width <= max && src.height <= max)
                return src;

            float scale = max / (float)Mathf.Max(src.width, src.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(src.height * scale));
            Color[] srcPx = src.GetPixels();
            var dstPx = new Color[w * h];
            int sw = src.width;
            int sh = src.height;
            for (int y = 0; y < h; y++)
            {
                int sy = Mathf.Clamp(y * sh / h, 0, sh - 1);
                for (int x = 0; x < w; x++)
                {
                    int sx = Mathf.Clamp(x * sw / w, 0, sw - 1);
                    dstPx[y * w + x] = srcPx[sy * sw + sx];
                }
            }
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels(dstPx);
            dst.Apply(false, true);
            UnityEngine.Object.Destroy(src);
            return dst;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("DropGlitch: превью не собралось. " + e.Message);
            return null;
        }
    }

    void DrawProjectMenu()
    {
        if (!_projectMenu)
        {
            _projectMenuRect = new Rect();
            return;
        }

        float w = 248f;
        float item = 32f;
        float h = 18f + 22f + item * 5f;
        float x = Mathf.Clamp(_projectButtonRect.x, 8f, Screen.width - w - 8f);
        float y = _projectButtonRect.yMax + 4f;
        _projectMenuRect = new Rect(x, y, w, h);
        Fill(_projectMenuRect, _whitePaper ? new Color(0.96f, 0.96f, 0.96f, 1f) : ColPanel);
        Stroke(_projectMenuRect, _whitePaper ? new Color(0f, 0f, 0f, 0.18f) : ColStroke, 1f);

        string title = string.IsNullOrEmpty(_projectPath)
            ? UiText.T("untitled")
            : Path.GetFileNameWithoutExtension(_projectPath);
        var label = new GUIStyle(_clip) { fontSize = 12, fontStyle = FontStyle.Bold };
        label.normal.textColor = Ink();
        GUI.Label(new Rect(x + 12f, y + 6f, w - 24f, 22f), title, label);

        float iy = y + 30f;
        if (MenuRow(new Rect(x, iy, w, item), UiText.T("save")))
            SaveProject();
        iy += item;
        if (MenuRow(new Rect(x, iy, w, item), UiText.T("save_as")))
            SaveProjectAs();
        iy += item;
        if (MenuRow(new Rect(x, iy, w, item), UiText.T("open")))
            OpenProjectDialog();
        iy += item;
        if (MenuRow(new Rect(x, iy, w, item), UiText.T("recent")))
            OpenLastProject();
        iy += item;
        if (MenuRow(new Rect(x, iy, w, item), UiText.T("new_item")))
            NewProject();
    }

    bool MenuRow(Rect r, string caption)
    {
        var style = new GUIStyle(_btnSm)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 8, 0, 0)
        };
        Color ink = Ink();
        style.normal.textColor = ink;
        style.hover.textColor = ink;
        style.active.textColor = ink;
        return GUI.Button(r, caption, style);
    }

    void SaveProject()
    {
        if (!_sessionReady || _video == null)
            return;
        if (string.IsNullOrEmpty(_projectPath))
        {
            SaveProjectAs();
            return;
        }
        SaveSession();
        WriteLastProject(_projectPath);
        _status = UiText.T("saved");
        _projectMenu = false;
        SessionLog.Action("сохранён проект  " + Path.GetFileName(_projectPath));
    }

    void SaveProjectAs()
    {
        string dir = string.IsNullOrEmpty(_projectPath) ? null : Path.GetDirectoryName(_projectPath);
        string name = string.IsNullOrEmpty(_projectPath) ? UiText.T("default_project") : Path.GetFileName(_projectPath);
        string path = NativeFilePicker.PickSaveProject(dir, name);
        _projectMenu = false;
        if (string.IsNullOrEmpty(path))
        {
            _status = UiText.T("not_saved");
            SessionLog.Action("сохранение отменено");
            return;
        }
        _projectPath = path;
        SaveSession();
        WriteLastProject(path);
        _status = UiText.T("saved");
        SessionLog.Action("сохранён проект  " + Path.GetFileName(path));
    }

    void OpenProjectDialog()
    {
        if (!string.IsNullOrEmpty(_projectPath))
            SaveSession();
        string path = NativeFilePicker.PickOpenProject();
        _projectMenu = false;
        if (string.IsNullOrEmpty(path))
        {
            _status = UiText.T("no_file_picked");
            SessionLog.Action("открытие проекта отменено");
            return;
        }
        TryOpenProject(path.Trim(), true);
    }

    void OpenLastProject()
    {
        string last = ReadLastProject();
        _projectMenu = false;
        if (string.IsNullOrEmpty(last))
        {
            _status = UiText.T("no_recent");
            SessionLog.Action("последний проект не найден");
            return;
        }
        if (!string.IsNullOrEmpty(_projectPath) && !string.Equals(_projectPath, last, System.StringComparison.OrdinalIgnoreCase))
            SaveSession();
        TryOpenProject(last, true);
    }

    void NewProject()
    {
        if (!string.IsNullOrEmpty(_projectPath))
            SaveSession();
        _projectPath = null;
        if (_video != null)
            _video.ResetDocument();
        if (_rack != null)
            _rack.ImportBands(null);
        _cutWhite = false;
        _cutBlack = false;
        _cutThreshold = 0.77f;
        _openObject = 0;
        _selectedObject = 0;
        _openLayer = -1;
        _selectedLayer = -1;
        _selectedBand = 0;
        _projectMenu = false;
        SaveSession();
        _status = UiText.T("new_project");
        SessionLog.Action("новый проект");
    }

    bool TryOpenProject(string path, bool remember)
    {
        try
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                _status = UiText.T("project_missing");
                SessionLog.Fail("файл проекта не найден  " + path);
                return false;
            }
            DropGlitchSession session = JsonUtility.FromJson<DropGlitchSession>(File.ReadAllText(path));
            if (session == null)
            {
                _status = UiText.T("project_failed");
                SessionLog.Fail("проект не прочитался  " + path);
                return false;
            }
            ApplySession(session);
            _projectPath = path;
            if (remember)
                WriteLastProject(path);
            _status = Path.GetFileNameWithoutExtension(path);
            _projectMenu = false;
            SessionLog.Action("открыт проект  " + Path.GetFileName(path));
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("DropGlitch: не удалось открыть проект. " + e.Message);
            _status = UiText.T("project_failed");
            return false;
        }
    }

    static string LastProjectFile => Path.Combine(Application.persistentDataPath, "last-project.txt");

    static string ReadLastProject()
    {
        try
        {
            if (!File.Exists(LastProjectFile))
                return null;
            string path = File.ReadAllText(LastProjectFile).Trim();
            return string.IsNullOrEmpty(path) || !File.Exists(path) ? null : path;
        }
        catch
        {
            return null;
        }
    }

    static void WriteLastProject(string path)
    {
        try
        {
            File.WriteAllText(LastProjectFile, path);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("DropGlitch: не удалось запомнить проект. " + e.Message);
        }
    }

    void SetupMultiOut()
    {
        try
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            System.Diagnostics.Process.Start(Path.Combine(root, "Tools/create_multiout"));
            _status = "Hear+Capture";
            if (_external != null) _external.EnsureHelperRunning();
        }
        catch (System.Exception e)
        {
            _status = e.Message;
            SessionLog.Fail(e.Message);
        }
    }

    static Color Hex(int rgb)
    {
        return new Color(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f, 1f);
    }

    static Texture2D _px;

    static void Fill(Rect r, Color c)
    {
        if (_px == null)
        {
            _px = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _px.SetPixel(0, 0, Color.white);
            _px.Apply();
        }
        Color prev = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, _px);
        GUI.color = prev;
    }

    void DrawSpectrumLine(Rect plot, float[] bars, Color ink)
    {
        EnsureLine();
        if (_lineMat == null)
            return;

        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
        _lineMat.SetPass(0);
        GL.Begin(GL.LINE_STRIP);
        GL.Color(ink);
        int n = bars.Length;
        for (int i = 0; i < n; i++)
        {
            float visual = Mathf.Pow(Mathf.Clamp01(bars[i]), SpectrumCurve);
            float x = Mathf.Lerp(plot.x, plot.xMax, (i + 0.5f) / n);
            float y = plot.yMax - Mathf.Max(1f, visual * (plot.height - 4f));
            GL.Vertex3(x, y, 0f);
        }
        GL.End();
        GL.PopMatrix();
    }

    void DrawDisc(Vector2 c, float radius, Color ink)
    {
        EnsureLine();
        if (_lineMat == null)
            return;

        if (_glClipOn && !_glClip.Contains(c))
            return;

        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
        _lineMat.SetPass(0);
        GL.Begin(GL.TRIANGLES);
        GL.Color(ink);
        const int steps = 18;
        for (int i = 0; i < steps; i++)
        {
            float a0 = (i / (float)steps) * Mathf.PI * 2f;
            float a1 = ((i + 1) / (float)steps) * Mathf.PI * 2f;
            GL.Vertex3(c.x, c.y, 0f);
            GL.Vertex3(c.x + Mathf.Cos(a0) * radius, c.y + Mathf.Sin(a0) * radius, 0f);
            GL.Vertex3(c.x + Mathf.Cos(a1) * radius, c.y + Mathf.Sin(a1) * radius, 0f);
        }
        GL.End();
        GL.PopMatrix();
    }

    void DrawLine(Vector2 a, Vector2 b, Color ink)
    {
        EnsureLine();
        if (_lineMat == null)
            return;
        if (!ClipSeg(ref a, ref b))
            return;
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
        _lineMat.SetPass(0);
        GL.Begin(GL.LINES);
        GL.Color(ink);
        GL.Vertex3(a.x, a.y, 0f);
        GL.Vertex3(b.x, b.y, 0f);
        GL.End();
        GL.PopMatrix();
    }

    void EnsureLine()
    {
        if (_lineMat != null)
            return;
        Shader shader = Shader.Find("Hidden/Internal-Colored");
        if (shader == null)
            return;
        _lineMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        _lineMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _lineMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _lineMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        _lineMat.SetInt("_ZWrite", 0);
        _lineMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
    }

    bool ClipSeg(ref Vector2 a, ref Vector2 b)
    {
        if (!_glClipOn)
            return true;
        Rect r = _glClip;
        int Code(Vector2 p)
        {
            int bits = 0;
            if (p.x < r.x) bits |= 1;
            else if (p.x > r.xMax) bits |= 2;
            if (p.y < r.y) bits |= 4;
            else if (p.y > r.yMax) bits |= 8;
            return bits;
        }
        int ca = Code(a);
        int cb = Code(b);
        for (int n = 0; n < 8; n++)
        {
            if ((ca | cb) == 0)
                return true;
            if ((ca & cb) != 0)
                return false;
            int edge = ca != 0 ? ca : cb;
            float dx = b.x - a.x;
            float dy = b.y - a.y;
            float x;
            float y;
            if ((edge & 8) != 0 && Mathf.Abs(dy) > 0.0001f)
            {
                y = r.yMax;
                x = a.x + dx * (y - a.y) / dy;
            }
            else if ((edge & 4) != 0 && Mathf.Abs(dy) > 0.0001f)
            {
                y = r.y;
                x = a.x + dx * (y - a.y) / dy;
            }
            else if ((edge & 2) != 0 && Mathf.Abs(dx) > 0.0001f)
            {
                x = r.xMax;
                y = a.y + dy * (x - a.x) / dx;
            }
            else if ((edge & 1) != 0 && Mathf.Abs(dx) > 0.0001f)
            {
                x = r.x;
                y = a.y + dy * (x - a.x) / dx;
            }
            else
                return false;
            if (edge == ca)
            {
                a = new Vector2(x, y);
                ca = Code(a);
            }
            else
            {
                b = new Vector2(x, y);
                cb = Code(b);
            }
        }
        return (ca | cb) == 0;
    }

    static void Stroke(Rect r, Color c, float t)
    {
        Fill(new Rect(r.x, r.y, r.width, t), c);
        Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
        Fill(new Rect(r.x, r.y, t, r.height), c);
        Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
    }

    struct LayerDrop
    {
        public Rect rect;
        public int objectId;
        public int layerId;
    }

    sealed class PresetCard
    {
        public string path;
        public string name;
    }
}
