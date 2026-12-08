using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Thay lớp trên của đường ray (tấm bê tông, khối đỡ, đệm, kẹp, ray) bằng module SKL tách rời (MB-EBS) đã giảm đỉnh,
/// giữ nguyên nền / kết cấu bên dưới của lưới gốc.
///
///  • Ray tuyến Yên Tử (khúc streaming): mỗi khúc → 1 lưới chính (nền cũ + tấm, khối đỡ, ray) và 1 lưới chi tiết
///    (kẹp, bu lông, đệm…) chỉ tải khi đoạn ray ở gần đoàn tàu. Lưới cũ được chuyển ra khỏi Resources (giữ bản sao).
///  • Ray trong các scene (Vòng đời, Yên Tử, Zone…): thay lưới, thêm con "ChiTietRay" + LODGroup.
///
/// Toàn bộ dùng chung shader màu theo đỉnh "UTT/Railway Vertex Colour Matte": ray có màu xám 192 để được tô kiểu mới
/// (thân gỉ, mặt lăn sáng). Không thêm vật liệu, không tăng draw call so với trước.
/// </summary>
public static class RailTrackUpgrade
{
    const string QuestFolder = "Assets/ProjectLopHoc/Generated/QuestRailway";
    const string OldRes = QuestFolder + "/Resources/YenTuQuestRails";
    const string OldResBackup = QuestFolder + "/_RayCu_YenTuQuestRails";
    const string NewResName = "YenTuQuestRailsSKL";
    const string NewRes = QuestFolder + "/Resources/" + NewResName;
    const string SceneOut = "Assets/ProjectLopHoc/Generated/RailUpgrade";
    const string ShaderName = "UTT/Railway Vertex Colour Matte";
    const float RailH = RailPracticeSceneBuilder.RailH;

    /// <summary>Chạy không hỏi (dùng cho quy trình tự động): hộp thoại tự đồng ý, lỗi được ném ra ngoài.</summary>
    internal static bool Silent;
    internal static string LastReport = "";
    static bool Ask(string title, string msg, string ok, string cancel) => Silent || EditorUtility.DisplayDialog(title, msg, ok, cancel);
    static void Tell(string title, string msg, string ok = "OK")
    {
        LastReport = msg;
        if (Silent) Debug.Log("[RayKieuMoi] " + msg); else EditorUtility.DisplayDialog(title, msg, ok);
    }

    static readonly string[] Scenes =
    {
        "Assets/ProjectLopHoc/Scenes/QuanLyVongDoiTaiSan.unity",
        "Assets/ProjectLopHoc/Scenes/YenTuHaLongXanh.unity",
    };

    // Màu theo đỉnh (tránh xám 192 ± 3 – màu dành cho ray).
    static readonly Color32 CSlab = new Color32(150, 150, 145, 255);
    static readonly Color32 CConcrete = new Color32(176, 175, 168, 255);
    static readonly Color32 CRubber = new Color32(30, 30, 32, 255);
    static readonly Color32 CPlastic = new Color32(50, 50, 54, 255);
    static readonly Color32 CSteel = new Color32(74, 74, 77, 255);
    static readonly Color32 CGalv = new Color32(152, 154, 158, 255);
    static readonly Color32 CClip = new Color32(38, 39, 42, 255);
    static readonly Color32 CRail = new Color32(192, 192, 192, 255);

    // Màu đỉnh lớp trên của lưới ray cũ (tấm, khối, đệm, kẹp, ray) – sẽ bị bỏ.
    static readonly int[] UpperColours = { 0x3c3c3c, 0x454545, 0x787878, 0x7f7f7f, 0x808080, 0x838383, 0x8e8e8e, 0xc0c0c0, 0xc8c8c8, 0xe0dfdb, 0xff0000 };

    // ------------------------------------------------------------------
    sealed class KPart { public Vector3[] v, n; public int[] t; public Color32 c; }
    sealed class Kit
    {
        public float length;
        public readonly List<KPart> main = new List<KPart>(), detail = new List<KPart>();
        public int mainVerts, detailVerts;
    }

    static Kit BuildKit(System.Text.StringBuilder report)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(RailPracticeSceneBuilder.ModuleFbx);
        if (fbx == null) throw new System.Exception("Không tìm thấy module SKL: " + RailPracticeSceneBuilder.ModuleFbx);
        if (AssetImporter.GetAtPath(RailPracticeSceneBuilder.ModuleFbx) is ModelImporter mi && !mi.isReadable)
        {
            mi.isReadable = true;
            mi.SaveAndReimport();
            fbx = AssetDatabase.LoadAssetAtPath<GameObject>(RailPracticeSceneBuilder.ModuleFbx);
        }
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var tpl = (GameObject)PrefabUtility.InstantiatePrefab(fbx, preview);
            tpl.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var info = RailPracticeSceneBuilder.AnalyseTemplate(tpl, report);
            Quaternion toTrack = Quaternion.Inverse(Quaternion.LookRotation(info.along, Vector3.up));
            Matrix4x4 frame = Matrix4x4.Rotate(toTrack) * Matrix4x4.Translate(-info.trackCenter);

