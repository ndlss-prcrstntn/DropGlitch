using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hollow point shell. Lobes come from noise on the radius, the rim from overlapping points.
/// </summary>
public class ShellField : MonoBehaviour
{
    const int PointCount = 90000;

    Mesh _mesh;
    MeshRenderer _renderer;
    Material _material;

    static readonly int LobeId = Shader.PropertyToID("_Lobe");
    static readonly int SpinId = Shader.PropertyToID("_Spin");
    static readonly int ScatterId = Shader.PropertyToID("_Scatter");
    static readonly int GrainId = Shader.PropertyToID("_Grain");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    void OnEnable()
    {
        Ensure();
    }

    void OnDestroy()
    {
        if (_mesh != null)
            Destroy(_mesh);
        if (_material != null)
            Destroy(_material);
    }

    public void SetQueue(int queue)
    {
        Ensure();
        if (_material != null)
            _material.renderQueue = queue;
    }

    public void Apply(bool visible, float opacity, float lobe, float spin, float scale, float scatter, float grain)
    {
        Ensure();
        if (_renderer == null || _material == null)
            return;

        _renderer.enabled = visible && opacity > 0.001f;
        transform.localScale = Vector3.one * (3.15f * Mathf.Max(0.05f, scale));
        _material.SetFloat(LobeId, Mathf.Max(0f, lobe));
        _material.SetFloat(SpinId, spin);
        _material.SetFloat(ScatterId, Mathf.Max(0f, scatter));
        _material.SetFloat(GrainId, Mathf.Clamp01(grain));
        _material.SetFloat(OpacityId, Mathf.Clamp01(opacity));
    }

    void Ensure()
    {
        if (_mesh == null)
            _mesh = Build(PointCount);
        if (_material == null)
        {
            Shader shader = Shader.Find("DropGlitch/PointShell");
            if (shader == null)
            {
                Debug.LogError("DropGlitch: shader PointShell was not found.");
                return;
            }
            _material = new Material(shader) { name = "PointShellMat" };
            _material.renderQueue = (int)RenderQueue.Transparent + 20;
        }
        if (_renderer != null)
            return;

        MeshFilter filter = gameObject.GetComponent<MeshFilter>();
        if (filter == null)
            filter = gameObject.AddComponent<MeshFilter>();
        _renderer = gameObject.GetComponent<MeshRenderer>();
        if (_renderer == null)
            _renderer = gameObject.AddComponent<MeshRenderer>();
        _renderer.shadowCastingMode = ShadowCastingMode.Off;
        _renderer.receiveShadows = false;
        _renderer.lightProbeUsage = LightProbeUsage.Off;
        _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        filter.sharedMesh = _mesh;
        _renderer.sharedMaterial = _material;
    }

    static Mesh Build(int count)
    {
        var vertices = new Vector3[count];
        var motion = new Vector4[count];
        var colors = new Color[count];
        var indices = new int[count];
        float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));

        for (int i = 0; i < count; i++)
        {
            float y = 1f - (i / (float)(count - 1)) * 2f;
            float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            float theta = golden * i;
            var p = new Vector3(Mathf.Cos(theta) * ring, y, Mathf.Sin(theta) * ring);
            float ang = Hash(i) * Mathf.PI * 2f;
            vertices[i] = p;
            motion[i] = new Vector4(Mathf.Cos(ang), Mathf.Sin(ang), Mathf.Lerp(0.35f, 1f, Hash(i * 17 + 3)), Hash(i * 5 + 9));
            colors[i] = new Color(i % 2 == 0 ? 0f : 1f, 1f, 1f, 1f);
            indices[i] = i;
        }

        var mesh = new Mesh { name = "PointShell", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.SetUVs(1, motion);
        mesh.SetIndices(indices, MeshTopology.Points, 0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 8f);
        return mesh;
    }

    static float Hash(int n)
    {
        uint x = (uint)n * 747796405u + 2891336453u;
        x = ((x >> (int)(x & 15u)) ^ x) * 73244475u;
        return (x & 65535u) / 65535f;
    }
}
