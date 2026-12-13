using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Full-frame light carried by a curling flow. Density remembers the previous frame.
/// </summary>
public class FlowField : MonoBehaviour
{
    const int Size = 512;

    RenderTexture _a;
    RenderTexture _b;
    Material _advect;
    Material _draw;
    MeshRenderer _renderer;
    bool _warm;

    static readonly int ForceId = Shader.PropertyToID("_Force");
    static readonly int TurbId = Shader.PropertyToID("_Turb");
    static readonly int MeltId = Shader.PropertyToID("_Melt");
    static readonly int GainId = Shader.PropertyToID("_Gain");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    void OnEnable()
    {
        Ensure();
    }

    void OnDestroy()
    {
        Release(ref _a);
        Release(ref _b);
        if (_advect != null)
            Destroy(_advect);
        if (_draw != null)
            Destroy(_draw);
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null || _renderer == null)
            return;

        transform.SetParent(cam.transform, false);
        transform.localRotation = Quaternion.identity;
        float height = cam.orthographic ? cam.orthographicSize * 2f : 10f;
        float width = height * Mathf.Max(0.01f, cam.aspect);
        transform.localPosition = new Vector3(0f, 0f, 4f);
        transform.localScale = new Vector3(width, height, 1f);
    }

    public void SetQueue(int queue)
    {
        Ensure();
        if (_draw != null)
            _draw.renderQueue = queue;
    }

    public void Apply(bool visible, float opacity, float force, float turbulence, float melt, float gain)
    {
        Ensure();
        if (_renderer == null || _advect == null || _a == null || _b == null)
            return;

        _renderer.enabled = visible && opacity > 0.001f;
        if (!visible)
            return;

        _advect.SetFloat(ForceId, Mathf.Max(0f, force));
        _advect.SetFloat(TurbId, Mathf.Max(0f, turbulence));
        _advect.SetFloat(MeltId, Mathf.Clamp01(melt));
        int steps = _warm ? 1 : 14;
        _warm = true;
        RenderTexture read = _a;
        RenderTexture write = _b;
        for (int i = 0; i < steps; i++)
        {
            Graphics.Blit(read, write, _advect);
            RenderTexture swap = read;
            read = write;
            write = swap;
        }
        _a = read;
        _b = write;
        _draw.mainTexture = _a;
        _draw.SetFloat(GainId, Mathf.Max(0f, gain));
        _draw.SetFloat(OpacityId, Mathf.Clamp01(opacity));
    }

    void Ensure()
    {
        if (_a == null || _b == null)
        {
            _a = Make();
            _b = Make();
            Clear(_a);
            Clear(_b);
            _warm = false;
        }
        if (_advect == null)
        {
            Shader shader = Shader.Find("DropGlitch/FlowAdvect");
            if (shader == null)
            {
                Debug.LogError("DropGlitch: shader FlowAdvect was not found.");
                return;
            }
            _advect = new Material(shader) { name = "FlowAdvectMat" };
        }
        if (_draw == null)
        {
            Shader shader = Shader.Find("DropGlitch/FlowDraw");
            if (shader == null)
            {
                Debug.LogError("DropGlitch: shader FlowDraw was not found.");
                return;
            }
            _draw = new Material(shader) { name = "FlowDrawMat" };
            _draw.renderQueue = (int)RenderQueue.Transparent + 30;
        }
        if (_renderer != null)
            return;

        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "FlowSheet";
        go.transform.SetParent(transform, false);
        Destroy(go.GetComponent<Collider>());
        _renderer = go.GetComponent<MeshRenderer>();
        _renderer.shadowCastingMode = ShadowCastingMode.Off;
        _renderer.receiveShadows = false;
        _renderer.lightProbeUsage = LightProbeUsage.Off;
        _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        _renderer.sharedMaterial = _draw;
    }

    static RenderTexture Make()
    {
        var rt = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32)
        {
            name = "FlowDensity",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        rt.Create();
        return rt;
    }

    static void Clear(RenderTexture rt)
    {
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(false, true, Color.black);
        RenderTexture.active = prev;
    }

    static void Release(ref RenderTexture rt)
    {
        if (rt == null)
            return;
        rt.Release();
        Destroy(rt);
        rt = null;
    }
}
