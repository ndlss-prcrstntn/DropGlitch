using System;
using UnityEngine;

/// <summary>
/// Draws spectrum as large on-screen GUI bars (always visible) plus optional 3D cubes.
/// </summary>
public class FrequencyBarVisualizer : MonoBehaviour
{
    [SerializeField] AudioSpectrumAnalyzer analyzer;
    [SerializeField] bool drawWorldBars = true;
    [SerializeField] bool drawGuiBars = true;
    [SerializeField] bool drawBackdrop = true;
    [SerializeField] bool overlayVisible = true;
    [SerializeField] float barWidth = 0.18f;
    [SerializeField] float barGap = 0.04f;
    [SerializeField] float maxBarHeight = 6f;
    [SerializeField] float barY = -2.5f;

    Transform[] _bars;
    Material[] _materials;
    Func<string[]> _hudProvider;
    static readonly int ColorId = Shader.PropertyToID("_Color");

    public void Bind(AudioSpectrumAnalyzer source)
    {
        analyzer = source;
    }

    public void SetHudProvider(Func<string[]> provider)
    {
        _hudProvider = provider;
    }

    public void SetDrawWorldBars(bool enabled) => drawWorldBars = enabled;

    public void SetDrawBackdrop(bool enabled)
    {
        drawBackdrop = enabled;
        drawGuiBars = enabled; // when video is showing, keep HUD text only
    }

    public void SetOverlayVisible(bool visible)
    {
        overlayVisible = visible;
        if (!visible)
        {
            drawGuiBars = false;
            drawBackdrop = false;
            drawWorldBars = false;
        }
    }

    void Start()
    {
        if (analyzer == null)
            analyzer = FindObjectOfType<AudioSpectrumAnalyzer>();

        if (analyzer == null)
        {
            Debug.LogError("FrequencyBarVisualizer: AudioSpectrumAnalyzer not found.");
            enabled = false;
            return;
        }

        if (drawWorldBars)
            BuildBars(analyzer.BarCount);
    }

    void Update()
    {
        if (!drawWorldBars || analyzer == null || _bars == null)
            return;

        float[] levels = analyzer.Bars;
        int count = Mathf.Min(_bars.Length, levels.Length);

        for (int i = 0; i < count; i++)
        {
            float h = Mathf.Max(0.05f, levels[i] * maxBarHeight);
            Transform bar = _bars[i];
            bar.localScale = new Vector3(barWidth, h, 0.2f);
            bar.localPosition = new Vector3(bar.localPosition.x, barY + h * 0.5f, 0f);

            if (_materials[i] != null)
                _materials[i].SetColor(ColorId, ColorForBar(i, count, levels[i]));
        }
    }

    void BuildBars(int count)
    {
        _bars = new Transform[count];
        _materials = new Material[count];

        float totalWidth = count * barWidth + (count - 1) * barGap;
        float startX = -totalWidth * 0.5f + barWidth * 0.5f;
        Shader shader = Shader.Find("Unlit/Color");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Standard");

        for (int i = 0; i < count; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"Bar_{i:D2}";
            go.transform.SetParent(transform, false);
            var collider = go.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

            float x = startX + i * (barWidth + barGap);
            go.transform.localPosition = new Vector3(x, barY, 0f);
            go.transform.localScale = new Vector3(barWidth, 0.05f, 0.2f);

            var renderer = go.GetComponent<MeshRenderer>();
            var mat = new Material(shader);
            mat.color = ColorForBar(i, count, 0.2f);
            renderer.sharedMaterial = mat;

            _bars[i] = go.transform;
            _materials[i] = mat;
        }
    }

    static Color ColorForBar(int index, int count, float level)
    {
        float t = (float)index / Mathf.Max(1, count - 1);
        Color baseColor = Color.Lerp(
            new Color(0.15f, 0.85f, 1f),
            new Color(1f, 0.2f, 0.75f),
            t);
        return Color.Lerp(baseColor * 0.25f, baseColor, Mathf.Clamp01(level + 0.15f));
    }

    void OnGUI()
    {
        if (!overlayVisible)
            return;

        if (drawBackdrop)
            DrawFullscreenBackdrop();

        if (analyzer == null)
        {
            GUI.color = Color.red;
            GUI.Label(new Rect(20, 20, 800, 30), UiText.T("analyzer_missing"));
            return;
        }

        if (drawGuiBars)
        {
            float[] levels = analyzer.Bars;
            int count = levels != null ? levels.Length : 0;
            float margin = 40f;
            float top = 110f;
            float bottom = 230f;
            float height = Mathf.Max(120f, Screen.height - top - bottom);
            float width = Screen.width - margin * 2f;
            float gap = 2f;
            float barW = count > 0 ? (width - gap * (count - 1)) / count : width;

            for (int i = 0; i < count; i++)
            {
                float level = Mathf.Clamp01(levels[i]);
                float h = Mathf.Max(4f, level * height);
                float x = margin + i * (barW + gap);
                float y = top + (height - h);
                DrawQuad(new Rect(x, y, barW, h), ColorForBar(i, count, level));
            }

            DrawQuad(new Rect(margin, top + height, width, 2f), new Color(1f, 1f, 1f, 0.35f));
        }

        string[] lines = _hudProvider != null
            ? _hudProvider()
            : new[] { UiText.T("spectrum_title") };

        GUI.color = Color.white;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 15 };
        if (UiText.Font != null)
            style.font = UiText.Font;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!string.IsNullOrEmpty(lines[i]))
                GUI.Label(new Rect(20, 12 + i * 22, Screen.width - 40, 24), lines[i], style);
        }
    }

    static void DrawFullscreenBackdrop()
    {
        float bottomReserve = 220f;
        DrawQuad(
            new Rect(0, 0, Screen.width, Mathf.Max(0f, Screen.height - bottomReserve)),
            new Color(0.03f, 0.03f, 0.05f, 1f));
    }

    static Texture2D _pixel;

    static void DrawQuad(Rect rect, Color color)
    {
        if (_pixel == null)
        {
            _pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _pixel.SetPixel(0, 0, Color.white);
            _pixel.Apply();
        }

        Color prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _pixel);
        GUI.color = prev;
    }
}