            var buffers = new Dictionary<string, RailPracticeSceneBuilder.MeshBuffer>();
            var colours = new Dictionary<string, Color32>();
            var isMain = new Dictionary<string, bool>();
            var cells = new Dictionary<string, float>();
            void Add(MeshRenderer r, string key, Color32 c, bool main, float cell)
            {
                var src = r.GetComponent<MeshFilter>().sharedMesh;
                if (!buffers.TryGetValue(key, out var b)) { buffers[key] = b = new RailPracticeSceneBuilder.MeshBuffer(); colours[key] = c; isMain[key] = main; cells[key] = cell; }
                b.Append(src, frame * r.transform.localToWorldMatrix);
            }
            foreach (var r in info.statics)
            {
                string n = r.gameObject.name;
                if (n.StartsWith("TamNenBetong")) Add(r, "slab", CSlab, true, 0.16f);
                else if (RailPracticeSceneBuilder.SleeperName.IsMatch(n) || n.Contains("_KhoiDo_")) Add(r, "concrete", CConcrete, true, 0.07f);
                else if (n.Contains("_TamDe_") || n.Contains("_TamDemMong_")) Add(r, "rubber", CRubber, false, 0.07f);
                else if (n.Contains("_TamDanHuong_")) Add(r, "plastic", CPlastic, false, 0.06f);
                else if (n.Contains("_VongDem_")) Add(r, "galv", CGalv, false, 0.035f);
                else Add(r, "steel", CSteel, false, 0.045f);
            }
            foreach (var r in info.clips) Add(r, "clip", CClip, false, 0.03f);
            foreach (var r in info.bolts) Add(r, "bolt", CGalv, false, 0.03f);
            foreach (var r in info.pads) Add(r, "pad", CRubber, false, 0.07f);

