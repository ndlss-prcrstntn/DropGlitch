using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Near-fullscreen settings: live EQ spectrum + draggable bands + media.
/// Performance mode hides all chrome (Esc back).
/// </summary>
public class DropGlitchAppUI : MonoBehaviour
{
    public enum AppMode { Settings, Performance }
    enum DragKind { None, Move, ResizeLeft, ResizeRight, Paint }

    // Design tokens
    const float Margin = 14f;
    const float Gap = 14f;
    const float HeaderH = 72f;
    const float RailW = 300f;
    const float SpectrumH = 320f;
    const float FooterH = 64f;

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
    Vector2 _libraryScroll;
    Vector2 _bandScroll;
    readonly List<string> _library = new List<string>();
    string _status = "";
    int _selectedMedia = -1;
    int _selectedBand;
    Resolution _windowedRes;

    DragKind _drag;
    int _dragBand = -1;
    float _paintStart;
    Rect _spectrumScreen; // window-space for hit testing
    float[] _peakHold;
    float _areaX, _areaY, _areaW, _areaH;

    GUIStyle _title;
    GUIStyle _h2;
    GUIStyle _body;
    GUIStyle _mono;
    GUIStyle _btnPrimary;
    GUIStyle _btnGhost;
    GUIStyle _chip;
    bool _stylesReady;

