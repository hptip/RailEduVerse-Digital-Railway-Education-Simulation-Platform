using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Dựng scene "ThucHanhBaoTri" (Thực hành bảo trì đường ray) từ đoạn tuyến Zone 021 của scene Quản lý vòng đời.
/// Menu: UTT ▸ Thực hành bảo trì ▸ Dựng scene ThucHanhBaoTri
///
///  1. Sao chép QuanLyVongDoiTaiSan.unity (địa hình, nhà dân, cột điện, ánh sáng), bỏ giao diện / hệ thống BIM.
///  2. Thay khoảng 80 m đường phải quanh module BIM M001 bằng đường chi tiết ghép từ module SKL tách rời
///     (MB-EBS ... SklTrack.fbx): giảm đỉnh tự động, gộp phần tĩnh, giữ riêng kẹp / bu lông / đệm ray để gây lỗi.
///  3. Dựng 2 thanh ray 49E1, vật liệu PBR (bê tông, thép gỉ, mặt lăn sáng, cao su…), hàng rào công trường,
///     sàn đi lại, tường giới hạn, điểm sinh nhân vật (lấy bộ sinh của Showroom) và RailPracticeManager.
///  4. Lưu scene, thêm vào cuối Build Settings (không đổi số thứ tự các scene cũ).
/// Chạy lại lệnh này bất cứ lúc nào để dựng lại từ đầu; scene vòng đời gốc không bị sửa.
/// </summary>
public static class RailPracticeSceneBuilder
{
    const string SrcScene = "Assets/ProjectLopHoc/Scenes/QuanLyVongDoiTaiSan.unity";
    const string DstScene = "Assets/ProjectLopHoc/Scenes/ThucHanhBaoTri.unity";
    const string SpawnScene = "Assets/ProjectLopHoc/Scenes/Showroom.unity";
    internal const string ModuleFbx = "Assets/ChiTietSaBan/ChiTiet/MB-EBS-DRW-003_00EBSLR49E1-MS140SklTrack-3DView_Renamed.fbx";
    const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/Roboto Vietnamese SDF.asset";
    const string OutDir = "Assets/ProjectLopHoc/Generated/RailPractice";

    const float HalfWindow = 40f;     // lấy các đoạn BIM có tâm cách M001 không quá 40 m
    internal const float RailH = 0.149f;       // chiều cao ray 49E1
    const float ZoneHalfWidth = 9f;   // nửa bề rộng khu vực thi công (từ tim đường phải)

    // ------------------------------------------------------------------
    internal static bool Silent;
    internal static string LastReport = "";

    [MenuItem("UTT/Thực hành bảo trì/Dựng scene ThucHanhBaoTri")]
    public static void Build()
    {
        if (Silent) EditorSceneManager.SaveOpenScenes();
        else if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(DstScene) && !Silent &&
            !EditorUtility.DisplayDialog("Thực hành bảo trì", "Scene ThucHanhBaoTri đã có. Dựng lại từ đầu (mọi chỉnh sửa tay trong scene sẽ mất)?", "Dựng lại", "Hủy"))
            return;