            // Căn giữa module theo chiều dọc (theo tấm nền).
            float zMin = float.MaxValue, zMax = float.MinValue;
            foreach (var p in buffers["slab"].v) { zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z); }
            float zc = (zMin + zMax) * 0.5f;

            var kit = new Kit { length = info.moduleLength };
            foreach (var kv in buffers)
            {
                var part = Cluster(kv.Value, cells[kv.Key], colours[kv.Key]);
                for (int i = 0; i < part.v.Length; i++) part.v[i].z -= zc;
                if (isMain[kv.Key]) { kit.main.Add(part); kit.mainVerts += part.v.Length; }
                else { kit.detail.Add(part); kit.detailVerts += part.v.Length; }
            }
            report.AppendLine($"• Module giản lược: phần chính {kit.mainVerts:N0} đỉnh, phần chi tiết {kit.detailVerts:N0} đỉnh / module {kit.length:0.00} m.");
            return kit;
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
    }

    /// <summary>Giảm đỉnh gom ô lưới theo kích thước ô (mét), tách theo hướng mặt để giữ cạnh.</summary>
    static KPart Cluster(RailPracticeSceneBuilder.MeshBuffer b, float cell, Color32 colour)
    {
        var map = new Dictionary<(int, int, int, int), int>();
        var sum = new List<Vector3>(); var cnt = new List<int>(); var nsum = new List<Vector3>();
        var tris = new List<int>();
        int Idx(Vector3 p, int bin, Vector3 fn)
        {
            var key = (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell), bin);
            if (!map.TryGetValue(key, out int i)) { i = sum.Count; map[key] = i; sum.Add(Vector3.zero); cnt.Add(0); nsum.Add(Vector3.zero); }
            sum[i] += p; cnt[i]++; nsum[i] += fn;
            return i;
        }
        for (int t = 0; t + 2 < b.t.Count; t += 3)
        {
            Vector3 p0 = b.v[b.t[t]], p1 = b.v[b.t[t + 1]], p2 = b.v[b.t[t + 2]];
            Vector3 fn = Vector3.Cross(p1 - p0, p2 - p0);
            if (fn.sqrMagnitude < 1e-14f) continue;
            float ax = Mathf.Abs(fn.x), ay = Mathf.Abs(fn.y), az = Mathf.Abs(fn.z);
            int bin = ax >= ay && ax >= az ? (fn.x >= 0 ? 0 : 1) : ay >= az ? (fn.y >= 0 ? 2 : 3) : (fn.z >= 0 ? 4 : 5);
            int i0 = Idx(p0, bin, fn), i1 = Idx(p1, bin, fn), i2 = Idx(p2, bin, fn);
            if (i0 == i1 || i1 == i2 || i0 == i2) continue;
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
        }
        // bỏ đỉnh không còn tam giác nào
        var used = new int[sum.Count]; for (int i = 0; i < used.Length; i++) used[i] = -1;
        var v = new List<Vector3>(); var n = new List<Vector3>();
        for (int i = 0; i < tris.Count; i++)
        {
            int o = tris[i];
            if (used[o] < 0) { used[o] = v.Count; v.Add(sum[o] / cnt[o]); n.Add(nsum[o].normalized); }
            tris[i] = used[o];
        }
        return new KPart { v = v.ToArray(), n = n.ToArray(), t = tris.ToArray(), c = colour };
    }

    // ------------------------------------------------------------------
    // Đa thức chuẩn hoá theo lý trình (bình phương tối thiểu).
    sealed class Poly
    {
        double sc, sh; double[] c;
        public static Poly Fit(List<Vector2> pts, int degree)
        {
            var p = new Poly();
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (var q in pts) { lo = System.Math.Min(lo, q.x); hi = System.Math.Max(hi, q.x); }
            p.sc = (lo + hi) * 0.5; p.sh = System.Math.Max(1e-3, (hi - lo) * 0.5);
            int n = degree + 1;
            var A = new double[n, n + 1];
            foreach (var q in pts)
            {
                double x = (q.x - p.sc) / p.sh;
                var pw = new double[2 * n];
                pw[0] = 1; for (int i = 1; i < pw.Length; i++) pw[i] = pw[i - 1] * x;
                for (int r = 0; r < n; r++) { for (int k = 0; k < n; k++) A[r, k] += pw[r + k]; A[r, n] += pw[r] * q.y; }
            }
            for (int col = 0; col < n; col++)
            {
                int piv = col;
                for (int r = col + 1; r < n; r++) if (System.Math.Abs(A[r, col]) > System.Math.Abs(A[piv, col])) piv = r;
                for (int k = 0; k <= n; k++) { var tmp = A[col, k]; A[col, k] = A[piv, k]; A[piv, k] = tmp; }
                double d = A[col, col]; if (System.Math.Abs(d) < 1e-12) d = 1e-12;
                for (int k = 0; k <= n; k++) A[col, k] /= d;
                for (int r = 0; r < n; r++)
                {
                    if (r == col) continue;
                    double f = A[r, col];
                    for (int k = 0; k <= n; k++) A[r, k] -= f * A[col, k];
                }
            }
            p.c = new double[n]; for (int i = 0; i < n; i++) p.c[i] = A[i, n];
            return p;
        }
        public float At(float s)
        {
            double x = (s - sc) / sh, r = 0; for (int i = c.Length - 1; i >= 0; i--) r = r * x + c[i]; return (float)r;
        }
        public float D(float s)
        {
            double x = (s - sc) / sh, r = 0; for (int i = c.Length - 1; i >= 1; i--) r = r * x + c[i] * i; return (float)(r / sh);
        }
    }

    static bool Near(Color32 c, int rgb, int tol)
        => Mathf.Abs(c.r - ((rgb >> 16) & 255)) <= tol && Mathf.Abs(c.g - ((rgb >> 8) & 255)) <= tol && Mathf.Abs(c.b - (rgb & 255)) <= tol;
    static bool IsUpper(Color32 c) { foreach (int u in UpperColours) if (Near(c, u, 1)) return true; return false; }

    sealed class Builder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Color32> c = new List<Color32>();
        public readonly List<int> t = new List<int>();
        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0, true);
            return m;
        }
    }

    /// <summary>Nâng cấp một lưới ray. Trả về false (kèm lý do) nếu lưới không phải khối đường ray dạng gốc.</summary>
    static bool Upgrade(Mesh old, Kit kit, out Mesh main, out float[] modules, out string why)
    {
        main = null; modules = null; why = null;
        if (old.subMeshCount != 1) { why = "nhiều submesh"; return false; }
        Vector3[] pv; Vector3[] pn; Color32[] pc; int[] tri;
        try { pv = old.vertices; pn = old.normals; pc = old.colors32; tri = old.triangles; }
        catch { why = "không đọc được lưới"; return false; }
        if (pc == null || pc.Length != pv.Length || pn == null || pn.Length != pv.Length) { why = "không có màu đỉnh"; return false; }

        // 1. Đỉnh mặt lăn ray cũ.
        float yMax = float.MinValue;
        for (int i = 0; i < pv.Length; i++) if (Near(pc[i], 0xc0c0c0, 2)) yMax = Mathf.Max(yMax, pv[i].y);
        if (yMax == float.MinValue) { why = "không có ray"; return false; }
        var tops = new List<Vector3>();
        for (int i = 0; i < pv.Length; i++)
            if (Near(pc[i], 0xc0c0c0, 2) && pv[i].y >= yMax - 0.004f) tops.Add(pv[i]);
        if (tops.Count < 8) { why = "quá ít điểm mặt lăn"; return false; }

        // 2. Trục dọc (PCA trên mặt phẳng xz).
        Vector2 mu = Vector2.zero; foreach (var p in tops) mu += new Vector2(p.x, p.z); mu /= tops.Count;
        double sxx = 0, sxz = 0, szz = 0;
        foreach (var p in tops) { double dx = p.x - mu.x, dz = p.z - mu.y; sxx += dx * dx; sxz += dx * dz; szz += dz * dz; }
        double ang = 0.5 * System.Math.Atan2(2 * sxz, sxx - szz);
        var a = new Vector2((float)System.Math.Cos(ang), (float)System.Math.Sin(ang));
        var b = new Vector2(a.y, -a.x); // = cross(up, a): bên phải
        float S(Vector3 p) => Vector2.Dot(new Vector2(p.x, p.z) - mu, a);
        float Lt(Vector3 p) => Vector2.Dot(new Vector2(p.x, p.z) - mu, b);

        var all = new List<Vector2>(); foreach (var p in tops) all.Add(new Vector2(S(p), Lt(p)));
        var lin = Poly.Fit(all, 1);
        var left = new List<Vector2>(); var right = new List<Vector2>(); var ys = new List<Vector2>();
        for (int i = 0; i < tops.Count; i++)
        {
            (all[i].y < lin.At(all[i].x) ? left : right).Add(all[i]);
            ys.Add(new Vector2(all[i].x, tops[i].y));
        }
        if (left.Count < 3 || right.Count < 3) { why = "không tách được 2 ray"; return false; }
        float sMin = float.MinValue, sMax = float.MaxValue;
        foreach (var side in new[] { left, right })
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var q in side) { lo = Mathf.Min(lo, q.x); hi = Mathf.Max(hi, q.x); }
            sMin = Mathf.Max(sMin, lo); sMax = Mathf.Min(sMax, hi);
        }
        float len = sMax - sMin;
        if (len < 1.5f) { why = "đoạn quá ngắn"; return false; }
        int deg = len > 20f ? 3 : 1;
        var fl = Poly.Fit(left, deg); var fr = Poly.Fit(right, deg); var fy = Poly.Fit(ys, 1);
        float gauge = fr.At((sMin + sMax) * 0.5f) - fl.At((sMin + sMax) * 0.5f);
        if (gauge < 1.3f || gauge > 1.7f) { why = $"khổ đo được {gauge:0.000} m bất thường"; return false; }

        float C(float s) => (fl.At(s) + fr.At(s)) * 0.5f;
        float CD(float s) => (fl.D(s) + fr.D(s)) * 0.5f;
        Vector3 P(float s, float lat, float y) { var q = mu + a * s + b * lat; return new Vector3(q.x, y, q.y); }
        Vector3 Tan(float s, System.Func<float, float> d) { var q = a + b * d(s); return new Vector3(q.x, 0f, q.y).normalized; }

        // 3. Giữ phần nền / kết cấu của lưới cũ.
        var M = new Builder();
        var remap = new Dictionary<int, int>();
        for (int i = 0; i + 2 < tri.Length; i += 3)
        {
            int i0 = tri[i];
            var p0 = pv[i0];
            bool drop = IsUpper(pc[i0]) && p0.y > -0.05f && Mathf.Abs(Lt(p0) - C(S(p0))) < 1.7f;
            if (drop) continue;
            for (int kk = 0; kk < 3; kk++)
            {
                int j = tri[i + kk];
                if (!remap.TryGetValue(j, out int r)) { r = M.v.Count; remap[j] = r; M.v.Add(pv[j]); M.n.Add(pn[j]); M.c.Add(pc[j]); }
                M.t.Add(r);
            }
        }
        int kept = M.v.Count;

        // 4. Module SKL dọc theo đường cong.
        int count = Mathf.Max(1, Mathf.RoundToInt(len / kit.length));
        float step = len / count, k = step / kit.length;
        var mods = new float[count * 5];
        for (int m = 0; m < count; m++)
        {
            float s = sMin + (m + 0.5f) * step;
            Vector3 o = P(s, C(s), fy.At(s) - RailH);
            Vector3 tg = Tan(s, CD);
            mods[m * 5] = o.x; mods[m * 5 + 1] = o.y; mods[m * 5 + 2] = o.z;
            mods[m * 5 + 3] = Mathf.Atan2(tg.x, tg.z) * Mathf.Rad2Deg; mods[m * 5 + 4] = k;
        }
        modules = mods;

        // 5. Ray 49E1 liên tục.
        foreach (var f in new[] { fl, fr })
            RailStrip(M, sMin, sMax, s => P(s, f.At(s), fy.At(s) - RailH), s => Vector3.Cross(Vector3.up, Tan(s, f.D)).normalized);

        main = M.ToMesh(old.name + "_SKL");
        why = $"giữ {kept:N0} đỉnh nền, {count} module, khổ {gauge:0.000} m";
        return true;
    }

    static void Emit(Builder B, KPart part, Vector3 o, Quaternion rot, float k)
    {
        int baseIdx = B.v.Count;
        for (int i = 0; i < part.v.Length; i++)
        {
            var q = part.v[i]; q.z *= k;
            B.v.Add(o + rot * q);
            var nn = part.n[i]; nn.z /= k;
            B.n.Add((rot * nn).normalized);
            B.c.Add(part.c);
        }
        foreach (int i in part.t) B.t.Add(baseIdx + i);
    }

    static readonly Vector2[] RailHalf =
    {
        new Vector2(0f, 0f), new Vector2(0.0625f, 0f), new Vector2(0.0625f, 0.0105f), new Vector2(0.02f, 0.024f),
        new Vector2(0.0075f, 0.032f), new Vector2(0.0075f, 0.104f), new Vector2(0.02f, 0.112f), new Vector2(0.0335f, 0.118f),
        new Vector2(0.0335f, 0.14f), new Vector2(0.03f, 0.147f), new Vector2(0.02f, 0.149f), new Vector2(0f, 0.149f),
    };

    static void RailStrip(Builder B, float s0, float s1, System.Func<float, Vector3> basePt, System.Func<float, Vector3> normal)
    {
        // Bịt 2 đầu ray (mặt cắt chữ I: mỗi cao độ là một đoạn [-x, x]).
        foreach (float se in new[] { s0, s1 })
        {
            Vector3 nm = normal(se), bp = basePt(se);
            Vector3 tan = Vector3.Cross(nm, Vector3.up).normalized; // hướng dọc
            Vector3 outN = se == s0 ? -tan : tan;
            for (int i = 0; i + 1 < RailHalf.Length; i++)
            {
                Vector2 p0 = RailHalf[i], p1 = RailHalf[i + 1];
                if (p1.y - p0.y < 1e-6f) continue;
                Vector3 R0 = bp + nm * p0.x + Vector3.up * p0.y, R1 = bp + nm * p1.x + Vector3.up * p1.y;
                Vector3 L0 = bp - nm * p0.x + Vector3.up * p0.y, L1 = bp - nm * p1.x + Vector3.up * p1.y;
                int q = B.v.Count;
                B.v.Add(R0); B.v.Add(R1); B.v.Add(L1); B.v.Add(L0);
                for (int c = 0; c < 4; c++) { B.n.Add(outN); B.c.Add(CRail); }
                Vector3 fn = Vector3.Cross(R1 - R0, L1 - R0);
                if (Vector3.Dot(fn, outN) >= 0f) B.t.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3 });
                else B.t.AddRange(new[] { q, q + 2, q + 1, q, q + 3, q + 2 });
            }
        }

        var loop = new List<Vector2>(RailHalf);
        for (int i = RailHalf.Length - 2; i >= 1; i--) loop.Add(new Vector2(-RailHalf[i].x, RailHalf[i].y));
        int steps = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 6f));
        for (int i = 0; i < loop.Count; i++)
        {
            Vector2 pa = loop[i], pb = loop[(i + 1) % loop.Count], d = pb - pa;
            if (d.sqrMagnitude < 1e-10f) continue;
            for (int st = 0; st < steps; st++)
            {
                float sa = Mathf.Lerp(s0, s1, (float)st / steps), sb = Mathf.Lerp(s0, s1, (float)(st + 1) / steps);
                Vector3 na = normal(sa), nb = normal(sb);
                Vector3 A0 = basePt(sa) + na * pa.x + Vector3.up * pa.y, B0 = basePt(sa) + na * pb.x + Vector3.up * pb.y;
                Vector3 B1 = basePt(sb) + nb * pb.x + Vector3.up * pb.y, A1 = basePt(sb) + nb * pa.x + Vector3.up * pa.y;
                Vector3 out0 = (na * d.y - Vector3.up * d.x).normalized, out1 = (nb * d.y - Vector3.up * d.x).normalized;
                int q = B.v.Count;
                B.v.Add(A0); B.v.Add(B0); B.v.Add(B1); B.v.Add(A1);
                B.n.Add(out0); B.n.Add(out0); B.n.Add(out1); B.n.Add(out1);
                for (int c = 0; c < 4; c++) B.c.Add(CRail);
                Vector3 fn = Vector3.Cross(B0 - A0, B1 - A0);
                if (Vector3.Dot(fn, out0) >= 0f) B.t.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3 });
                else B.t.AddRange(new[] { q, q + 2, q + 1, q, q + 3, q + 2 });
            }
        }
    }

    // ------------------------------------------------------------------
    [MenuItem("UTT/Ray kiểu mới/1. Nâng cấp ray tuyến Yên Tử (khúc streaming)")]
    internal static void UpgradeStreaming()
    {
        if (!AssetDatabase.IsValidFolder(OldRes))
        {
            Tell("Ray kiểu mới", "Không thấy thư mục " + OldRes + ".\nCó thể đã nâng cấp rồi (dùng mục Khôi phục nếu muốn làm lại).");
            return;
        }
        var datas = FindData();
        if (datas.Count == 0) { Tell("Ray kiểu mới", "Không tìm thấy RailwayMicroChunkData."); return; }
        if (!Ask("Ray kiểu mới",
                "Thay lớp trên của toàn bộ khúc ray streaming tuyến Yên Tử bằng module SKL (giữ nền cũ).\n\n" +
                "Lưới cũ sẽ được chuyển sang " + OldResBackup + " (không còn nằm trong bản build); dữ liệu streaming được sao lưu.\n" +
                "Mất vài phút. Tiếp tục?", "Nâng cấp", "Hủy")) return;

        var report = new System.Text.StringBuilder();
        int ok = 0, skip = 0; long oldV = 0, newV = 0, detV = 0;
        try
        {
            var kit = BuildKit(report);
            var (kMain, kDet) = KitAssets(kit);
            foreach (var d in datas) { d.sklMain = kMain; d.sklDetail = kDet; }
            if (!AssetDatabase.IsValidFolder(NewRes)) AssetDatabase.CreateFolder(QuestFolder + "/Resources", NewResName);
            foreach (var data in datas)
            {
                string dp = AssetDatabase.GetAssetPath(data);
                string bp = dp.Replace(".asset", "_RayCu.asset");
                if (!File.Exists(bp)) AssetDatabase.CopyAsset(dp, bp);
            }
            foreach (var d in datas) d.hideFlags |= HideFlags.DontUnloadUnusedAsset; // giữ trong bộ nhớ khi dọn tài nguyên
            int total = 0; foreach (var d in datas) total += d.chunks.Length * 2;
            int done = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var data in datas)
                {
                    foreach (var c in data.chunks)
                        foreach (var t in new[] { c.right, c.left })
                        {
                            done++;
                            if (t == null || string.IsNullOrEmpty(t.meshResource) || !t.meshResource.StartsWith("YenTuQuestRails/")) continue;
                            string name = Path.GetFileName(t.meshResource);
                            if (EditorUtility.DisplayCancelableProgressBar("Ray kiểu mới", $"Khúc {name} ({done}/{total})", (float)done / total))
                                throw new System.OperationCanceledException();
                            var old = AssetDatabase.LoadAssetAtPath<Mesh>(OldRes + "/" + name + ".asset");
                            if (old == null) { skip++; report.AppendLine($"  – {name}: thiếu lưới"); continue; }
                            if (Upgrade(old, kit, out var main, out var mods, out string why))
                            {
                                oldV += old.vertexCount; newV += main.vertexCount; detV += mods.Length / 5;
                                WriteMesh(main, NewRes + "/" + name + ".asset");
                                t.meshResource = NewResName + "/" + name;
                                t.detailResource = null;
                                t.modules = mods;
                                ok++;
                            }
                            else
                            {
                                // Giữ lưới cũ (chép sang thư mục mới để vẫn nằm trong Resources sau khi dời thư mục cũ).
                                AssetDatabase.CopyAsset(OldRes + "/" + name + ".asset", NewRes + "/" + name + ".asset");
                                t.meshResource = NewResName + "/" + name;
                                t.detailResource = null;
                                t.modules = null;
                                skip++; report.AppendLine($"  – {name}: giữ nguyên ({why})");
                            }
                            Resources.UnloadAsset(old);
                            if (done % 24 == 0) EditorUtility.UnloadUnusedAssetsImmediate();
                        }
                    EditorUtility.SetDirty(data);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            foreach (var d in datas) d.hideFlags &= ~HideFlags.DontUnloadUnusedAsset;
            AssetDatabase.SaveAssets();
            string err = AssetDatabase.MoveAsset(OldRes, OldResBackup);
            if (!string.IsNullOrEmpty(err)) report.AppendLine("  ! Không dời được thư mục lưới cũ: " + err);
            AssetDatabase.Refresh();
            EditorUtility.ClearProgressBar();
            string msg = $"Đã nâng cấp {ok} khúc ray, giữ nguyên {skip}.\n" +
                         $"Đỉnh: cũ {oldV:N0} → mới {newV:N0} (nền + ray) + {detV:N0} module SKL vẽ chung một lưới (instancing).\n" + report;
            Debug.Log("[RayKieuMoi] " + msg);
            Tell("Ray kiểu mới", msg.Length > 1800 ? msg.Substring(0, 1800) + "…\n(xem Console)" : msg);
        }
        catch (System.OperationCanceledException)
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            if (Silent) throw;
            Tell("Ray kiểu mới", "Đã dừng giữa chừng. Dùng mục Khôi phục để trả về trạng thái cũ.");
        }
        catch (System.Exception ex)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogException(ex);
            if (Silent) throw;
            Tell("Ray kiểu mới", "Lỗi: " + ex.Message + "\nDùng mục Khôi phục nếu cần.");
        }
    }

    [MenuItem("UTT/Ray kiểu mới/Khôi phục ray tuyến Yên Tử cũ")]
    internal static void RestoreStreaming()
    {
        if (!Ask("Ray kiểu mới", "Trả các khúc ray streaming tuyến Yên Tử về lưới cũ?", "Khôi phục", "Hủy")) return;
        if (!AssetDatabase.IsValidFolder(OldRes) && AssetDatabase.IsValidFolder(OldResBackup))
        {
            string err = AssetDatabase.MoveAsset(OldResBackup, OldRes);
            if (!string.IsNullOrEmpty(err)) { Tell("Ray kiểu mới", "Không dời lại được: " + err); return; }
        }
        foreach (var g in AssetDatabase.FindAssets("t:RailwayMicroChunkData"))
        {
            string dp = AssetDatabase.GUIDToAssetPath(g);
            if (dp.EndsWith("_RayCu.asset")) continue;
            var data = AssetDatabase.LoadAssetAtPath<RailwayMicroChunkData>(dp);
            string bp = dp.Replace(".asset", "_RayCu.asset");
            if (data == null || !File.Exists(bp)) continue;
            var backup = AssetDatabase.LoadAssetAtPath<RailwayMicroChunkData>(bp);
            data.chunks = backup.chunks; data.length = backup.length; data.originalStart = backup.originalStart; data.originalEnd = backup.originalEnd;
            // sao chép sâu để 2 asset không dùng chung đối tượng
            data.chunks = JsonUtility.FromJson<Wrap>(JsonUtility.ToJson(new Wrap { c = backup.chunks })).c;
            EditorUtility.SetDirty(data);
        }
        if (AssetDatabase.IsValidFolder(NewRes)) AssetDatabase.MoveAsset(NewRes, QuestFolder + "/_RayMoi_" + NewResName);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Tell("Ray kiểu mới", "Đã khôi phục ray cũ cho tuyến Yên Tử.");
    }

    [System.Serializable] sealed class Wrap { public RailwayMicroChunkData.Chunk[] c; }

    static List<RailwayMicroChunkData> FindData()
    {
        var list = new List<RailwayMicroChunkData>();
        foreach (var g in AssetDatabase.FindAssets("t:RailwayMicroChunkData"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.EndsWith("_RayCu.asset")) continue;
            var d = AssetDatabase.LoadAssetAtPath<RailwayMicroChunkData>(p);
            if (d == null || d.chunks == null) continue;
            bool uses = false;
            foreach (var c in d.chunks)
                if ((c.right != null && c.right.meshResource != null && c.right.meshResource.StartsWith("YenTuQuestRails/")) ||
                    (c.left != null && c.left.meshResource != null && c.left.meshResource.StartsWith("YenTuQuestRails/"))) { uses = true; break; }
            if (uses) list.Add(d);
        }
        return list;
    }

    /// <summary>Lưới module dùng chung (phần chính + chi tiết), giữ GUID nếu đã có.</summary>
    static (Mesh main, Mesh det) KitAssets(Kit kit)
    {
        Mesh Make(List<KPart> parts, string name)
        {
            var B = new Builder();
            foreach (var part in parts) Emit(B, part, Vector3.zero, Quaternion.identity, 1f);
            var m = B.ToMesh(name); m.RecalculateBounds(); return m;
        }
        Mesh Save(Mesh m, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(m, path); return m; }
            EditorUtility.CopySerialized(m, existing); existing.name = m.name; EditorUtility.SetDirty(existing); return existing;
        }
        var main = Save(Make(kit.main, "SklKit_Main"), QuestFolder + "/SklKit_Main.asset");
        var det = Save(Make(kit.detail, "SklKit_ChiTiet"), QuestFolder + "/SklKit_ChiTiet.asset");
        AssetDatabase.SaveAssets();
        return (main, det);
    }

    static void WriteMesh(Mesh mesh, string path)
    {
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
    }

    // ------------------------------------------------------------------
    [MenuItem("UTT/Ray kiểu mới/2. Nâng cấp ray trong scene Vòng đời + Yên Tử")]
    internal static void UpgradeScenes()
    {
        if (Silent) EditorSceneManager.SaveOpenScenes(); else if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!Ask("Ray kiểu mới",
                "Thay lớp trên của các lưới ray trong scene:\n• " + string.Join("\n• ", Scenes) +
                "\n\nScene gốc được sao lưu vào thư mục Backups của dự án. Tiếp tục?", "Nâng cấp", "Hủy")) return;
        var report = new System.Text.StringBuilder();
        string backupDir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Backups", "RayCu_" + System.DateTime.Now.ToString("yyyyMMdd_HHmm"));
        try
        {
            var kit = BuildKit(report);
            Directory.CreateDirectory(backupDir);
            if (!AssetDatabase.IsValidFolder(SceneOut)) AssetDatabase.CreateFolder("Assets/ProjectLopHoc/Generated", "RailUpgrade");
            var cache = new Dictionary<Mesh, (Mesh main, float[] mods)>();
            var kitMeshes = KitAssets(kit);
            foreach (string path in Scenes)
            {
                if (!File.Exists(path)) { report.AppendLine("  – thiếu " + path); continue; }
                File.Copy(path, Path.Combine(backupDir, Path.GetFileName(path)), true);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = UpgradeScene(scene, kit, kitMeshes, cache, report);
                if (n > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
                report.AppendLine($"• {Path.GetFileNameWithoutExtension(path)}: nâng cấp {n} đối tượng ray.");
            }
            AssetDatabase.SaveAssets();
            EditorUtility.ClearProgressBar();
            string msg = report + $"\nSao lưu scene gốc: {backupDir}\nNếu đã có scene Thực hành bảo trì, hãy dựng lại scene đó để dùng ray mới.";
            Debug.Log("[RayKieuMoi] " + msg);
            Tell("Ray kiểu mới", msg.Length > 1800 ? msg.Substring(0, 1800) + "…\n(xem Console)" : msg);
        }
        catch (System.Exception ex)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogException(ex);
            if (Silent) throw;
            Tell("Ray kiểu mới", "Lỗi: " + ex.Message + "\nScene gốc đã sao lưu ở " + backupDir);
        }
    }

    static int UpgradeScene(Scene scene, Kit kit, (Mesh main, Mesh det) kitMeshes, Dictionary<Mesh, (Mesh main, float[] mods)> cache, System.Text.StringBuilder report)
    {
        var renderers = new List<MeshRenderer>();
        foreach (var root in scene.GetRootGameObjects()) renderers.AddRange(root.GetComponentsInChildren<MeshRenderer>(true));
        return UpgradeRenderers(renderers, scene.name, kit, kitMeshes, cache, report);
    }

    const string ZonePrefabDir = "Assets/ExternalBIM/ZoneBased/Resources/RouteBimZones";

    /// <summary>Ray trong các khu vực tải động của scene Vòng đời (Resources/RouteBimZones/Zone_xxx): thay lưới cũ (xám)
    /// bằng ray kiểu mới đã tô màu (thân gỉ, mặt lăn sáng) + module SKL chi tiết, giống ray trong scene.</summary>
    [MenuItem("UTT/Ray kiểu mới/4. Nâng cấp ray trong các khu vực BIM (RouteBimZones)")]
    internal static void UpgradeZonePrefabs()
    {
        if (!Ask("Ray kiểu mới", "Nâng cấp ray trong các prefab khu vực " + ZonePrefabDir + "?\nBản gốc được sao lưu vào thư mục Backups.", "Nâng cấp", "Hủy")) return;
        var report = new System.Text.StringBuilder();
        string backupDir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Backups", "RayCu_Zones_" + System.DateTime.Now.ToString("yyyyMMdd_HHmm"));
        try
        {
            var kit = BuildKit(report);
            var kitMeshes = KitAssets(kit);
            var cache = new Dictionary<Mesh, (Mesh main, float[] mods)>();
            Directory.CreateDirectory(backupDir);
            if (!AssetDatabase.IsValidFolder(SceneOut)) AssetDatabase.CreateFolder("Assets/ProjectLopHoc/Generated", "RailUpgrade");
            int total = 0;
            foreach (string path in Directory.GetFiles(ZonePrefabDir, "*.prefab"))
            {
                string p = path.Replace('\\', '/');
                File.Copy(p, Path.Combine(backupDir, Path.GetFileName(p)), true);
                var root = PrefabUtility.LoadPrefabContents(p);
                try
                {
                    var rs = new List<MeshRenderer>(root.GetComponentsInChildren<MeshRenderer>(true));
                    int n = UpgradeRenderers(rs, "RouteBimZones", kit, kitMeshes, cache, report);
                    if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, p);
                    report.AppendLine($"• {Path.GetFileNameWithoutExtension(p)}: nâng cấp {n} đối tượng ray.");
                    total += n;
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            EditorUtility.ClearProgressBar();
            Tell("Ray kiểu mới", report + $"\nTổng: {total}. Sao lưu: {backupDir}");
        }
        catch (System.Exception ex)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogException(ex);
            if (Silent) throw;
            Tell("Ray kiểu mới", "Lỗi: " + ex.Message + "\nBản gốc đã sao lưu ở " + backupDir);
        }
    }

    static int UpgradeRenderers(List<MeshRenderer> renderers, string outName, Kit kit, (Mesh main, Mesh det) kitMeshes, Dictionary<Mesh, (Mesh main, float[] mods)> cache, System.Text.StringBuilder report)
    {
        string outDir = SceneOut + "/" + outName;
        int n = 0, i = 0, fails = 0;
        foreach (var r in renderers)
        {
            i++;
            var mats = r.sharedMaterials;
            if (mats.Length != 1 || mats[0] == null || mats[0].shader == null || mats[0].shader.name != ShaderName) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || r.GetComponent<RailSklModules>() != null) continue;
            var old = mf.sharedMesh;
            EditorUtility.DisplayProgressBar("Ray kiểu mới", $"{outName}: {r.name}", (float)i / renderers.Count);
            if (!cache.TryGetValue(old, out var res))
            {
                if (!Upgrade(old, kit, out var main, out var mods, out string why))
                {
                    cache[old] = (null, null);
                    if (why != "không có ray" && fails++ < 8) report.AppendLine($"  – {r.name}: bỏ qua ({why})");
                    continue;
                }
                if (!AssetDatabase.IsValidFolder(outDir)) AssetDatabase.CreateFolder(SceneOut, outName);
                string safe = string.Join("_", old.name.Split(Path.GetInvalidFileNameChars()));
                string mp = $"{outDir}/{safe}_SKL.asset";
                WriteMesh(main, mp);
                res = (main, mods); cache[old] = res;
            }
            if (res.main == null) continue;

            mf.sharedMesh = res.main;
            foreach (var mc in r.GetComponents<MeshCollider>()) if (mc.sharedMesh == old) mc.sharedMesh = res.main;
            var sk = r.gameObject.AddComponent<RailSklModules>();
            sk.main = kitMeshes.main; sk.detail = kitMeshes.det; sk.material = mats[0]; sk.modules = res.mods;
            if (!mats[0].enableInstancing) { mats[0].enableInstancing = true; EditorUtility.SetDirty(mats[0]); }
            n++;
        }
        return n;
    }
}
