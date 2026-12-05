using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Vẽ module ray SKL dùng chung (một lưới duy nhất cho cả tuyến) bằng GPU instancing.
/// Mỗi module lưu 5 số: x, y, z (toạ độ cục bộ của khối đường), góc quay quanh trục đứng (độ), hệ số co giãn dọc.
/// Phần chính (tấm, khối đỡ) luôn vẽ; phần chi tiết (kẹp, bu lông, đệm) chỉ vẽ khi camera ở gần.
/// </summary>
public static class RailSklDraw
{
    static readonly Dictionary<Material, Material> instanced = new Dictionary<Material, Material>();

    public static Material Instanced(Material m)
    {
        if (m == null || m.enableInstancing) return m;
        if (!instanced.TryGetValue(m, out var copy) || copy == null)
        {
            copy = new Material(m) { name = m.name + " (instanced)", enableInstancing = true, hideFlags = HideFlags.DontSave };
            instanced[m] = copy;
        }
        return copy;
    }

    public static void Build(ref Matrix4x4[] cache, float[] m, Matrix4x4 parent, out Bounds bounds)
    {
        int n = m == null ? 0 : m.Length / 5;
        if (cache == null || cache.Length != n) cache = new Matrix4x4[n];
        bounds = new Bounds();
        for (int i = 0; i < n; i++)
        {
            int k = i * 5;
            var local = Matrix4x4.TRS(new Vector3(m[k], m[k + 1], m[k + 2]), Quaternion.Euler(0f, m[k + 3], 0f), new Vector3(1f, 1f, m[k + 4]));
            cache[i] = parent * local;
            Vector3 p = cache[i].GetColumn(3);
            if (i == 0) bounds = new Bounds(p, Vector3.zero); else bounds.Encapsulate(p);
        }
        bounds.Expand(4f);
    }

    public static void Draw(Mesh mesh, Material mat, Matrix4x4[] mats, Bounds worldBounds, Camera cam)
    {
        if (mesh == null || mat == null || mats == null || mats.Length == 0) return;
        var rp = new RenderParams(Instanced(mat))
        {
            worldBounds = worldBounds,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            camera = cam,
            reflectionProbeUsage = ReflectionProbeUsage.Off,
        };
        Graphics.RenderMeshInstanced(rp, mesh, 0, mats);
    }

    public static bool Skip(Camera cam) => cam == null || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection;
}

/// <summary>Module SKL cho một khối đường đặt sẵn trong scene (scene Vòng đời, Thực hành…).</summary>
[ExecuteAlways]
public sealed class RailSklModules : MonoBehaviour
{
    public Mesh main, detail;
    public Material material;
    [HideInInspector] public float[] modules;
    [Tooltip("Khoảng cách (m) từ camera tới khối đường để vẽ kẹp, bu lông, đệm ray.")]
    public float detailDistance = 70f;

    Matrix4x4[] cache;
    Bounds bounds;
    Matrix4x4 last;

    void OnEnable() { cache = null; RenderPipelineManager.beginCameraRendering += OnCam; }
    void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnCam; }
    void OnValidate() { cache = null; }

    void OnCam(ScriptableRenderContext ctx, Camera cam)
    {
        if (RailSklDraw.Skip(cam) || modules == null || modules.Length < 5) return;
        var l2w = transform.localToWorldMatrix;
        if (cache == null || l2w != last) { RailSklDraw.Build(ref cache, modules, l2w, out bounds); last = l2w; }
        RailSklDraw.Draw(main, material, cache, bounds, cam);
        if (bounds.SqrDistance(cam.transform.position) < detailDistance * detailDistance)
            RailSklDraw.Draw(detail, material, cache, bounds, cam);
    }
}