    static readonly string[] EffectIds =
        { "melt", "rgb", "slice", "invert", "grade", "noise", "wave" };
    static readonly string[] EffectTitles =
        { "Melt", "RGB", "Slices", "Invert", "Darken", "Grain", "Shimmer" };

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
        EnterSettings(keepFullscreen: false);
    }

    public void RefreshLibrary()
    {
        _library.Clear();
        AddFolder(Application.streamingAssetsPath);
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
    }

    public void EnterPerformance()
    {
        if (_video == null || !_video.HasMedia)
        {
            _status = "Сначала выбери медиафайл слева.";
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
    }

    void Update()
    {
        if (_mode == AppMode.Performance && Input.GetKeyDown(KeyCode.Escape))
            EnterSettings(keepFullscreen: false);
        if (_mode == AppMode.Settings && Input.GetKeyDown(KeyCode.Return))
            EnterPerformance();

        UpdatePeakHold();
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
        _title = new GUIStyle(GUI.skin.label)
        {
            fontSize = 32, fontStyle = FontStyle.Bold,
            normal = { textColor = ColText }, alignment = TextAnchor.MiddleLeft
        };
        _h2 = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18, fontStyle = FontStyle.Bold,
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
        _btnPrimary = new GUIStyle(GUI.skin.button)
        {
            fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            fixedHeight = 56
        };
        _btnGhost = new GUIStyle(GUI.skin.button)
        {
            fontSize = 16, alignment = TextAnchor.MiddleCenter, fixedHeight = 48
        };
        _chip = new GUIStyle(GUI.skin.button)
        {
            fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            fixedHeight = 48
        };
    }

    void OnGUI()
    {
        if (_mode != AppMode.Settings) return;
        EnsureStyles();

        // Full-bleed chrome over media preview
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.72f));

        _areaX = Margin;
        _areaY = Margin;
        _areaW = Screen.width - Margin * 2f;
        _areaH = Screen.height - Margin * 2f;
        Fill(new Rect(_areaX, _areaY, _areaW, _areaH), ColBg);
        Stroke(new Rect(_areaX, _areaY, _areaW, _areaH), ColStroke, 1f);

        float x = _areaX + Gap;
        float y = _areaY + Gap;
        float innerW = _areaW - Gap * 2f;
        float innerH = _areaH - Gap * 2f;

        DrawHeader(new Rect(x, y, innerW, HeaderH));
        y += HeaderH + Gap;

        float bodyH = innerH - HeaderH - Gap - FooterH - Gap;
        float mainX = x + RailW + Gap;
        float mainW = innerW - RailW - Gap;

        DrawRail(new Rect(x, y, RailW, bodyH));
        DrawMain(new Rect(mainX, y, mainW, bodyH));

        DrawFooter(new Rect(x, _areaY + _areaH - Gap - FooterH, innerW, FooterH));

        HandleSpectrumInput();
    }

    void DrawHeader(Rect r)
    {
        GUI.Label(new Rect(r.x, r.y, 220, r.height), "DropGlitch", _title);
        GUI.Label(new Rect(r.x + 220, r.y + 18, 520, 36),
            "Выдели частоты на спектре → привяжи эффект. Смотри живой EQ.", _body);

        bool live = _external != null && _external.HasFreshData;
        Fill(new Rect(r.xMax - 150, r.y + 16, 150, 40), ColPanel2);
        var liveStyle = new GUIStyle(_h2) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
        liveStyle.normal.textColor = live ? ColLive : new Color(1f, 0.55f, 0.3f);
        GUI.Label(new Rect(r.xMax - 150, r.y + 16, 150, 40), live ? "●  LIVE" : "○  TAP", liveStyle);
    }

    void DrawRail(Rect r)
    {
        Fill(r, ColPanel);
        Stroke(r, ColStroke, 1f);

        float pad = 16f;
        float y = r.y + pad;
        float w = r.width - pad * 2f;

        GUI.Label(new Rect(r.x + pad, y, w, 28), "Медиа", _h2);
        y += 36f;

        float listH = r.height - pad * 2f - 36f - 48f - 12f - 48f - 12f - 200f;
        listH = Mathf.Max(140f, listH);
        Rect listRect = new Rect(r.x + pad, y, w, listH);
        Fill(listRect, ColPanel2);

        GUI.BeginGroup(listRect);
        float contentH = Mathf.Max(listH, _library.Count * 56f);
        _libraryScroll.y = GUI.BeginScrollView(
            new Rect(0, 0, listRect.width, listRect.height),
            _libraryScroll,
            new Rect(0, 0, listRect.width - 16f, contentH),
            false, true).y;

        for (int i = 0; i < _library.Count; i++)
        {
            Rect item = new Rect(8, 8 + i * 56f, listRect.width - 32f, 48f);
            bool sel = i == _selectedMedia;
            Fill(item, sel ? ColAccent : ColPanel);
            var nameStyle = new GUIStyle(_body)
            {
                fontSize = 15, alignment = TextAnchor.MiddleLeft,
                normal = { textColor = ColText }, clipping = TextClipping.Clip
            };
            if (GUI.Button(item, Path.GetFileName(_library[i]), nameStyle))
            {
                _selectedMedia = i;
                if (_video != null && _video.LoadMedia(_library[i]))
                    _status = Path.GetFileName(_library[i]);
            }
        }
        GUI.EndScrollView();
        GUI.EndGroup();
        y += listH + 12f;

        GUI.backgroundColor = ColPanel2;
        if (GUI.Button(new Rect(r.x + pad, y, w, 48), "Выбрать файл…", _btnGhost))
            BrowseAndLoad();
        GUI.backgroundColor = Color.white;
        y += 60f;
        if (GUI.Button(new Rect(r.x + pad, y, w, 44), "Обновить", _btnGhost))
            RefreshLibrary();
        y += 56f;

        GUI.Label(new Rect(r.x + pad, y, w, 28), "Сила эффектов", _h2);
        y += 34f;

        if (_video != null)
        {
            var fx = _video.Effects;
            float rowH = (r.yMax - pad - y) / Mathf.Max(1, fx.Length);
            rowH = Mathf.Clamp(rowH, 36f, 48f);
            for (int i = 0; i < fx.Length; i++)
            {
                float ry = y + i * rowH;
                fx[i].enabled = GUI.Toggle(new Rect(r.x + pad, ry + 6, 22, 22), fx[i].enabled, GUIContent.none);
                GUI.Label(new Rect(r.x + pad + 28, ry + 2, 110, 28), ShortFx(fx[i].title), _body);
                GUI.enabled = fx[i].enabled;
                fx[i].intensity = Slider(new Rect(r.x + pad + 130, ry + 8, w - 130, 24), fx[i].intensity, 0f, 1.5f);
                GUI.enabled = true;
            }
        }
    }

    static string ShortFx(string title)
    {
        if (string.IsNullOrEmpty(title)) return title;
        int slash = title.IndexOf('/');
        return slash > 0 ? title.Substring(0, slash).Trim() : title;
    }

    void DrawMain(Rect r)
    {
        Fill(r, ColPanel);
        Stroke(r, ColStroke, 1f);

        float pad = 18f;
        float y = r.y + pad;
        float w = r.width - pad * 2f;

        // Presets
        GUI.Label(new Rect(r.x + pad, y, w, 26), "Быстрые полосы", _h2);
        y += 32f;
        float chipW = (w - 4 * 10f) / 5f;
        DrawPresetChip(new Rect(r.x + pad, y, chipW, 48), "Kick", 20, 90, "slice");
        DrawPresetChip(new Rect(r.x + pad + (chipW + 10) * 1, y, chipW, 48), "Bass", 40, 180, "melt");
        DrawPresetChip(new Rect(r.x + pad + (chipW + 10) * 2, y, chipW, 48), "Snare", 150, 450, "rgb");
        DrawPresetChip(new Rect(r.x + pad + (chipW + 10) * 3, y, chipW, 48), "Vocal", 300, 3000, "invert");
        DrawPresetChip(new Rect(r.x + pad + (chipW + 10) * 4, y, chipW, 48), "Hi-hats", 5000, 16000, "wave");
        y += 60f;

        GUI.Label(new Rect(r.x + pad, y, w * 0.7f, 24),
            "Потяни по спектру или за край полосы. Светлые столбики — живой EQ.", _body);
        y += 28f;

        // SPECTRUM — hero
        float specH = Mathf.Clamp(SpectrumH, 260f, r.yMax - y - 220f);
        Rect spec = new Rect(r.x + pad, y, w, specH);
        _spectrumScreen = spec;
        DrawLiveSpectrum(spec);
        y += specH + 14f;

        // Band list
        float listH = r.yMax - y - pad;
        Rect list = new Rect(r.x + pad, y, w, Mathf.Max(120f, listH));
        DrawBandList(list);
    }

    void DrawPresetChip(Rect r, string name, float lo, float hi, string effectId)
    {
        GUI.backgroundColor = ColPanel2;
        if (GUI.Button(r, "+  " + name, _chip) && _rack != null)
        {
            _rack.AddPreset(name, lo, hi, effectId);
            _selectedBand = _rack.Bands.Count - 1;
            _status = name + " → " + effectId;
        }
        GUI.backgroundColor = Color.white;
        Stroke(r, ColStroke, 1f);
    }

    void DrawLiveSpectrum(Rect rect)
    {
        Fill(rect, ColSpectrumBg);
        Stroke(rect, ColStroke, 1f);

        float labelH = 22f;
        float plotH = rect.height - labelH;
        Rect plot = new Rect(rect.x, rect.y, rect.width, plotH);

        // 1) Band color washes BEHIND EQ
        if (_rack != null)
        {
            for (int i = 0; i < _rack.Bands.Count; i++)
            {
                var b = _rack.Bands[i];
                if (!b.enabled) continue;
                float x0 = Mathf.Lerp(plot.x, plot.xMax, b.StartNorm);
                float x1 = Mathf.Lerp(plot.x, plot.xMax, b.EndNorm);
                Color c = b.color;
                c.a = i == _selectedBand ? 0.38f : 0.22f;
                Fill(new Rect(x0, plot.y, Mathf.Max(3f, x1 - x0), plot.height), c);
            }
        }

        // 2) LIVE EQ bars on top
        float[] bars = _analyzer != null ? _analyzer.Bars : null;
        int n = bars != null ? bars.Length : 0;
        if (n > 0)
        {
            float gap = 1.5f;
            float barW = Mathf.Max(2f, (plot.width - gap * (n - 1)) / n);
            for (int i = 0; i < n; i++)
            {
                // Boost quiet signal for readability
                float level = Mathf.Clamp01(bars[i]);
                float visual = Mathf.Pow(level, 0.65f);
                float h = Mathf.Max(level > 0.01f ? 4f : 1f, visual * (plot.height - 6f));
                float bx = plot.x + i * (barW + gap);
                float by = plot.yMax - h;

                Color col = Color.Lerp(ColEq, ColEqPeak, visual);
                col.a = 0.92f;
                Fill(new Rect(bx, by, barW, h), col);

                if (_peakHold != null && i < _peakHold.Length)
                {
                    float ph = Mathf.Pow(Mathf.Clamp01(_peakHold[i]), 0.65f) * (plot.height - 6f);
                    float py = plot.yMax - ph;
                    Fill(new Rect(bx, py - 2f, barW, 2f), new Color(1f, 1f, 1f, 0.75f));
                }
            }
        }
        else
        {
            var empty = new GUIStyle(_body) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            GUI.Label(plot, "Нет сигнала спектра — проверь audio tap / BlackHole", empty);
        }

        // 3) Band edge handles + selection outline ON TOP
        if (_rack != null)
        {
            for (int i = 0; i < _rack.Bands.Count; i++)
            {
                var b = _rack.Bands[i];
                if (!b.enabled) continue;
                float x0 = Mathf.Lerp(plot.x, plot.xMax, b.StartNorm);
                float x1 = Mathf.Lerp(plot.x, plot.xMax, b.EndNorm);
                Color edge = new Color(b.color.r, b.color.g, b.color.b, 1f);
                Fill(new Rect(x0 - 3f, plot.y, 6f, plot.height), edge);
                Fill(new Rect(x1 - 3f, plot.y, 6f, plot.height), edge);
                if (i == _selectedBand)
                    Stroke(new Rect(x0, plot.y, Mathf.Max(4f, x1 - x0), plot.height), Color.white, 2f);

                // live drive underline
                float ly = Mathf.Lerp(plot.yMax, plot.y, Mathf.Clamp01(b.level));
                Fill(new Rect(x0, ly, Mathf.Max(4f, x1 - x0), 3f), Color.white);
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

    void DrawHz(Rect spectrum, float t, string text)
    {
        float px = Mathf.Lerp(spectrum.x, spectrum.xMax, t);
        var s = new GUIStyle(_mono) { alignment = TextAnchor.UpperCenter, fontSize = 13 };
        GUI.Label(new Rect(px - 28f, spectrum.yMax - 20f, 56f, 20f), text, s);
    }

    void DrawBandList(Rect list)
    {
        if (_rack == null) return;
        int count = _rack.Bands.Count;
        float rowH = 96f;
        float contentH = Mathf.Max(list.height, count * (rowH + 10f));

        GUI.BeginGroup(list);
        _bandScroll = GUI.BeginScrollView(
            new Rect(0, 0, list.width, list.height),
            _bandScroll,
            new Rect(0, 0, list.width - 18f, contentH),
            false, true);

        for (int i = 0; i < count; i++)
        {
            if (i >= _rack.Bands.Count) break;
            DrawBandCard(new Rect(0, i * (rowH + 10f), list.width - 22f, rowH), i, _rack.Bands[i]);
        }

        GUI.EndScrollView();
        GUI.EndGroup();
    }

    void DrawBandCard(Rect r, int index, AudioBandBinding b)
    {
        bool sel = index == _selectedBand;
        Fill(r, sel ? ColPanel2 : Hex(0x121214));
        Stroke(r, sel ? Color.white : ColStroke, sel ? 2f : 1f);

        // color rail
        Fill(new Rect(r.x, r.y, 8f, r.height), new Color(b.color.r, b.color.g, b.color.b, 1f));

        float x = r.x + 20f;
        float y = r.y + 12f;

        var nameStyle = new GUIStyle(_h2) { fontSize = 20 };
        if (GUI.Button(new Rect(x, y, 340f, 32f), b.name + "   " + b.RangeLabel, nameStyle))
            _selectedBand = index;

        // effect cycle
        int fx = System.Array.IndexOf(EffectIds, b.effectId);
        if (fx < 0) fx = 0;
        float ex = r.xMax - 250f;
        if (GUI.Button(new Rect(ex, y, 40f, 36f), "‹", _btnGhost))
            fx = (fx + EffectIds.Length - 1) % EffectIds.Length;
        Fill(new Rect(ex + 44f, y, 110f, 36f), ColPanel);
        var fxStyle = new GUIStyle(_h2) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
        GUI.Label(new Rect(ex + 44f, y, 110f, 36f), EffectTitles[fx], fxStyle);
        if (GUI.Button(new Rect(ex + 158f, y, 40f, 36f), "›", _btnGhost))
            fx = (fx + 1) % EffectIds.Length;
        b.effectId = EffectIds[fx];
        if (GUI.Button(new Rect(ex + 204f, y, 40f, 36f), "✕", _btnGhost))
        {
            _rack.RemoveAt(index);
            return;
        }

        // envelope sliders — large
        float sy = r.y + 52f;
        float sw = Mathf.Min(160f, (r.width - 80f) / 4f);
        DrawLabeledSlider(new Rect(x, sy, sw + 50f, 36f), "Atk", ref b.attack, 0.05f, 1f, 40f);
        DrawLabeledSlider(new Rect(x + sw + 60f, sy, sw + 50f, 36f), "Dec", ref b.decay, 0.05f, 1f, 40f);
        DrawLabeledSlider(new Rect(x + (sw + 60f) * 2f, sy, sw + 50f, 36f), "Sens", ref b.sens, 0.2f, 3f, 48f);

        // jump meter
        Rect meter = new Rect(x + (sw + 60f) * 3f, sy + 4f, 140f, 28f);
        Fill(meter, Hex(0x0A0A0B));
        Fill(new Rect(meter.x, meter.y, meter.width * Mathf.Clamp01(b.level), meter.height),
            new Color(b.color.r, b.color.g, b.color.b, 1f));
        Stroke(meter, ColStroke, 1f);
        GUI.Label(new Rect(meter.xMax + 10f, sy, 60f, 32f), "jump", _body);
    }

    void DrawLabeledSlider(Rect r, string label, ref float value, float min, float max, float labelW)
    {
        GUI.Label(new Rect(r.x, r.y, labelW, r.height), label, _body);
        value = Slider(new Rect(r.x + labelW, r.y + 6f, r.width - labelW, 24f), value, min, max);
    }

    void DrawFooter(Rect r)
    {
        Fill(r, ColPanel);
        if (!string.IsNullOrEmpty(_status))
            GUI.Label(new Rect(r.x + 16f, r.y + 18f, r.width * 0.35f, 28f), _status, _body);

        float bw = 220f;
        if (GUI.Button(new Rect(r.x + r.width * 0.38f - bw - 10f, r.y + 8f, bw, 48f), "Restart audio tap", _btnGhost))
        {
            if (_external != null) _external.EnsureHelperRunning();
            _status = "Audio tap перезапущен";
        }
        if (GUI.Button(new Rect(r.x + r.width * 0.38f + 10f, r.y + 8f, bw + 40f, 48f), "Наушники + BlackHole", _btnGhost))
            SetupMultiOut();

        GUI.backgroundColor = ColAccent;
        if (GUI.Button(new Rect(r.xMax - 320f, r.y + 4f, 304f, 56f), "ПОЛНЫЙ ЭКРАН", _btnPrimary))
            EnterPerformance();
        GUI.backgroundColor = Color.white;
    }

    void HandleSpectrumInput()
    {
        if (_rack == null || _spectrumScreen.width < 8f) return;

        Event e = Event.current;
        Vector2 m = e.mousePosition;
        // OnGUI mouse is window-space; _spectrumScreen also window-space (we used absolute rects)
        bool over = _spectrumScreen.Contains(m);
        float plotBottom = _spectrumScreen.yMax - 22f;
        Rect plot = new Rect(_spectrumScreen.x, _spectrumScreen.y, _spectrumScreen.width, plotBottom - _spectrumScreen.y);
        if (!plot.Contains(m) && _drag == DragKind.None) return;

        float norm = Mathf.Clamp01(Mathf.InverseLerp(plot.x, plot.xMax, m.x));

        if (e.type == EventType.MouseDown && e.button == 0 && plot.Contains(m))
        {
            int hit = HitBand(norm, m.x, plot, out DragKind kind);
            if (hit >= 0)
            {
                _dragBand = hit;
                _selectedBand = hit;
                _drag = kind;
            }
            else
            {
                _drag = DragKind.Paint;
                _paintStart = norm;
                var b = _rack.AddPreset("Band",
                    AudioBandBinding.NormToHz(norm),
                    AudioBandBinding.NormToHz(Mathf.Min(1f, norm + 0.05f)),
                    "melt");
                b.startNorm = norm;
                b.endNorm = Mathf.Min(1f, norm + 0.03f);
                _dragBand = _rack.Bands.Count - 1;
                _selectedBand = _dragBand;
            }
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && _drag != DragKind.None && _dragBand >= 0 && _dragBand < _rack.Bands.Count)
        {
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
            else if (_drag == DragKind.Paint)
            {
                b.startNorm = Mathf.Min(_paintStart, norm);
                b.endNorm = Mathf.Max(_paintStart, norm);
            }
            e.Use();
        }
        else if (e.type == EventType.MouseUp)
        {
            _drag = DragKind.None;
            _dragBand = -1;
        }
    }

    int HitBand(float norm, float mouseX, Rect plot, out DragKind kind)
    {
        kind = DragKind.None;
        const float edge = 12f;
        for (int i = _rack.Bands.Count - 1; i >= 0; i--)
        {
            var b = _rack.Bands[i];
            float x0 = Mathf.Lerp(plot.x, plot.xMax, b.StartNorm);
            float x1 = Mathf.Lerp(plot.x, plot.xMax, b.EndNorm);
            if (Mathf.Abs(mouseX - x0) <= edge) { kind = DragKind.ResizeLeft; return i; }
            if (Mathf.Abs(mouseX - x1) <= edge) { kind = DragKind.ResizeRight; return i; }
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
        Fill(new Rect(tx - 9f, r.y - 4f, 18f, r.height + 8f), ColText);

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
        string path = NativeFilePicker.PickMediaFile();
        if (string.IsNullOrEmpty(path)) { _status = "Файл не выбран"; return; }
        path = Path.GetFullPath(path.Trim());
        if (_video != null && _video.LoadMedia(path))
        {
            if (!_library.Exists(p => string.Equals(p, path, System.StringComparison.OrdinalIgnoreCase)))
                _library.Insert(0, path);
            _selectedMedia = _library.FindIndex(p =>
                string.Equals(p, path, System.StringComparison.OrdinalIgnoreCase));
            _status = Path.GetFileName(path);
            try
            {
                string destDir = Path.Combine(Application.persistentDataPath, "Media");
                NativeFilePicker.EnsureMediaFolder(destDir);
                string dest = Path.Combine(destDir, Path.GetFileName(path));
                if (!string.Equals(path, dest, System.StringComparison.OrdinalIgnoreCase))
                    File.Copy(path, dest, true);
            }
            catch { /* ignore */ }
        }
        else _status = "Не удалось открыть файл";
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
        catch (System.Exception e) { _status = e.Message; }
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

    static void Stroke(Rect r, Color c, float t)
    {
        Fill(new Rect(r.x, r.y, r.width, t), c);
        Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
        Fill(new Rect(r.x, r.y, t, r.height), c);
        Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
    }
}
