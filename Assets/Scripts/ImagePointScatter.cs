using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sand made from the picture: fine dots hold the subject, the paper drops out.
/// Scatter throws the sand, then it gathers back.
/// </summary>
public class ImagePointScatter : MonoBehaviour
{
    const int MaxPoints = 1400000;
    const int LayoutVersion = 5;

    Mesh _mesh;
    MeshRenderer _renderer;
    MeshFilter _filter;
    Material _material;
    int _builtWidth;
    int _builtHeight;
    int _builtPixels;
    int _builtSerial;
    int _builtVersion;
    int _builtShape;

    static readonly int ScatterId = Shader.PropertyToID("_Scatter");
    static readonly int HoldId = Shader.PropertyToID("_Hold");
    static readonly int ExtrudeId = Shader.PropertyToID("_Extrude");
    static readonly int ExtrudeDarkId = Shader.PropertyToID("_ExtrudeDark");
    static readonly int ExtrudeScaleId = Shader.PropertyToID("_ExtrudeScale");
    static readonly int ExtrudeSplitId = Shader.PropertyToID("_ExtrudeSplit");
    static readonly int ExtrudeSplitDarkId = Shader.PropertyToID("_ExtrudeSplitDark");
    static readonly int BleedId = Shader.PropertyToID("_Bleed");
    static readonly int CutWhiteId = Shader.PropertyToID("_CutWhite");
    static readonly int CutBlackId = Shader.PropertyToID("_CutBlack");
    static readonly int CutThresholdId = Shader.PropertyToID("_CutThreshold");
    static readonly int CutBlackLevelId = Shader.PropertyToID("_CutBlackLevel");
    static readonly int MeltPreId = Shader.PropertyToID("_MeltPre");
    static readonly int MeltHoldPreId = Shader.PropertyToID("_MeltHoldPre");
    static readonly int MeltMidId = Shader.PropertyToID("_MeltMid");
    static readonly int MeltHoldMidId = Shader.PropertyToID("_MeltHoldMid");
    static readonly int MeltPostId = Shader.PropertyToID("_MeltPost");
    static readonly int MeltHoldPostId = Shader.PropertyToID("_MeltHoldPost");
    static readonly int SlicePreId = Shader.PropertyToID("_SlicePre");
    static readonly int SliceMidId = Shader.PropertyToID("_SliceMid");
    static readonly int SlicePostId = Shader.PropertyToID("_SlicePost");
    static readonly int PointsFirstId = Shader.PropertyToID("_PointsFirst");
    static readonly int FreeId = Shader.PropertyToID("_Free");
    static readonly int FreeTimeId = Shader.PropertyToID("_FreeTime");
    static readonly int FreeRateId = Shader.PropertyToID("_FreeRate");
    static readonly int FreeReturnId = Shader.PropertyToID("_FreeReturn");
    static readonly int FlightId = Shader.PropertyToID("_Flight");
    static readonly int FlightHistId = Shader.PropertyToID("_FlightHist");
    static readonly int SnapId = Shader.PropertyToID("_Snap");
    static readonly int SnapTimeId = Shader.PropertyToID("_SnapTime");
    static readonly int SnapRateId = Shader.PropertyToID("_SnapRate");
    static readonly int SnapReachId = Shader.PropertyToID("_SnapReach");
    static readonly int SnapDirId = Shader.PropertyToID("_SnapDir");
    static readonly int SnapReturnId = Shader.PropertyToID("_SnapReturn");
    static readonly int SnapEdgeId = Shader.PropertyToID("_SnapEdge");
    static readonly int SnapHoldId = Shader.PropertyToID("_SnapHold");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    static readonly int SnapTexelId = Shader.PropertyToID("_SnapTexel");

    const int FlightHist = 32;
    const float FlightHistStep = 0.12f;
    float _freeTime;
    float _flight;
    float _histAcc;
    readonly float[] _hist = new float[FlightHist];
    bool _freeOn;
    float _snapTime;
    bool _snapOn;

    public bool HasPoints => _mesh != null && _mesh.vertexCount >= 4;

