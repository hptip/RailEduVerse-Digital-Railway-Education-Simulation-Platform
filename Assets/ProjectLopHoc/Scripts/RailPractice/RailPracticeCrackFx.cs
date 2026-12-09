using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vết nứt trên ray trông như thật: dải mảnh (1–2 mm), ngoằn ngoèo, thuôn hai đầu, có nhánh rẽ,
/// DÁN SÁT bề mặt ray (mỗi điểm bắn tia tìm mặt ray rồi nhô 0,3 mm) – không lồi lên / chìa ra ngoài như khối hộp cũ.
/// </summary>
public partial class RailPracticeManager
{
    /// <summary>
    /// Tạo một vết nứt dọc theo <paramref name="along"/> (dài <paramref name="length"/>), quanh điểm <paramref name="center"/>,
    /// chiếu lên mặt ray theo hướng <paramref name="cast"/> (vd. từ trên xuống cho mặt lăn, từ ngoài vào cho má / thân ray).
    /// </summary>
    GameObject CrackLine(string name, Vector3 center, Vector3 along, Vector3 cast, float length, float width, Material mat, float wander = 0.0035f)
    {
        Physics.SyncTransforms();
        along.Normalize(); cast.Normalize();
        Vector3 across = Vector3.Cross(cast, along).normalized;
        int n = Mathf.Clamp(Mathf.RoundToInt(length / 0.0035f), 8, 120);
        var pts = new List<Vector3>(); var nrm = new List<Vector3>(); var ts = new List<float>();
        float lat = 0f, drift = Random.Range(-1f, 1f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (n - 1f);
            // đường gấp khúc ngẫu nhiên (bước nhỏ, lệch dần) – giống nứt mỏi kim loại
            lat += (Random.Range(-1f, 1f) + drift * 0.35f) * wander * 0.45f;
            lat = Mathf.Clamp(lat, -wander * 2.2f, wander * 2.2f);
            Vector3 p = center + along * ((t - 0.5f) * length) + across * lat;
            if (!SurfaceHit(p, cast, out var hp, out var hn)) continue;
            pts.Add(hp + hn * 0.0003f); nrm.Add(hn); ts.Add(t);
        }
        if (pts.Count < 3) return null;

        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var nn = new List<Vector3>();
        for (int i = 0; i < pts.Count; i++)
        {
            Vector3 tan = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 side = Vector3.Cross(nrm[i], tan).normalized;
            if (side.sqrMagnitude < 0.5f) side = Vector3.Cross(nrm[i], along).normalized;
            float taper = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(ts[i]))), 0.6f) * 0.85f + 0.15f;
            float w = width * 0.5f * taper * Random.Range(0.75f, 1.2f);
            v.Add(pts[i] - side * w); v.Add(pts[i] + side * w);
            nn.Add(nrm[i]); nn.Add(nrm[i]);
            uv.Add(new Vector2(0f, ts[i])); uv.Add(new Vector2(1f, ts[i]));
            if (i > 0) { int b = (i - 1) * 2; tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
        }
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        var mesh = new Mesh { name = name };
        // lưới ở toạ độ thế giới → đổi sang toạ độ của go
        for (int i = 0; i < v.Count; i++) v[i] = go.transform.InverseTransformPoint(v[i]);
        mesh.SetVertices(v); mesh.SetNormals(nn); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = true;
        return go;
    }

    List<MeshCollider> _railCols;

    /// <summary>Va chạm của 4 thanh ray (Ray_Trai… / Ray_Phai…): tạo sẵn nhưng TẮT – chỉ bật trong lúc chiếu vết nứt,
    /// để người chơi đi qua đường không bị vướng ray.</summary>
    List<MeshCollider> RailColliders()
    {
        if (_railCols != null) { _railCols.RemoveAll(c => c == null); if (_railCols.Count > 0) return _railCols; }
        _railCols = new List<MeshCollider>();
        foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string n = mf.gameObject.name;
            if (!(n.StartsWith("Ray_Trai") || n.StartsWith("Ray_Phai")) || mf.sharedMesh == null) continue;
            var mc = mf.GetComponent<MeshCollider>();
            if (mc == null) { mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mc.enabled = false; }
            _railCols.Add(mc);
        }
        return _railCols;
    }

    /// <summary>Tìm mặt ray dưới điểm p theo hướng cast: ưu tiên chính thanh ray, không có thì vật khác (bỏ qua người chơi, trigger).</summary>
    bool SurfaceHit(Vector3 p, Vector3 cast, out Vector3 point, out Vector3 normal)
    {
        point = p; normal = -cast;
        var ray = new Ray(p - cast * 0.06f, cast);
        float bestR = float.MaxValue; bool okR = false;
        foreach (var mc in RailColliders())
        {
            bool was = mc.enabled; mc.enabled = true;
            if (mc.Raycast(ray, out var rh, 0.14f) && rh.distance < bestR) { bestR = rh.distance; point = rh.point; normal = rh.normal; okR = true; }
            mc.enabled = was;
        }
        if (okR) return true;
        var hits = Physics.RaycastAll(p - cast * 0.06f, cast, 0.14f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; bool ok = false;
        foreach (var h in hits)
        {
            if (h.collider == null) continue;
            if (_player != null && h.collider.transform.IsChildOf(_player.transform)) continue;
            if (h.distance < best) { best = h.distance; point = h.point; normal = h.normal; ok = true; }
        }
        return ok;
    }

    /// <summary>Vết nứt kèm 1–2 nhánh rẽ ngắn.</summary>
    void CrackWithBranches(List<GameObject> into, string name, Vector3 center, Vector3 along, Vector3 cast, float length, float width, Material mat, int branches)
    {
        var main = CrackLine(name, center, along, cast, length, width, mat);
        if (main != null) into.Add(main);
        Vector3 across = Vector3.Cross(cast, along).normalized;
        for (int b = 0; b < branches; b++)
        {
            float at = Random.Range(-0.3f, 0.3f) * length;
            float ang = Random.Range(25f, 45f) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 dir = Quaternion.AngleAxis(ang, cast) * along;
            float bl = length * Random.Range(0.22f, 0.38f);
            var g = CrackLine(name + " (nhánh)", center + along * at + dir * bl * 0.5f + across * 0.001f, dir, cast, bl, width * 0.6f, mat, 0.0022f);
            if (g != null) into.Add(g);
        }
    }
}