        try
        {
            EditorUtility.DisplayProgressBar("Thực hành bảo trì", "Sao chép scene vòng đời…", 0.05f);
            EnsureFolder(OutDir);
            EnsureFolder(OutDir + "/Textures");
            if (File.Exists(DstScene)) AssetDatabase.DeleteAsset(DstScene);
            if (!AssetDatabase.CopyAsset(SrcScene, DstScene)) throw new System.Exception("Không sao chép được " + SrcScene);
            var scene = EditorSceneManager.OpenScene(DstScene, OpenSceneMode.Single);

            var report = new System.Text.StringBuilder();
            BuildInScene(scene, report);
            RailPracticeSceneTrim.Apply(scene, report); // bỏ ray ngoài rào, thay cột + dây điện mới

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings(DstScene);
            AssetDatabase.SaveAssets();
            EditorUtility.ClearProgressBar();
            Debug.Log("[RailPractice] Đã dựng scene ThucHanhBaoTri.\n" + report);
            LastReport = report.ToString();
            if (!Silent) EditorUtility.DisplayDialog("Thực hành bảo trì", "Đã dựng xong scene ThucHanhBaoTri.\n\n" + report +
                "\nBấm Play để thử, rồi build bản Web như mọi khi.", "OK");
        }
        catch (System.Exception ex)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogException(ex);
            if (Silent) throw;
            EditorUtility.DisplayDialog("Thực hành bảo trì", "Lỗi khi dựng scene:\n" + ex.Message + "\n\nXem chi tiết trong Console.", "OK");
        }
    }

    // ------------------------------------------------------------------
    static void BuildInScene(Scene scene, System.Text.StringBuilder report)
    {
        // 1. Bỏ giao diện, hệ thống BIM và camera quỹ đạo của scene vòng đời.
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "RailwayLifecycleDashboard" || root.name == "RailwayLifecycleSystem" || root.name == "SelectionOutlinePool")
                Object.DestroyImmediate(root);
        }
        var mainCam = FindRoot(scene, "Main Camera");
        if (mainCam != null)
        {
            foreach (var c in mainCam.GetComponents<MonoBehaviour>())
                if (c != null && c.GetType().Name == "RailwayBimCamera") Object.DestroyImmediate(c);
        }

        var zone = FindRoot(scene, "Zone_021_Editable") ?? throw new System.Exception("Không thấy Zone_021_Editable trong scene vòng đời.");
        var m001 = zone.transform.Find("DetailedModule_Right_Z021_M001") ?? throw new System.Exception("Không thấy DetailedModule_Right_Z021_M001.");
        var trackRight = zone.transform.Find("Track_Right");
        var overview = FindRoot(scene, "BimSegmentOverview") ?? throw new System.Exception("Không thấy BimSegmentOverview.");

        // 2. Hướng tuyến: từ khúc ray đầu tới khúc ray cuối của Track_Right.
        Vector3 f = Vector3.forward;
        if (trackRight != null && trackRight.childCount >= 2)
        {
            f = trackRight.GetChild(trackRight.childCount - 1).position - trackRight.GetChild(0).position;
            f.y = 0f;
        }
        if (f.sqrMagnitude < 1e-4f) f = m001.rotation * Vector3.forward;
        f.y = 0f; f.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, f).normalized;
        Vector3 o0 = m001.position;

        // 3. Các đoạn BIM đường phải nằm trong cửa sổ thực hành → ẩn, đo tim đường và cao độ đỉnh ray.
        var hideR = new List<GameObject>();
        var keepL = new List<MeshFilter>();
        foreach (Transform t in overview.transform)
        {
            var mf = t.GetComponent<MeshFilter>();
            var mr = t.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) continue;
            float s = Vector3.Dot(mr.bounds.center - o0, f);
            if (Mathf.Abs(s) > HalfWindow) continue;
            if (t.name.Contains("-TR-")) hideR.Add(t.gameObject);
            else if (t.name.Contains("-TL-")) keepL.Add(mf);
        }
        if (hideR.Count == 0) throw new System.Exception("Không tìm thấy đoạn BIM đường phải (Z021-TR-…) quanh M001.");

        Measure(hideR.ConvertAll(g => g.GetComponent<MeshFilter>()), o0, f, right,
            out float sMin, out float sMax, out float latR, out float yTopR);
        float latL = latR + 6.2f, yTopL = yTopR;
        if (keepL.Count > 0) Measure(keepL, o0, f, right, out _, out _, out latL, out yTopL);
        var railHeads = RailHeadPoints(hideR.ConvertAll(g => g.GetComponent<MeshFilter>()), o0, f, right, yTopR);
        var railHeadsL = keepL.Count > 0 ? RailHeadPoints(keepL, o0, f, right, yTopL) : new List<Vector2>();
        foreach (var g in hideR) g.SetActive(false);
        foreach (var mf in keepL) mf.gameObject.SetActive(false); // đường trái cũng được thay bằng đường thực hành
        m001.gameObject.SetActive(false);

        float padTopY = yTopR - RailH;
        float window = sMax - sMin;
        float latLeftRel = latL - latR;            // độ lệch tim đường trái so với đường phải
        float outerSide = latLeftRel > 0f ? -1f : 1f; // phía ngoài (xa đường đang khai thác)
        report.AppendLine($"• Cửa sổ thực hành: {window:0.0} m (ẩn {hideR.Count} đoạn BIM đường phải, {keepL.Count} đoạn đường trái), đường trái cách {Mathf.Abs(latLeftRel):0.00} m.");

        // 4. Vật liệu.
        EditorUtility.DisplayProgressBar("Thực hành bảo trì", "Tạo vật liệu…", 0.2f);
        var mats = CreateMaterials();

        // 5. Đo module SKL mẫu.
        EditorUtility.DisplayProgressBar("Thực hành bảo trì", "Đo và giảm đỉnh module SKL…", 0.35f);
        if (AssetImporter.GetAtPath(ModuleFbx) is ModelImporter mi && !mi.isReadable)
        {
            mi.isReadable = true; // chỉ để công cụ đọc lưới; module gốc không dùng trong scene nào
            mi.SaveAndReimport();
        }
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModuleFbx) ?? throw new System.Exception("Không thấy " + ModuleFbx);
        var tpl = (GameObject)PrefabUtility.InstantiatePrefab(fbx, scene);
        tpl.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var info = AnalyseTemplate(tpl, report);
            BuildTrack(scene, tpl, info, mats, o0, padTopY, sMin, latR, railHeads, railHeadsL, f, right, window, latLeftRel, yTopL - RailH, outerSide, report);
        }
        finally
        {
            Object.DestroyImmediate(tpl);
        }
    }

    // ------------------------------------------------------------------
    internal sealed class TemplateInfo
    {
        public Vector3 along, lateral, trackCenter; // trackCenter: giữa 2 hàng đệm ray, cao độ mặt đệm
        public float moduleLength, slabWidth, slabTopRel, scale = 1f;
        public float railOffsetA, railOffsetB;       // độ lệch ngang tim 2 hàng đệm ray
        public readonly List<MeshRenderer> statics = new List<MeshRenderer>();
        public readonly List<MeshRenderer> clips = new List<MeshRenderer>();
        public readonly List<MeshRenderer> bolts = new List<MeshRenderer>();
        public readonly List<MeshRenderer> pads = new List<MeshRenderer>();
    }

    internal static readonly Regex SleeperName = new Regex(@"^ThanhNgangBetongDucSan_\d+$");

    internal static TemplateInfo AnalyseTemplate(GameObject tpl, System.Text.StringBuilder report)
    {
        var info = new TemplateInfo();
        MeshRenderer slab = null;
        var sleepers = new List<MeshRenderer>();

        void Classify()
        {
            info.statics.Clear(); info.clips.Clear(); info.bolts.Clear(); info.pads.Clear(); sleepers.Clear(); slab = null;
            foreach (var r in tpl.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                string n = r.gameObject.name;
                if (n.Contains("_ChotNhua_")) continue; // chốt nhựa nằm trong thanh ngang, không nhìn thấy
                if (n.Contains("_KepSKL_")) info.clips.Add(r);
                else if (n.Contains("_BuLongVit_")) info.bolts.Add(r);
                else if (n.Contains("_DemRay_")) info.pads.Add(r);
                else
                {
                    info.statics.Add(r);
                    if (n.StartsWith("TamNenBetong")) slab = r;
                    if (SleeperName.IsMatch(n)) sleepers.Add(r);
                }
            }
        }

        Classify();
        if (slab == null || sleepers.Count < 2 || info.pads.Count < 2 || info.clips.Count == 0)
            throw new System.Exception($"Module SKL không đủ chi tiết (tấm nền {(slab != null ? 1 : 0)}, thanh ngang {sleepers.Count}, đệm {info.pads.Count}, kẹp {info.clips.Count}).");

        // Hướng dọc tuyến = hướng nối các thanh ngang.
        sleepers.Sort((a, b) => (a.bounds.center.x + a.bounds.center.z).CompareTo(b.bounds.center.x + b.bounds.center.z));
        Vector3 along = Vector3.zero;
        float best = 0f;
        foreach (var a in sleepers)
            foreach (var b in sleepers)
            {
                Vector3 d = b.bounds.center - a.bounds.center; d.y = 0f;
                if (d.sqrMagnitude > best) { best = d.sqrMagnitude; along = d; }
            }
        along.Normalize();
        Vector3 lateral = Vector3.Cross(Vector3.up, along).normalized;

        // Kiểm tra tỉ lệ: thanh ngang bê tông dài khoảng 2–2,6 m.
        float sleeperLen = Extent(sleepers[0].bounds, lateral);
        if (sleeperLen < 1.2f || sleeperLen > 3.5f)
        {
            info.scale = 2.3f / Mathf.Max(0.001f, sleeperLen);
            tpl.transform.localScale = Vector3.one * info.scale;
            report.AppendLine($"• Module SKL sai tỉ lệ (thanh ngang dài {sleeperLen:0.00}); đã nhân {info.scale:0.###}.");
            Classify();
        }

        info.along = along;
        info.lateral = lateral;
        info.moduleLength = Extent(slab.bounds, along);
        info.slabWidth = Extent(slab.bounds, lateral);

        Vector3 c = Vector3.zero; float padTop = float.MinValue;
        foreach (var p in info.pads) { c += p.bounds.center; padTop = Mathf.Max(padTop, p.bounds.max.y); }
        c /= info.pads.Count; c.y = padTop;
        info.trackCenter = c;
        info.slabTopRel = slab.bounds.max.y - padTop;

        float sumA = 0f, sumB = 0f; int nA = 0, nB = 0;
        foreach (var p in info.pads)
        {
            float o = Vector3.Dot(p.bounds.center - c, lateral);
            if (o < 0f) { sumA += o; nA++; } else { sumB += o; nB++; }
        }
        info.railOffsetA = nA > 0 ? sumA / nA : -0.75f;
        info.railOffsetB = nB > 0 ? sumB / nB : 0.75f;

        report.AppendLine($"• Module SKL: dài {info.moduleLength:0.00} m, tấm nền rộng {info.slabWidth:0.00} m, tim 2 ray cách nhau {info.railOffsetB - info.railOffsetA:0.000} m.");
        if (info.moduleLength < 1f || info.moduleLength > 8f)
            throw new System.Exception($"Chiều dài module SKL đo được không hợp lý ({info.moduleLength:0.00} m).");
        return info;
    }

    static float Extent(Bounds b, Vector3 dir) => Mathf.Abs(dir.x) * b.size.x + Mathf.Abs(dir.y) * b.size.y + Mathf.Abs(dir.z) * b.size.z;

    static void Measure(List<MeshFilter> filters, Vector3 o0, Vector3 f, Vector3 right,
        out float sMin, out float sMax, out float latMid, out float yTop)
    {
        sMin = float.MaxValue; sMax = float.MinValue; yTop = float.MinValue;
        float lMin = float.MaxValue, lMax = float.MinValue;
        foreach (var mf in filters)
        {
            var mesh = mf.sharedMesh;
            Vector3[] v;
            try { v = mesh.vertices; } catch { v = null; }
            var tr = mf.transform;
            if (v == null || v.Length == 0)
            {
                // Không đọc được đỉnh: dùng khung bao.
                var b = mf.GetComponent<Renderer>().bounds;
                v = new[] { b.min, b.max, new Vector3(b.min.x, b.max.y, b.max.z), new Vector3(b.max.x, b.min.y, b.min.z) };
                tr = null;
            }
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = tr != null ? tr.TransformPoint(v[i]) : v[i];
                float s = Vector3.Dot(w - o0, f), l = Vector3.Dot(w - o0, right);
                if (s < sMin) sMin = s; if (s > sMax) sMax = s;
                if (l < lMin) lMin = l; if (l > lMax) lMax = l;
                if (w.y > yTop) yTop = w.y;
            }
        }
        latMid = (lMin + lMax) * 0.5f;
    }

    /// <summary>Điểm đỉnh ray (s, độ lệch ngang) của các đoạn BIM, để khớp tim đường cong.</summary>
    static List<Vector2> RailHeadPoints(List<MeshFilter> filters, Vector3 o0, Vector3 f, Vector3 right, float yTop)
    {
        var pts = new List<Vector2>();
        foreach (var mf in filters)
        {
            Vector3[] v;
            try { v = mf.sharedMesh.vertices; } catch { continue; }
            if (v == null) continue;
            var tr = mf.transform;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = tr.TransformPoint(v[i]);
                if (w.y < yTop - 0.004f) continue;
                pts.Add(new Vector2(Vector3.Dot(w - o0, f), Vector3.Dot(w - o0, right)));
            }
        }
        return pts;
    }

    /// <summary>Khớp đa thức bậc 3 cho tim đường (trung bình 2 ray); s tính từ sStart.</summary>
    static float[] FitCenterline(List<Vector2> heads, float sStart, float latFallback, System.Text.StringBuilder report)
    {
        if (heads == null || heads.Count < 40)
        {
            report.AppendLine("• Không đọc được đỉnh ray các đoạn BIM: đặt đường thẳng.");
            return new[] { latFallback, 0f, 0f, 0f };
        }
        var local = new List<Vector2>(heads.Count);
        foreach (var h in heads) local.Add(new Vector2(h.x - sStart, h.y));
        // Bước 1: đường gần đúng qua toàn bộ điểm (2 ray đối xứng) → tách 2 ray.
        var c0 = LeastSquares(local, 1);
        var a = new List<Vector2>(); var b = new List<Vector2>();
        foreach (var p in local) (p.y < Poly(c0, p.x) ? a : b).Add(p);
        if (a.Count < 10 || b.Count < 10) return new[] { c0[0], c0.Length > 1 ? c0[1] : 0f, 0f, 0f };
        var pa = LeastSquares(a, 3); var pb = LeastSquares(b, 3);
        var c = new float[4];
        for (int i = 0; i < 4; i++) c[i] = 0.5f * (pa[i] + pb[i]);
        float gauge = Poly(pb, 0f) - Poly(pa, 0f);
        report.AppendLine($"• Tim đường bám theo đường cong của tuyến (khổ đo được {gauge:0.000} m giữa tim 2 đầu ray).");
        return c;
    }

    static float[] LeastSquares(List<Vector2> pts, int degree)
    {
        int m = degree + 1;
        var ata = new double[m, m]; var atb = new double[m];
        double scale = 100.0; // chuẩn hóa s để ma trận ổn định
        foreach (var p in pts)
        {
            double x = p.x / scale, xi = 1.0;
            var pw = new double[m];
            for (int i = 0; i < m; i++) { pw[i] = xi; xi *= x; }
            for (int i = 0; i < m; i++)
            {
                atb[i] += pw[i] * p.y;
                for (int j = 0; j < m; j++) ata[i, j] += pw[i] * pw[j];
            }
        }
        // Khử Gauss
        for (int col = 0; col < m; col++)
        {
            int piv = col;
            for (int r = col + 1; r < m; r++) if (System.Math.Abs(ata[r, col]) > System.Math.Abs(ata[piv, col])) piv = r;
            for (int j = 0; j < m; j++) { var t = ata[col, j]; ata[col, j] = ata[piv, j]; ata[piv, j] = t; }
            { var t = atb[col]; atb[col] = atb[piv]; atb[piv] = t; }
            double d = ata[col, col];
            if (System.Math.Abs(d) < 1e-12) continue;
            for (int r = 0; r < m; r++)
            {
                if (r == col) continue;
                double k = ata[r, col] / d;
                for (int j = 0; j < m; j++) ata[r, j] -= k * ata[col, j];
                atb[r] -= k * atb[col];
            }
        }
        var res = new float[4];
        double sc = 1.0;
        for (int i = 0; i < m; i++)
        {
            double coef = System.Math.Abs(ata[i, i]) < 1e-12 ? 0.0 : atb[i] / ata[i, i];
            res[i] = (float)(coef / sc);
            sc *= scale;
        }
        return res;
    }

    static float Poly(float[] c, float s) => c[0] + s * (c[1] + s * (c[2] + s * c[3]));
    static float PolyD(float[] c, float s) => c[1] + s * (2f * c[2] + s * 3f * c[3]);

    // ------------------------------------------------------------------
    sealed class Mats
    {
        public Material concrete, slab, rubber, plastic, steel, galv, clip, railRust, railHead,
            gravel, cone, stripe, board, post, marker, crack, spall, wood, white, hoard, hoardTrim;
    }

    static void BuildTrack(Scene scene, GameObject tpl, TemplateInfo info, Mats mats,
        Vector3 o0, float padTopY, float sMin, float latR, List<Vector2> railHeads, List<Vector2> railHeadsL, Vector3 f, Vector3 right,
        float window, float latLeftRel, float leftPadTop, float outerSide,
        System.Text.StringBuilder report)
    {
        Quaternion toTrack = Quaternion.Inverse(Quaternion.LookRotation(info.along, Vector3.up));
        float L = info.moduleLength;
        int count = Mathf.Max(4, Mathf.FloorToInt(window / L));
        float lead = Mathf.Max(0f, (window - count * L) * 0.5f);
        float sStart = sMin + lead;
        Vector3 origin = o0 + f * sStart; origin.y = padTopY; // điểm gốc trên đường chuẩn thẳng (độ lệch ngang 0)
        float length = count * L;

        // Tim đường thật (cong nhẹ): đa thức bậc 3 của độ lệch ngang theo lý trình, khớp từ đỉnh ray các đoạn BIM.
        float[] poly = FitCenterline(railHeads, sStart, latR, report);
        Vector3 right0 = right;
        Vector3 Center(float s) { var p = origin + f * s + right0 * Poly(poly, s); p.y = padTopY; return p; }
        Vector3 Tangent(float s) => (f + right0 * PolyD(poly, s)).normalized;
        Vector3 Normal(float s) => Vector3.Cross(Vector3.up, Tangent(s)).normalized;

        // Đường trái (cũng là đường thực hành): khớp riêng từ đỉnh ray các đoạn BIM đường trái.
        float[] polyL;
        if (railHeadsL != null && railHeadsL.Count > 40) polyL = FitCenterline(railHeadsL, sStart, latR + latLeftRel, report);
        else { polyL = (float[])poly.Clone(); polyL[0] += latLeftRel; }
        float trackOff = 0f;
        for (int q = 0; q <= 10; q++) { float ss = length * q / 10f; trackOff += Poly(polyL, ss) - Poly(poly, ss); }
        trackOff /= 11f;
        Vector3 CenterL(float s) { var p = origin + f * s + right0 * Poly(polyL, s); p.y = leftPadTop; return p; }
        Vector3 TangentL(float s) => (f + right0 * PolyD(polyL, s)).normalized;
        Vector3 NormalL(float s) => Vector3.Cross(Vector3.up, TangentL(s)).normalized;
        // Khu vực thi công bao cả 2 đường, cân đều 2 phía.
        float zoneC = trackOff * 0.5f, zoneH = Mathf.Abs(trackOff) * 0.5f + 4.6f;
        Vector3 ZoneCenter(float s) => Center(s) + Normal(s) * zoneC;

        // --- Lưới tĩnh dùng chung cho mọi module (giảm đỉnh + gộp theo vật liệu) ---
        EditorUtility.DisplayProgressBar("Thực hành bảo trì", "Gộp phần tĩnh của module…", 0.5f);
        // Gần: lưới gốc đầy đủ (đẹp, không vỡ hình). Xa: bản giảm đỉnh (LOD1) để nhẹ khi nhìn cả đoạn.
        var simplified = new Dictionary<Mesh, Mesh>();
        var groups = new Dictionary<Material, MeshBuffer>();
        var groupsFar = new Dictionary<Material, MeshBuffer>();
        var fine = new Dictionary<Mesh, Mesh>();
        int srcVerts = 0;
        foreach (var r in info.statics)
        {
            var src = r.GetComponent<MeshFilter>().sharedMesh;
            srcVerts += src.vertexCount;
            var mat = StaticMaterial(r.gameObject.name, mats);
            if (!groups.TryGetValue(mat, out var buf)) groups[mat] = buf = new MeshBuffer();
            if (!groupsFar.TryGetValue(mat, out var bufFar)) groupsFar[mat] = bufFar = new MeshBuffer();
            buf.Append(SimplifyFine(src, fine), r.transform.localToWorldMatrix);
            bufFar.Append(Simplify(src, simplified), r.transform.localToWorldMatrix);
        }
        var staticMats = new List<Material>(groups.Keys);
        var staticMesh = MeshBuffer.Build("RailPractice_ModuleStatic", staticMats.ConvertAll(m => groups[m]));
        SaveMesh(staticMesh, "ModuleStatic");
        var staticFar = MeshBuffer.Build("RailPractice_ModuleStatic_Xa", staticMats.ConvertAll(m => groupsFar[m]));
        SaveMesh(staticFar, "ModuleStatic_Xa");

        // --- Lưới các chi tiết gây lỗi (dùng chung, theo biến thể tỉ lệ / đối xứng) ---
        var partCache = new Dictionary<string, Mesh>();
        Mesh PartMesh(MeshRenderer r, out Vector3 pos, out Quaternion prot)
        {
            var t = r.transform;
            pos = t.position; prot = t.rotation;
            Matrix4x4 s = Matrix4x4.TRS(pos, prot, Vector3.one).inverse * t.localToWorldMatrix;
            var src = r.GetComponent<MeshFilter>().sharedMesh;
            string key = src.GetInstanceID() + ":" + Key(s);
            if (!partCache.TryGetValue(key, out var mesh))
            {
                var b = new MeshBuffer();
                // Chi tiết thao tác (kẹp, bu lông, đệm): giảm đỉnh MỊN (ô lưới nhỏ) – giữ hình dáng, không vỡ như bản thô cũ.
                string pn = r.gameObject.name;
                int grid = pn.Contains("_DemRay_") ? 30 : pn.Contains("_KepSKL_") ? 48 : 40;
                b.Append(SimplifyGrid(src, grid, 1200), s);
                mesh = MeshBuffer.Build("RailPractice_Part_" + r.gameObject.name, new List<MeshBuffer> { b });
                SaveMesh(mesh, "Part_" + partCache.Count + "_" + Regex.Replace(r.gameObject.name, @"_\d+$", ""));
                partCache[key] = mesh;
            }
            return mesh;
        }

        // --- Dựng các module ---
        var trackRoot = new GameObject("RailPractice_Track");
        SceneManager.MoveGameObjectToScene(trackRoot, scene);
        var modules = new List<RailPracticeModule>();
        int moduleVerts = staticMesh.vertexCount;
        bool countedParts = false;
        for (int tr = 0; tr < 2; tr++)
        for (int i = 0; i < count; i++)
        {
            EditorUtility.DisplayProgressBar("Thực hành bảo trì", $"Lắp module {tr * count + i + 1}/{2 * count}…", 0.55f + 0.3f * (tr * count + i) / (2f * count));
            float sMid = (i + 0.5f) * L;
            Vector3 target = tr == 0 ? Center(sMid) : CenterL(sMid);
            Quaternion rot = Quaternion.LookRotation(tr == 0 ? Tangent(sMid) : TangentL(sMid), Vector3.up) * toTrack;
            var go = new GameObject($"Module_{(tr == 0 ? "P" : "T")}_{i + 1:00}");
            go.transform.SetParent(trackRoot.transform, false);
            go.transform.SetPositionAndRotation(target - rot * info.trackCenter, rot);

            var st = new GameObject("PhanTinh");
            st.transform.SetParent(go.transform, false);
            st.AddComponent<MeshFilter>().sharedMesh = staticMesh;
            var sr = st.AddComponent<MeshRenderer>();
            sr.sharedMaterials = staticMats.ToArray();

            var stFar = new GameObject("PhanTinh_Xa");
            stFar.transform.SetParent(go.transform, false);
            stFar.AddComponent<MeshFilter>().sharedMesh = staticFar;
            var srFar = stFar.AddComponent<MeshRenderer>();
            srFar.sharedMaterials = staticMats.ToArray();
            srFar.shadowCastingMode = ShadowCastingMode.Off;

            var mod = go.AddComponent<RailPracticeModule>();
            mod.index = tr * count + i;
            mod.track = tr;
            mod.station = sMid;
            var lod0 = new List<Renderer> { sr };
            mod.clips = MakeParts(go.transform, info.clips, "KepSKL", mats.clip, PartMesh, lod0, false);
            mod.bolts = MakeParts(go.transform, info.bolts, "BuLong", mats.galv, PartMesh, lod0, false);
            mod.pads = MakeParts(go.transform, info.pads, "DemRay", mats.rubber, PartMesh, lod0, true);
            if (!countedParts)
            {
                foreach (var r in lod0) if (r != sr) moduleVerts += r.GetComponent<MeshFilter>().sharedMesh.vertexCount;
                countedParts = true;
            }

            var lodGroup = go.AddComponent<LODGroup>();
            lodGroup.SetLODs(new[]
            {
                new LOD(0.10f, lod0.ToArray()),
                new LOD(0.012f, new Renderer[] { srFar }),
            });
            lodGroup.RecalculateBounds();
            modules.Add(mod);
        }
        foreach (var r in info.clips) srcVerts += r.GetComponent<MeshFilter>().sharedMesh.vertexCount;
        foreach (var r in info.bolts) srcVerts += r.GetComponent<MeshFilter>().sharedMesh.vertexCount;
        foreach (var r in info.pads) srcVerts += r.GetComponent<MeshFilter>().sharedMesh.vertexCount;
        report.AppendLine($"• 2 đường × {count} module × {L:0.00} m = {length:0.0} m. Mỗi module ~{moduleVerts:N0} đỉnh (bản gốc ~{srcVerts:N0}). Hai tim đường cách nhau {Mathf.Abs(trackOff):0.00} m.");

        // --- Ray 49E1 ---
        float railTop = origin.y + RailH;
        float[] offsets = { info.railOffsetA, info.railOffsetB, trackOff + info.railOffsetA, trackOff + info.railOffsetB };
        for (int ri = 0; ri < 4; ri++)
        {
            bool leftTrack = ri >= 2;
            float off = leftTrack ? offsets[ri] - trackOff : offsets[ri];
            string nm = (off < 0f ? "Ray_Trai" : "Ray_Phai") + (leftTrack ? "_DuongTrai" : "_DuongPhai");
            var railMesh = leftTrack ? RailMesh(length, s => CenterL(s) - origin, NormalL, off) : RailMesh(length, s => Center(s) - origin, Normal, off);
            SaveMesh(railMesh, nm + "_" + Mathf.RoundToInt(length * 10));
            var rail = new GameObject(nm);
            rail.transform.SetParent(trackRoot.transform, false);
            rail.transform.SetPositionAndRotation(origin, Quaternion.identity);
            rail.AddComponent<MeshFilter>().sharedMesh = railMesh;
            rail.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats.railRust, mats.railHead };
        }

        // --- Sàn đi lại, tường giới hạn ---
        EditorUtility.DisplayProgressBar("Thực hành bảo trì", "Sàn đi lại và hàng rào…", 0.88f);
        float groundY = SampleGround(scene, Center(0f), f, right, length, outerSide, out float groundMin);
        float floorTop = Mathf.Min(origin.y + info.slabTopRel - 0.02f, Mathf.Max(groundY, origin.y - 0.30f));
        var zoneRoot = new GameObject("RailPractice_KhuVucThiCong");
        SceneManager.MoveGameObjectToScene(zoneRoot, scene);
        Quaternion zr = Quaternion.LookRotation(Tangent(length * 0.5f), Vector3.up);
        right = Normal(length * 0.5f);
        Vector3 mid = Center(length * 0.5f) + right * zoneC;

        // Sàn khu vực (nhìn thấy, đá dăm) nếu mặt đất thấp hơn đáng kể; luôn có va chạm.
        bool visibleFloor = floorTop > groundY + 0.05f;
        float floorDepth = Mathf.Max(0.4f, floorTop - Mathf.Min(groundMin, groundY) + 0.3f);
        FloorBlock(zoneRoot.transform, "San_KhuVuc", mid + Vector3.up * (floorTop - origin.y - floorDepth * 0.5f), zr,
            new Vector3(zoneH * 2f + 0.6f, floorDepth, length + 1.2f), visibleFloor ? mats.gravel : null);
        report.AppendLine(visibleFloor
            ? $"• Mặt đất thấp hơn mặt đường {floorTop - groundY:0.00} m: đã làm sàn đá dăm cho khu vực thi công."
            : "• Khu vực thi công đi lại trên mặt đất sẵn có.");

        // Mặt đi lại trên 2 đường (đỉnh thanh ngang).
        Block(zoneRoot.transform, "San_DuongPhai", mid - right * zoneC + Vector3.up * (-0.012f - 0.5f), zr,
            new Vector3(info.slabWidth, 1f, length), null, true);
        Block(zoneRoot.transform, "San_DuongTrai", mid - right * zoneC + right * trackOff + Vector3.up * (leftPadTop - origin.y - 0.012f - 0.5f), zr,
            new Vector3(info.slabWidth, 1f, length), null, true);

        // Tường vô hình.
        float wallY = floorTop + 1.8f - origin.y;
        Block(zoneRoot.transform, "Tuong_Trai", mid - right * zoneH + Vector3.up * wallY, zr, new Vector3(0.4f, 4f, length + 1f), null, true);
        Block(zoneRoot.transform, "Tuong_Phai", mid + right * zoneH + Vector3.up * wallY, zr, new Vector3(0.4f, 4f, length + 1f), null, true);
        Block(zoneRoot.transform, "Tuong_Dau", ZoneCenter(0f) - Tangent(0f) * 0.4f + Vector3.up * (wallY), Quaternion.LookRotation(Tangent(0f)), new Vector3(zoneH * 2f, 4f, 0.4f), null, true);
        Block(zoneRoot.transform, "Tuong_Cuoi", ZoneCenter(length) + Tangent(length) * 0.4f + Vector3.up * (wallY), Quaternion.LookRotation(Tangent(length)), new Vector3(zoneH * 2f, 4f, 0.4f), null, true);

        BuildFence(zoneRoot.transform, mats, ZoneCenter, Normal, Tangent, length, floorTop, zoneH - 0.6f);
        BuildHoarding(zoneRoot.transform, mats, ZoneCenter, Normal, Tangent, length, Mathf.Min(floorTop, origin.y - 0.6f) - 0.25f, zoneH,
            railTop, new[] { -zoneC, trackOff - zoneC });
        report.AppendLine("• Hàng rào tôn cao 7,8 m chắn 2 đầu khu vực: không còn nhìn thấy đường ray bên ngoài.");

        // --- Điểm sinh nhân vật (bộ sinh của Showroom) ---
        EditorUtility.DisplayProgressBar("Thực hành bảo trì", "Điểm sinh nhân vật…", 0.94f);
        Vector3 spawn = Center(2.2f) + Normal(2.2f) * outerSide * (info.slabWidth * 0.5f + 1.3f);
        spawn.y = floorTop + 0.9f;
        AddSpawner(scene, spawn, Quaternion.LookRotation(Tangent(2.2f), Vector3.up), report);

        // --- Bộ quản lý kịch bản ---
        var mgrGo = new GameObject("RailPracticeManager");
        SceneManager.MoveGameObjectToScene(mgrGo, scene);
        var mgr = mgrGo.AddComponent<RailPracticeManager>();
        mgr.origin = origin;
        mgr.forward = f;
        mgr.moduleLength = L;
        mgr.length = length;
        mgr.railTopY = railTop;
        mgr.railHeight = RailH;
        mgr.railOffsets = offsets;
        mgr.trackOffsets = new[] { 0f, trackOff };
        mgr.zoneCenterLat = zoneC;
        mgr.centerPoly = poly;
        mgr.zoneHalfWidth = zoneH;
        mgr.modules = modules.ToArray();
        mgr.markerMaterial = mats.marker;
        mgr.crackMaterial = mats.crack;
        mgr.spallMaterial = mats.spall;
        mgr.obstacleMaterial = mats.wood;
        EditorUtility.SetDirty(mgr);
    }

    static Transform[] MakeParts(Transform parent, List<MeshRenderer> src, string label, Material mat,
        PartMeshFunc meshFor, List<Renderer> lod0, bool shadows)
    {
        // Sắp theo ray (trái/phải) rồi theo dọc tuyến để số thứ tự dễ hiểu.
        var list = new List<MeshRenderer>(src);
        var result = new Transform[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            var mesh = meshFor(list[i], out var pos, out var rot);
            var go = new GameObject($"{label}_{i + 1:00}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            lod0.Add(r);
            result[i] = go.transform;
        }
        return result;
    }

    delegate Mesh PartMeshFunc(MeshRenderer r, out Vector3 pos, out Quaternion rot);

    static Material StaticMaterial(string name, Mats m)
    {
        if (name.StartsWith("TamNenBetong")) return m.slab;
        if (SleeperName.IsMatch(name) || name.Contains("_KhoiDo_")) return m.concrete;
        if (name.Contains("_TamDe_") || name.Contains("_TamDemMong_")) return m.rubber;
        if (name.Contains("_TamDanHuong_")) return m.plastic;
        if (name.Contains("_VongDem_")) return m.galv;
        return m.steel;
    }

    static string Key(Matrix4x4 m)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 16; i++) sb.Append(Mathf.RoundToInt(m[i] * 1000f)).Append(',');
        return sb.ToString();
    }

    // ------------------------------------------------------------------
    // Giảm đỉnh kiểu gom ô lưới, tách theo hướng mặt để giữ cạnh sắc.
    /// <summary>Giảm đỉnh mịn cho phần nhìn gần (LOD0): ô lưới nhỏ gấp ~2,5 lần bản thô → giữ cạnh, chữ nổi, lỗ bu lông.</summary>
    static Mesh SimplifyFine(Mesh src, Dictionary<Mesh, Mesh> cache)
    {
        if (cache.TryGetValue(src, out var done)) return done;
        var result = SimplifyGrid(src, src.vertexCount > 9000 ? 60 : 44, 2500);
        cache[src] = result;
        return result;
    }

    static Mesh Simplify(Mesh src, Dictionary<Mesh, Mesh> cache)
    {
        if (cache.TryGetValue(src, out var done)) return done;
        var result = SimplifyGrid(src, src.vertexCount > 9000 ? 24 : 18, 1600);
        cache[src] = result;
        return result;
    }

    /// <summary>Giảm đỉnh gom ô lưới (grid ô theo cạnh lớn nhất); lưới ít hơn minVerts đỉnh giữ nguyên.</summary>
    internal static Mesh SimplifyGrid(Mesh src, int grid, int minVerts)
    {
        Mesh result = src;
        if (src.vertexCount > minVerts)
        {
            Vector3[] v = src.vertices;
            var tris = new List<int>();
            for (int s = 0; s < src.subMeshCount; s++) tris.AddRange(src.GetTriangles(s));
            Bounds b = src.bounds;
            float cell = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / grid;
            if (cell > 1e-7f && v.Length > 0)
            {
                var map = new Dictionary<long, int>();
                var sum = new List<Vector3>();
                var cnt = new List<int>();
                var outTris = new List<int>();
                int Cell(Vector3 p, int bin)
                {
                    long x = Mathf.FloorToInt((p.x - b.min.x) / cell), y = Mathf.FloorToInt((p.y - b.min.y) / cell), z = Mathf.FloorToInt((p.z - b.min.z) / cell);
                    long key = ((x * 4099L + y) * 4099L + z) * 8L + bin;
                    if (!map.TryGetValue(key, out int idx))
                    {
                        idx = sum.Count; map[key] = idx; sum.Add(Vector3.zero); cnt.Add(0);
                    }
                    sum[idx] += p; cnt[idx]++;
                    return idx;
                }
                for (int t = 0; t + 2 < tris.Count; t += 3)
                {
                    Vector3 a = v[tris[t]], c1 = v[tris[t + 1]], c2 = v[tris[t + 2]];
                    int bin = Bin(Vector3.Cross(c1 - a, c2 - a));
                    int i0 = Cell(a, bin), i1 = Cell(c1, bin), i2 = Cell(c2, bin);
                    if (i0 == i1 || i1 == i2 || i0 == i2) continue;
                    outTris.Add(i0); outTris.Add(i1); outTris.Add(i2);
                }
                var pos = new Vector3[sum.Count];
                for (int i = 0; i < pos.Length; i++) pos[i] = sum[i] / Mathf.Max(1, cnt[i]);
                result = new Mesh { name = src.name + "_simplified" };
                result.indexFormat = pos.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                result.vertices = pos;
                result.SetTriangles(outTris, 0);
                result.RecalculateBounds();
            }
        }
        return result;
    }

    static int Bin(Vector3 n)
    {
        float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
        if (ax >= ay && ax >= az) return n.x >= 0f ? 0 : 1;
        if (ay >= az) return n.y >= 0f ? 2 : 3;
        return n.z >= 0f ? 4 : 5;
    }

    /// <summary>Gom nhiều lưới (đã biến đổi) thành một khối; pháp tuyến tính lại, UV chiếu theo trục (đơn vị mét).</summary>
    internal sealed class MeshBuffer
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        public void Append(Mesh mesh, Matrix4x4 m)
        {
            Vector3[] src;
            try { src = mesh.vertices; } catch { return; }
            var tris = new List<int>();
            for (int s = 0; s < mesh.subMeshCount; s++) tris.AddRange(mesh.GetTriangles(s));
            bool flip = m.determinant < 0f;
            var tmp = new Mesh { indexFormat = src.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var pts = new Vector3[src.Length];
            for (int i = 0; i < src.Length; i++) pts[i] = m.MultiplyPoint3x4(src[i]);
            if (flip)
                for (int i = 0; i + 2 < tris.Count; i += 3) { int x = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = x; }
            tmp.vertices = pts;
            tmp.SetTriangles(tris, 0);
            tmp.RecalculateNormals();
            var nn = tmp.normals;
            int baseIdx = v.Count;
            for (int i = 0; i < pts.Length; i++)
            {
                v.Add(pts[i]);
                n.Add(nn[i]);
                Vector3 p = pts[i], q = nn[i];
                float ax = Mathf.Abs(q.x), ay = Mathf.Abs(q.y), az = Mathf.Abs(q.z);
                uv.Add(ax >= ay && ax >= az ? new Vector2(p.z, p.y) : ay >= az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y));
            }
            foreach (int i in tris) t.Add(baseIdx + i);
            Object.DestroyImmediate(tmp);
        }

        public static Mesh Build(string name, List<MeshBuffer> parts)
        {
            var mesh = new Mesh { name = name };
            int total = 0; foreach (var p in parts) total += p.v.Count;
            mesh.indexFormat = total > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var offsets = new List<int>();
            foreach (var p in parts) { offsets.Add(v.Count); v.AddRange(p.v); n.AddRange(p.n); uv.AddRange(p.uv); }
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            mesh.subMeshCount = parts.Count;
            for (int s = 0; s < parts.Count; s++)
            {
                var tri = new List<int>(parts[s].t.Count);
                foreach (int i in parts[s].t) tri.Add(i + offsets[s]);
                mesh.SetTriangles(tri, s);
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    // ------------------------------------------------------------------
    // Ray 49E1 (mặt cắt gần đúng, đơn vị mét), đùn thẳng theo trục +Z; submesh 1 là mặt lăn.
    static Mesh RailMesh(float length, System.Func<float, Vector3> center, System.Func<float, Vector3> normal, float offset)
    {
        var half = new[]
        {
            new Vector2(0f, 0f), new Vector2(0.0625f, 0f), new Vector2(0.0625f, 0.0105f), new Vector2(0.02f, 0.024f),
            new Vector2(0.0075f, 0.032f), new Vector2(0.0075f, 0.104f), new Vector2(0.02f, 0.112f), new Vector2(0.0335f, 0.118f),
            new Vector2(0.0335f, 0.14f), new Vector2(0.03f, 0.147f), new Vector2(0.02f, 0.149f), new Vector2(0f, 0.149f),
        };
        var loop = new List<Vector2>(half);
        for (int i = half.Length - 2; i >= 1; i--) loop.Add(new Vector2(-half[i].x, half[i].y));

        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
        var body = new List<int>(); var head = new List<int>();
        int steps = Mathf.Max(1, Mathf.CeilToInt(length / 1.5f));
        // điểm mặt cắt tại lý trình s (x: ngang, y: cao)
        Vector3 P(float s, Vector2 a) => center(s) + normal(s) * (offset + a.x) + Vector3.up * a.y;
        float u = 0f;
        for (int i = 0; i < loop.Count; i++)
        {
            Vector2 a = loop[i], b = loop[(i + 1) % loop.Count];
            Vector2 d = b - a;
            float du = d.magnitude;
            bool isHead = a.y >= 0.146f && b.y >= 0.146f;
            for (int st = 0; st < steps; st++)
            {
                float s0 = length * st / steps, s1 = length * (st + 1) / steps;
                Vector3 nm0 = normal(s0), nm1 = normal(s1);
                Vector3 out0 = (nm0 * d.y + Vector3.up * -d.x).normalized, out1 = (nm1 * d.y + Vector3.up * -d.x).normalized;
                int k = v.Count;
                v.Add(P(s0, a)); v.Add(P(s0, b)); v.Add(P(s1, b)); v.Add(P(s1, a));
                n.Add(out0); n.Add(out0); n.Add(out1); n.Add(out1);
                uv.Add(new Vector2(u, s0)); uv.Add(new Vector2(u + du, s0)); uv.Add(new Vector2(u + du, s1)); uv.Add(new Vector2(u, s1));
                int[] q = { k, k + 1, k + 2, k, k + 2, k + 3 };
                Vector3 fn = Vector3.Cross(v[k + 1] - v[k], v[k + 2] - v[k]);
                if (Vector3.Dot(fn, out0) < 0f) q = new[] { k, k + 2, k + 1, k, k + 3, k + 2 };
                (isHead ? head : body).AddRange(q);
            }
            u += du;
        }
        var mesh = new Mesh { name = "Rail49E1", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(body, 0); mesh.SetTriangles(head, 1);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        return mesh;
    }

    static Mesh ConeMesh()
    {
        const int seg = 16; const float r0 = 0.15f, r1 = 0.025f, h = 0.68f;
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v.Add(dir * r0 + Vector3.up * 0.03f); v.Add(dir * r1 + Vector3.up * h);
        }
        for (int i = 0; i < seg; i++)
        {
            int k = i * 2;
            t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
        }
        var mesh = new Mesh { name = "Coc_TieuCone" };
        mesh.SetVertices(v); mesh.SetTriangles(t, 0);
        // đảm bảo mặt hướng ra ngoài
        mesh.RecalculateNormals();
        var nn = mesh.normals;
        if (nn.Length > 0 && Vector3.Dot(nn[0], new Vector3(1f, 0f, 0f)) < 0f)
        {
            for (int i = 0; i + 2 < t.Count; i += 3) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
        }
        mesh.RecalculateBounds();
        return mesh;
    }

    static void SaveMesh(Mesh mesh, string name)
    {
        string path = $"{OutDir}/{name}.asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
    }

    // ------------------------------------------------------------------
    static float SampleGround(Scene scene, Vector3 origin, Vector3 f, Vector3 right, float length, float outerSide, out float minY)
    {
        // Gắn va chạm cho nền đắp / địa hình (lưới rất nhẹ) để đi lại và để đo cao độ mặt đất.
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.gameObject.name;
                bool ground = n == "Ballast_And_Embankment" || n.StartsWith("TerrainZone_") || n.StartsWith("Chunk_") || n.StartsWith("RoadChunk_");
                if (!ground || mf.sharedMesh == null) continue;
                if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
        }
        Physics.SyncTransforms();
        float maxY = float.MinValue; minY = float.MaxValue;
        for (int i = 0; i <= 6; i++)
        {
            float s = length * i / 6f;
            foreach (float lat in new[] { outerSide * 3.5f, outerSide * 7f })
            {
                Vector3 p = origin + f * s + right * lat + Vector3.up * 30f;
                if (Physics.Raycast(p, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                {
                    maxY = Mathf.Max(maxY, hit.point.y);
                    minY = Mathf.Min(minY, hit.point.y);
                }
            }
        }
        if (maxY == float.MinValue) { maxY = origin.y - 0.4f; minY = maxY; }
        return maxY;
    }

    static GameObject Block(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material visible, bool solid)
    {
        var go = visible != null ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject();
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = size;
        if (visible != null)
        {
            go.GetComponent<Renderer>().sharedMaterial = visible;
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        }
        else if (solid) go.AddComponent<BoxCollider>();
        return go;
    }

    /// <summary>Khối hộp có UV tính theo mét (vật liệu lặp đều trên mặt lớn) và va chạm.</summary>
    static GameObject FloorBlock(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material visible)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        var col = go.AddComponent<BoxCollider>();
        col.size = size;
        if (visible == null) return go;
        var buf = new MeshBuffer();
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
        buf.Append(cubeMesh, Matrix4x4.Scale(size));
        Object.DestroyImmediate(cube);
        var mesh = MeshBuffer.Build("San_KhuVuc", new List<MeshBuffer> { buf });
        SaveMesh(mesh, "San_KhuVuc");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = visible;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static GameObject Visual(Transform parent, string name, PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        return go;
    }

    static void BuildFence(Transform root, Mats mats, System.Func<float, Vector3> center, System.Func<float, Vector3> normal,
        System.Func<float, Vector3> tangent, float length, float floorTop, float edge)
    {
        var cone = ConeMesh();
        SaveMesh(cone, "Coc_TieuCone");
        Quaternion zr = Quaternion.LookRotation(tangent(length * 0.5f), Vector3.up);
        int posts = Mathf.Max(2, Mathf.CeilToInt(length / 5f));

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= posts; i++)
            {
                float s = length * i / posts;
                Vector3 p = center(s) + normal(s) * side * edge; p.y = floorTop;
                var c = new GameObject($"Coc_{(side < 0 ? "T" : "P")}{i:00}");
                c.transform.SetParent(root, false);
                c.transform.SetPositionAndRotation(p, Quaternion.identity);
                c.AddComponent<MeshFilter>().sharedMesh = cone;
                c.AddComponent<MeshRenderer>().sharedMaterial = mats.cone;
                Visual(c.transform, "De", PrimitiveType.Cube, p + Vector3.up * 0.015f, zr, new Vector3(0.34f, 0.03f, 0.34f), mats.post);
                Visual(c.transform, "Cot", PrimitiveType.Cylinder, p + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0.03f, 0.5f, 0.03f), mats.white);
                if (i > 0)
                {
                    Vector3 a = prev + Vector3.up * 0.92f, b = p + Vector3.up * 0.92f;
                    Visual(c.transform, "DayCanhGioi", PrimitiveType.Cube, (a + b) * 0.5f, Quaternion.LookRotation(b - a, Vector3.up),
                        new Vector3(0.004f, 0.05f, (b - a).magnitude), mats.stripe);
                }
                prev = p;
            }
        }

        // Biển chắn đỏ ở 2 đầu đã bỏ: hàng rào tôn (BuildHoarding) thay thế.
    }

    static void AddSpawner(Scene scene, Vector3 pos, Quaternion rot, System.Text.StringBuilder report)
    {
        var src = EditorSceneManager.OpenScene(SpawnScene, OpenSceneMode.Additive);
        try
        {
            GameObject spawner = null;
            foreach (var r in src.GetRootGameObjects())
                if (r.GetComponent<PlayerSpawner>() != null) { spawner = r; break; }
            if (spawner == null) throw new System.Exception("Không thấy PlayerSpawner trong Showroom.");
            SceneManager.SetActiveScene(scene);
            var copy = Object.Instantiate(spawner);
            copy.name = "Multiplayer_Spawner";
            SceneManager.MoveGameObjectToScene(copy, scene);
            copy.transform.SetPositionAndRotation(pos, rot);
            var ps = copy.GetComponent<PlayerSpawner>();

            Transform Point(string name, Vector3 offset)
            {
                var t = new GameObject(name).transform;
                t.SetParent(copy.transform, false);
                t.SetPositionAndRotation(pos + offset, rot);
                return t;
            }
            ps.studentSpawnPoint = Point("Spawn_Student", Vector3.zero);
            ps.lecturerSpawnPoint = Point("Spawn_Lecturer", rot * Vector3.right * 0.8f);
            EditorUtility.SetDirty(ps);
            report.AppendLine("• Đã thêm bộ sinh nhân vật (lấy từ Showroom) ở đầu khu vực thi công.");
        }
        finally
        {
            EditorSceneManager.CloseScene(src, true);
            SceneManager.SetActiveScene(scene);
        }
    }

    // ------------------------------------------------------------------
    static Mats CreateMaterials()
    {
        var m = new Mats();
        var concreteTex = NoiseTexture("BeTong", 256, new Color(0.62f, 0.61f, 0.58f), 0.18f, 0.06f, 3f, false);
        var concreteN = NoiseTexture("BeTong_N", 256, Color.gray, 1f, 0f, 3f, true);
        var slabTex = NoiseTexture("TamNen", 256, new Color(0.55f, 0.55f, 0.53f), 0.22f, 0.08f, 2f, false);
        var rustTex = NoiseTexture("ThepGi", 256, new Color(0.36f, 0.22f, 0.15f), 0.35f, 0.05f, 5f, false);
        var gravelTex = NoiseTexture("DaDam", 256, new Color(0.5f, 0.47f, 0.42f), 0.5f, 0.25f, 14f, false);
        var woodTex = NoiseTexture("Go", 128, new Color(0.46f, 0.31f, 0.18f), 0.3f, 0f, 1.5f, false);
        var stripe = StripeTexture();

        m.concrete = Mat("BeTong", new Color(1f, 1f, 1f), concreteTex, concreteN, 0f, 0.18f, 1.6f);
        m.slab = Mat("TamNen", Color.white, slabTex, concreteN, 0f, 0.14f, 0.8f);
        m.rubber = Mat("CaoSu", new Color(0.06f, 0.06f, 0.065f), null, null, 0f, 0.28f, 1f);
        m.plastic = Mat("Nhua_DanHuong", new Color(0.17f, 0.17f, 0.18f), null, null, 0f, 0.4f, 1f);
        m.steel = Mat("Thep", new Color(0.27f, 0.27f, 0.28f), null, null, 0.8f, 0.38f, 1f);
        m.galv = Mat("Thep_MaKem", new Color(0.58f, 0.59f, 0.6f), null, null, 0.85f, 0.42f, 1f);
        m.clip = Mat("Kep_SKL", new Color(0.12f, 0.12f, 0.13f), null, null, 0.7f, 0.48f, 1f);
        m.railRust = Mat("Ray_ThanGi", Color.white, rustTex, null, 0.55f, 0.3f, 2f);
        m.railHead = Mat("Ray_MatLan", new Color(0.78f, 0.78f, 0.8f), null, null, 0.95f, 0.82f, 1f);
        m.gravel = Mat("DaDam", Color.white, gravelTex, null, 0f, 0.08f, 0.35f);
        m.cone = Mat("Coc_Cam", new Color(1f, 0.42f, 0.04f), null, null, 0f, 0.5f, 1f);
        m.stripe = Mat("Bang_DoTrang", Color.white, stripe, null, 0f, 0.35f, 1f);
        m.stripe.SetTextureScale("_BaseMap", new Vector2(1f, 12f));
        m.board = Mat("Bang_Do", new Color(0.78f, 0.1f, 0.1f), null, null, 0f, 0.4f, 1f);
        m.post = Mat("Cot_Toi", new Color(0.2f, 0.2f, 0.22f), null, null, 0.4f, 0.4f, 1f);
        m.white = Mat("Trang", new Color(0.93f, 0.93f, 0.93f), null, null, 0f, 0.4f, 1f);
        m.marker = Mat("CoDanhDau", new Color(1f, 0.55f, 0.05f), null, null, 0f, 0.5f, 1f);
        m.marker.EnableKeyword("_EMISSION");
        m.marker.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.05f) * 1.6f);
        m.marker.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.crack = Mat("VetNut", new Color(0.02f, 0.02f, 0.02f), null, null, 0f, 0.1f, 1f);
        m.spall = Mat("SutMe", new Color(0.2f, 0.11f, 0.06f), null, null, 0.2f, 0.15f, 1f);
        m.wood = Mat("Go_VatCan", Color.white, woodTex, null, 0f, 0.2f, 1f);
        m.hoard = Mat("Ton_CheChan", Color.white, CorrugatedTexture(), null, 0.35f, 0.4f, 1f);
        m.hoardTrim = Mat("Ton_VienTrang", new Color(0.92f, 0.93f, 0.94f), null, null, 0.2f, 0.4f, 1f);
        foreach (var x in new[] { m.concrete, m.slab, m.rubber, m.plastic, m.steel, m.galv, m.clip, m.railRust, m.railHead, m.gravel,
                     m.cone, m.stripe, m.board, m.post, m.white, m.marker, m.crack, m.spall, m.wood, m.hoard, m.hoardTrim })
            EditorUtility.SetDirty(x);
        AssetDatabase.SaveAssets();
        return m;
    }

    static Material Mat(string name, Color color, Texture2D albedo, Texture2D normal, float metallic, float smooth, float tiling)
    {
        string path = $"{OutDir}/{name}.mat";
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        else mat.shader = shader;
        mat.SetColor("_BaseColor", color);
        mat.SetColor("_Color", color);
        mat.SetTexture("_BaseMap", albedo);
        mat.SetTexture("_MainTex", albedo);
        mat.SetTextureScale("_BaseMap", Vector2.one * tiling);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smooth);
        if (normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.SetTextureScale("_BumpMap", Vector2.one * tiling);
            mat.SetFloat("_BumpScale", 0.6f);
            mat.EnableKeyword("_NORMALMAP");
        }
        else
        {
            mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
        }
        mat.enableInstancing = true;
        return mat;
    }

    static Texture2D NoiseTexture(string name, int size, Color baseColor, float variation, float speckle, float freq, bool normal)
    {
        string path = $"{OutDir}/Textures/{name}.png";
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float H(int x, int y)
        {
            float u = (float)x / size, v = (float)y / size;
            float h = 0f, amp = 0.5f, fr = freq;
            for (int o = 0; o < 4; o++)
            {
                // nhiễu lặp liền mạch: trộn 4 góc
                float a = Mathf.PerlinNoise(u * fr + 17.3f * o, v * fr + 3.1f * o);
                float b = Mathf.PerlinNoise((u - 1f) * fr + 17.3f * o, v * fr + 3.1f * o);
                float c = Mathf.PerlinNoise(u * fr + 17.3f * o, (v - 1f) * fr + 3.1f * o);
                float d = Mathf.PerlinNoise((u - 1f) * fr + 17.3f * o, (v - 1f) * fr + 3.1f * o);
                float n = Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
                h += n * amp; amp *= 0.5f; fr *= 2f;
            }
            return h;
        }
        var rng = new System.Random(name.GetHashCode());
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                if (normal)
                {
                    float hx = H((x + 1) % size, y) - H((x + size - 1) % size, y);
                    float hy = H(x, (y + 1) % size) - H(x, (y + size - 1) % size);
                    var nv = new Vector3(-hx * 6f, -hy * 6f, 1f).normalized;
                    px[y * size + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1f);
                }
                else
                {
                    float k = 1f + (H(x, y) - 0.5f) * 2f * variation;
                    if (speckle > 0f && rng.NextDouble() < speckle * 0.25) k *= 0.65f + (float)rng.NextDouble() * 0.6f;
                    var c = baseColor * k; c.a = 1f;
                    px[y * size + x] = c;
                }
            }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = !normal;
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.maxTextureSize = 512;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Tôn sóng xanh (hàng rào công trường): sóng dọc đậm nhạt.</summary>
    static Texture2D CorrugatedTexture()
    {
        string path = $"{OutDir}/Textures/TonSong.png";
        const int w = 64, h = 8;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var baseC = new Color(0.13f, 0.42f, 0.33f);
        for (int x = 0; x < w; x++)
        {
            float k = 0.78f + 0.3f * Mathf.Sin(x / (float)w * Mathf.PI * 2f * 8f);
            for (int y = 0; y < h; y++) tex.SetPixel(x, y, baseC * k);
        }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>
    /// Hàng rào tôn công trường chắn ngang 2 đầu khu vực (cao 2,6 m, rộng hơn khu vực 2 m mỗi bên)
    /// để người học không nhìn thấy đường ray bên ngoài đoạn thực hành.
    /// </summary>
    static void BuildHoarding(Transform root, Mats mats, System.Func<float, Vector3> center, System.Func<float, Vector3> normal,
        System.Func<float, Vector3> tangent, float length, float bottomY, float halfWidth, float railTopY, float[] trackLats)
    {
        const float height = 7.8f, panel = 2.0f; // cao gấp 3 hàng rào thường: nhảy lên cũng không nhìn qua được
        // Trên 2 đường: hạ xuống dưới dây tiếp xúc (thấp nhất ~4,6 m trên mặt ray) để dây không đâm xuyên tấm tôn.
        float notch = Mathf.Max(3f, railTopY + 4.2f - bottomY);
        float PanelHeight(float lat)
        {
            foreach (float t in trackLats) if (Mathf.Abs(lat - t) < 2.1f) return Mathf.Min(height, notch);
            return height;
        }
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        foreach (float end in new[] { 0f, 1f })
        {
            float se = end * length;
            Vector3 f = tangent(se), right = normal(se);
            Vector3 c = center(se) + f * (end < 0.5f ? -0.03f : 0.03f); c.y = bottomY; // sát mép cuối đường thực hành
            Quaternion face = Quaternion.LookRotation(end < 0.5f ? f : -f, Vector3.up); // mặt hướng vào khu vực
            var g = new GameObject(end < 0.5f ? "HangRaoTon_Dau" : "HangRaoTon_Cuoi");
            g.transform.SetParent(root, false);
            float w = (halfWidth + 2f) * 2f;
            int n = Mathf.CeilToInt(w / panel);
            float pw = w / n;
            for (int i = 0; i < n; i++)
            {
                float lat = -w * 0.5f + (i + 0.5f) * pw;
                float ph = PanelHeight(lat);
                var t = Visual(g.transform, "Tam", PrimitiveType.Cube, c + right * lat + Vector3.up * (ph * 0.5f), face,
                    new Vector3(pw - 0.02f, ph, 0.04f), mats.hoard);
                t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
                float postH = Mathf.Max(ph, i > 0 ? PanelHeight(lat - pw) : ph);
                Visual(g.transform, "Cot", PrimitiveType.Cube, c + right * (lat - pw * 0.5f) + Vector3.up * (postH * 0.5f + 0.05f) + (face * Vector3.forward) * 0.05f,
                    face, new Vector3(0.08f, postH + 0.1f, 0.08f), mats.post);
                // viền trắng trên mỗi tấm
                Visual(g.transform, "VienTren", PrimitiveType.Cube, c + right * lat + Vector3.up * (ph - 0.08f) + (face * Vector3.forward) * 0.03f, face, new Vector3(pw, 0.16f, 0.02f), mats.hoardTrim);
            }
            float lastH = PanelHeight(w * 0.5f - pw * 0.5f);
            Visual(g.transform, "Cot", PrimitiveType.Cube, c + right * (w * 0.5f) + Vector3.up * (lastH * 0.5f + 0.05f) + (face * Vector3.forward) * 0.05f,
                face, new Vector3(0.08f, lastH + 0.1f, 0.08f), mats.post);
            Visual(g.transform, "VienDuoi", PrimitiveType.Cube, c + Vector3.up * 0.5f + (face * Vector3.forward) * 0.03f, face, new Vector3(w, 0.12f, 0.02f), mats.hoardTrim);
            // biển chữ
            Vector3 signPos = c + Vector3.up * 1.75f + (face * Vector3.forward) * 0.045f;
            Visual(g.transform, "Bien", PrimitiveType.Cube, signPos, face, new Vector3(5.2f, 0.9f, 0.01f), mats.hoardTrim);
            var tgo = new GameObject("Chu");
            tgo.transform.SetParent(g.transform, false);
            tgo.transform.SetPositionAndRotation(signPos + (face * Vector3.forward) * 0.01f, face * Quaternion.Euler(0f, 180f, 0f));
            var tmp = tgo.AddComponent<TextMeshPro>();
            if (font != null) tmp.font = font;
            tmp.text = "<b>CÔNG TRƯỜNG BẢO TRÌ ĐƯỜNG RAY</b>\nKhu vực thực hành – không vượt rào";
            tmp.color = new Color32(0x1B, 0x5E, 0x20, 0xFF);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true; tmp.fontSizeMin = 0.4f; tmp.fontSizeMax = 6f;
            tmp.rectTransform.sizeDelta = new Vector2(5.0f, 0.8f);
        }
    }

    static Texture2D StripeTexture()
    {
        string path = $"{OutDir}/Textures/SocDoTrang.png";
        const int w = 16, h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, ((y / 16) % 2 == 0) ? new Color(0.82f, 0.08f, 0.08f) : new Color(0.95f, 0.95f, 0.95f));
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.filterMode = FilterMode.Point;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ------------------------------------------------------------------
    static GameObject FindRoot(Scene scene, string name)
    {
        foreach (var r in scene.GetRootGameObjects()) if (r.name == name) return r;
        return null;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static void AddToBuildSettings(string path)
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var s in list) if (s.path == path) { s.enabled = true; EditorBuildSettings.scenes = list.ToArray(); return; }
        list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }
}