    public void Rebuild(BassGlitchVideo video, Texture shape = null, Color32[] pixels = null, int stamp = 0)
    {
        if (video == null || video.MediaQuad == null)
            return;

        // The material texture becomes the composited canvas. The cloud has to stay
        // on the source picture, or volume turns into one flat jump.
        // A layer still replaces that picture for this cloud only.
        Texture tex = shape != null ? shape : (video.SourceTexture != null ? video.SourceTexture : video.MediaTexture);
        if (tex == null)
            return;
        int w = tex.width;
        int h = tex.height;
        if (w < 2 || h < 2)
            return;

        Color32[] src = shape != null ? pixels : video.SourcePixels;
        int token = src != null ? src.Length : 0;
        int shapeId = shape != null ? stamp : 0;
        int serial = shape != null ? stamp : video.SourceSerial;
        if (_mesh != null && _builtWidth == w && _builtHeight == h && _builtPixels == token
            && _builtSerial == serial && _builtVersion == LayoutVersion && _builtShape == shapeId)
        {
            EnsureRenderer(video.MediaQuad);
            return;
        }

        BuildMesh(w, h, src);
        _builtWidth = w;
        _builtHeight = h;
        _builtPixels = token;
        _builtSerial = serial;
        _builtVersion = LayoutVersion;
        _builtShape = shapeId;
        EnsureRenderer(video.MediaQuad);
    }

    public void SetLive(bool visible, float scatter, float hold, MeshRenderer quad, Texture tex, Color paper)
    {
        if (_renderer == null && quad != null)
            EnsureRenderer(quad);
        if (_renderer == null || _material == null)
            return;

        _renderer.enabled = visible && HasPoints;
        if (tex != null)
            _material.mainTexture = tex;
        _material.SetFloat(ScatterId, scatter);
        _material.SetFloat(HoldId, Mathf.Clamp01(hold));
    }

    public void SetOpacity(float opacity)
    {
        if (_material == null)
            return;
        _material.SetFloat(OpacityId, Mathf.Clamp01(opacity));
    }

    public void SetQueue(int queue)
    {
        if (_material == null)
            return;
        _material.renderQueue = queue;
    }

    public void SetDepth(float light, float dark, float splitLight, float splitDark, float pictureScale)
    {
        if (_material == null)
            return;
        _material.SetFloat(ExtrudeId, light);
        _material.SetFloat(ExtrudeDarkId, dark);
        _material.SetFloat(ExtrudeSplitId, splitLight);
        _material.SetFloat(ExtrudeSplitDarkId, splitDark);
        _material.SetFloat(ExtrudeScaleId, Mathf.Max(0.001f, pictureScale));
    }

    public void SetCanvas(float bleed)
    {
        if (_material == null)
            return;
        _material.SetVector(BleedId, new Vector4(bleed, bleed, 0f, 0f));
    }

    public void SetStackMotion(
        float meltPre, float holdPre,
        float meltMid, float holdMid,
        float meltPost, float holdPost,
        float slicePre, float sliceMid, float slicePost,
        bool pointsFirst)
    {
        if (_material == null)
            return;
        _material.SetFloat(MeltPreId, Mathf.Clamp01(meltPre));
        _material.SetFloat(MeltHoldPreId, Mathf.Clamp01(holdPre));
        _material.SetFloat(MeltMidId, Mathf.Clamp01(meltMid));
        _material.SetFloat(MeltHoldMidId, Mathf.Clamp01(holdMid));
        _material.SetFloat(MeltPostId, Mathf.Clamp01(meltPost));
        _material.SetFloat(MeltHoldPostId, Mathf.Clamp01(holdPost));
        _material.SetFloat(SlicePreId, Mathf.Max(0f, slicePre));
        _material.SetFloat(SliceMidId, Mathf.Max(0f, sliceMid));
        _material.SetFloat(SlicePostId, Mathf.Max(0f, slicePost));
        _material.SetFloat(PointsFirstId, pointsFirst ? 1f : 0f);
    }

    public void SetFreeFlight(bool on, float reach, float drive, float decay)
    {
        if (_material == null)
            return;
        if (on)
        {
            if (!_freeOn)
            {
                _freeTime = 0f;
                _flight = 0f;
                _histAcc = 0f;
                for (int i = 0; i < FlightHist; i++)
                    _hist[i] = 0f;
            }
            float dt = Time.deltaTime;
            _freeTime += dt;
            _flight += (0.12f + Mathf.Clamp01(drive)) * dt;
            _histAcc += dt;
            int shifts = 0;
            while (_histAcc >= FlightHistStep && shifts < FlightHist)
            {
                for (int i = FlightHist - 1; i > 0; i--)
                    _hist[i] = _hist[i - 1];
                _histAcc -= FlightHistStep;
                shifts++;
            }
            _hist[0] = _flight;
        }
        else
        {
            _freeTime = 0f;
            _flight = 0f;
        }
        _freeOn = on;
        _material.SetFloat(FreeId, on ? 1f : 0f);
        _material.SetFloat(FreeTimeId, _freeTime);
        _material.SetFloat(FreeRateId, Mathf.Max(0f, reach));
        _material.SetFloat(FreeReturnId, Mathf.Clamp01(decay));
        _material.SetFloat(FlightId, _flight);
        _material.SetFloatArray(FlightHistId, _hist);
        ApplyCloudBounds();
    }

    public void SetSnap(bool on, float angleDeg, float distance, float speed, bool comeBack, float edge, float hold)
    {
        if (_material == null)
            return;
        if (on)
        {
            if (!_snapOn)
                _snapTime = 0f;
            _snapTime += Time.deltaTime;
        }
        else
            _snapTime = 0f;
        _snapOn = on;
        float rad = angleDeg * Mathf.Deg2Rad;
        var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        _material.SetFloat(SnapId, on ? 1f : 0f);
        _material.SetFloat(SnapTimeId, _snapTime);
        _material.SetFloat(SnapReachId, Mathf.Max(0f, distance));
        _material.SetFloat(SnapRateId, Mathf.Clamp01(speed));
        _material.SetFloat(SnapReturnId, comeBack ? 1f : 0f);
        _material.SetFloat(SnapEdgeId, Mathf.Clamp01(edge));
        _material.SetFloat(SnapHoldId, Mathf.Clamp01(hold));
        _material.SetVector(SnapDirId, new Vector4(dir.x, dir.y, 0f, 0f));
        if (_builtWidth > 1 && _builtHeight > 1)
            _material.SetVector(SnapTexelId, new Vector4(1f / _builtWidth, 1f / _builtHeight, 0f, 0f));
        ApplyCloudBounds();
    }

    void ApplyCloudBounds()
    {
        if (_mesh == null)
            return;
        bool wide = _freeOn || _snapOn;
        _mesh.bounds = new Bounds(Vector3.zero, wide ? new Vector3(8000f, 8000f, 160f) : new Vector3(8f, 8f, 160f));
    }

    public void SetCut(bool white, bool black, float whiteLevel, float blackLevel)
    {
        if (_material == null)
            return;
        _material.SetFloat(CutWhiteId, white ? 1f : 0f);
        _material.SetFloat(CutBlackId, black ? 1f : 0f);
        _material.SetFloat(CutThresholdId, whiteLevel);
        _material.SetFloat(CutBlackLevelId, blackLevel);
    }

    void EnsureRenderer(MeshRenderer quad)
    {
        if (quad == null)
            return;

        if (_filter == null)
        {
            var go = new GameObject("ImagePoints");
            go.transform.SetParent(quad.transform, false);
            _filter = go.AddComponent<MeshFilter>();
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        else if (_renderer.transform.parent != quad.transform)
        {
            _renderer.transform.SetParent(quad.transform, false);
        }

        _renderer.transform.localPosition = Vector3.zero;
        _renderer.transform.localRotation = Quaternion.identity;
        _renderer.transform.localScale = Vector3.one;

        if (_material == null)
        {
            Shader shader = Shader.Find("DropGlitch/PointScatter");
            if (shader == null)
            {
                Debug.LogError("DropGlitch: shader PointScatter was not found.");
                return;
            }

            _material = new Material(shader) { name = "PointScatterMat" };
            _material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
        }

        _filter.sharedMesh = _mesh;
        _renderer.sharedMaterial = _material;
    }

    void BuildMesh(int w, int h, Color32[] src)
    {
        bool filter = src != null && src.Length == w * h;
        int step = 1;
        int count = CountPoints(w, h, src, filter, 1);
        if (count > MaxPoints)
        {
            step = Mathf.Max(2, Mathf.CeilToInt(Mathf.Sqrt(count / (float)MaxPoints)));
            count = CountPoints(w, h, src, filter, step);
        }

        if (count < 1)
        {
            if (_mesh != null)
                _mesh.Clear();
            return;
        }

        int n = count;
        var vertices = new Vector3[n];
        var uv = new Vector2[n];
        var motion = new Vector4[n];
        var colors = new Color[n];
        var indices = new int[n];

        int p = 0;
        int seed = 0;
        int rows = Mathf.Max(1, Mathf.CeilToInt(h / (float)step));
        int cols = Mathf.Max(1, Mathf.CeilToInt(w / (float)step));
        for (int gy = 0; gy < rows && p < n; gy++)
        {
            int py = Mathf.Min(h - 1, gy * step + step / 2);
            for (int gx = 0; gx < cols && p < n; gx++)
            {
                int px = Mathf.Min(w - 1, gx * step + step / 2);
                if (filter && SkipPixel(src[py * w + px]))
                {
                    seed++;
                    continue;
                }

                float u = (px + 0.5f) / w;
                float vv = (py + 0.5f) / h;
                var center = new Vector2(u - 0.5f, vv - 0.5f);
                float ang = Hash(seed) * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                float speed = Mathf.Lerp(0.15f, 1.05f, Hash(seed * 17 + 3));
                float rank = Hash(seed * 5 + 9);
                float luma = 1f;
                if (filter)
                {
                    Color32 c = src[py * w + px];
                    luma = ((c.r * 77 + c.g * 150 + c.b * 29) >> 8) / 255f;
                }

                vertices[p] = new Vector3(center.x, center.y, 0f);
                uv[p] = new Vector2(u, vv);
                motion[p] = new Vector4(dir.x, dir.y, speed, rank);
                colors[p] = new Color(luma, luma, luma, 1f);
                indices[p] = p;
                p++;
                seed++;
            }
        }

        if (_mesh == null)
        {
            _mesh = new Mesh { name = "ImagePoints" };
            _mesh.indexFormat = IndexFormat.UInt32;
        }
        else
        {
            _mesh.Clear();
            _mesh.indexFormat = IndexFormat.UInt32;
        }

        _mesh.vertices = vertices;
        _mesh.uv = uv;
        _mesh.colors = colors;
        _mesh.SetUVs(1, motion);
        _mesh.SetIndices(indices, MeshTopology.Points, 0);
        // Z is written in on-screen units, so the bounds have to cover that depth.
        _mesh.bounds = new Bounds(Vector3.zero, new Vector3(8f, 8f, 160f));
    }

    static int CountPoints(int w, int h, Color32[] src, bool filter, int step)
    {
        int rows = Mathf.Max(1, Mathf.CeilToInt(h / (float)step));
        int cols = Mathf.Max(1, Mathf.CeilToInt(w / (float)step));
        if (!filter)
            return rows * cols;

        int n = 0;
        for (int gy = 0; gy < rows; gy++)
        {
            int py = Mathf.Min(h - 1, gy * step + step / 2);
            for (int gx = 0; gx < cols; gx++)
            {
                int px = Mathf.Min(w - 1, gx * step + step / 2);
                if (!SkipPixel(src[py * w + px]))
                    n++;
            }
        }
        return n;
    }

    static bool SkipPixel(Color32 c)
    {
        int luma = (c.r * 77 + c.g * 150 + c.b * 29) >> 8;
        return c.a < 16 || luma < 8;
    }

    static float Hash(int n)
    {
        uint x = (uint)n * 747796405u + 2891336453u;
        x = ((x >> (int)(x & 15u)) ^ x) * 73244475u;
        return (x & 65535u) / 65535f;
    }
}
