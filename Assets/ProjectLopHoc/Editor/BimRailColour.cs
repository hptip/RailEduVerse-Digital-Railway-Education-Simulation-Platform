using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Scene Quản lý vòng đời tài sản: mô hình ray chi tiết (DetailedModule_Right_Z021_M001, dựng từ ChiTietSaBan/DuongRay)
/// dùng bộ vật liệu đã tô màu của scene Thực hành bảo trì (Generated/RailPractice): ray thân gỉ + mặt lăn sáng, kẹp SKL đen,
/// tà vẹt / khối đỡ bê tông, đệm cao su, tấm dẫn hướng nhựa, bu lông / vòng đệm mạ kẽm…
/// Vật liệu cũ chỉ được thay trên renderer trong scene (không xoá tệp nào). Chạy lại được nhiều lần.
/// </summary>
public static class BimRailColour
{
    const string ScenePath = "Assets/ProjectLopHoc/Scenes/QuanLyVongDoiTaiSan.unity";
    const string MatDir = "Assets/ProjectLopHoc/Generated/RailPractice/";
    const string ModuleName = "DetailedModule_Right_Z021_M001";
    internal static string LastReport = "";

    static string Plain(string s)
    {
        var n = s.Normalize(NormalizationForm.FormD); var sb = new StringBuilder();
        foreach (char c in n) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();
    }

    static Material M(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + name + ".mat");

    /// <summary>Chọn vật liệu theo tên chi tiết (tên đối tượng + tên lưới + tên vật liệu cũ, bỏ dấu).</summary>
    static Material[] Pick(Renderer r, string path)
    {
        var mf = r.GetComponent<MeshFilter>();
        string old = string.Join(" ", r.sharedMaterials.Where(m => m != null).Select(m => m.name));
        string n = Plain(path + " " + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "") + " " + old);
        int subs = r.sharedMaterials.Length;
        Material one = null;
        if (n.Contains("tamnenbetong") || n.Contains("tam nen") || n.Contains("slab") || n.Contains("nenbetong")) one = M("TamNen");
        else if (n.Contains("chotneonhua") || n.Contains("nhua")) one = M("Nhua_DanHuong");
        else if (n.Contains("banderay") || n.Contains("ban de")) one = M("Thep");
        else if (n.Contains("thanhngang") || n.Contains("tavet") || n.Contains("ta vet") || n.Contains("sleeper") || n.Contains("khoido") || n.Contains("goido") || n.Contains("goi do") || n.Contains("betong") || n.Contains("concrete")) one = M("BeTong");
        else if (n.Contains("tamdanhuong") || n.Contains("danhuong") || n.Contains("dan huong") || n.Contains("guide")) one = M("Nhua_DanHuong");
        else if (n.Contains("tamde") || n.Contains("tamdem") || n.Contains("dem ray") || n.Contains("demray") || n.Contains("caosu") || n.Contains("pad") || n.Contains("rubber")) one = M("CaoSu");
        else if (n.Contains("vongdem") || n.Contains("washer") || n.Contains("bulong") || n.Contains("bu long") || n.Contains("bolt") || n.Contains("dai oc") || n.Contains("daioc") || n.Contains("nut") || n.Contains("vit") || n.Contains("screw") || n.Contains("nemray") || n.Contains("nem")) one = M("Thep_MaKem");
        else if (n.Contains("kep") || n.Contains("skl") || n.Contains("clip")) one = M("Kep_SKL");
        else if (n.Contains("ray") || n.Contains("rail") || n.Contains("track")) one = null; // ray: thân gỉ + mặt lăn (xử lý riêng)
        else one = M("Thep");

        if (one != null) return Enumerable.Repeat(one, subs).ToArray();
        // Ray: lưới 2 phần (nếu có) → phần 0 thân gỉ, phần 1 mặt lăn; lưới 1 phần → thân gỉ (màu ray kiểu thực hành)
        var arr = Enumerable.Repeat(M("Ray_ThanGi"), subs).ToArray();
        if (subs > 1) arr[subs - 1] = M("Ray_MatLan");
        return arr;
    }

    static string PathOf(Transform t, Transform root)
    {
        var parts = new List<string>();
        for (var x = t; x != null && x != root.parent; x = x.parent) parts.Insert(0, x.name);
        return string.Join("/", parts);
    }

    /// <summary>apply=false: chỉ liệt kê chi tiết + vật liệu sẽ gán.</summary>
    internal static void Run(bool apply)
    {
        EditorSceneManager.SaveOpenScenes();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Transform module = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == ModuleName) { module = t; break; }
            if (module != null) break;
        }
        if (module == null) throw new System.Exception("Không thấy " + ModuleName + " trong scene vòng đời.");
        var sb = new StringBuilder();
        int changed = 0;
        foreach (var r in module.GetComponentsInChildren<MeshRenderer>(true))
        {
            string path = PathOf(r.transform, module);
            if (Plain(r.name).Contains("thanhray")) continue;
            var mats = Pick(r, path);
            if (mats.Any(m => m == null)) { sb.AppendLine($"  ! {path}: thiếu vật liệu trong {MatDir}"); continue; }
            string before = string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name : "-"));
            string after = string.Join(",", mats.Select(m => m.name));
            var mf = r.GetComponent<MeshFilter>();
            sb.AppendLine($"  {path} [{(mf != null && mf.sharedMesh != null ? mf.sharedMesh.name + ", " + mf.sharedMesh.subMeshCount + " phần" : "-")}]: {before} → {after}");
            if (apply && before != after) { Undo.RecordObject(r, "Tô màu ray chi tiết"); r.sharedMaterials = mats; changed++; }
        }
        // Thanh ray 1 phần lưới: tách mặt lăn (mặt trên cùng của nấm ray) thành phần 2 → thân gỉ + mặt lăn sáng
        foreach (var r in module.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!Plain(r.name).Contains("thanhray")) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.sharedMesh.subMeshCount < 2)
            {
                var split = SplitHead(mf.sharedMesh, r.transform);
                if (split == null) { sb.AppendLine("  ! ThanhRay: không tách được mặt lăn"); continue; }
                if (apply)
                {
                    string dir = "Assets/ProjectLopHoc/Generated/RailUpgrade";
                    if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/ProjectLopHoc/Generated", "RailUpgrade");
                    string mp = dir + "/QLVDTS_ThanhRay_MatLan.asset";
                    var exist = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
                    if (exist != null) { EditorUtility.CopySerialized(split, exist); split = exist; } else AssetDatabase.CreateAsset(split, mp);
                    Undo.RecordObject(mf, "Tách mặt lăn"); mf.sharedMesh = split;
                    foreach (var mc in r.GetComponents<MeshCollider>()) { Undo.RecordObject(mc, "Tách mặt lăn"); mc.sharedMesh = split; }
                }
                sb.AppendLine($"  ThanhRay: tách mặt lăn {split.GetIndexCount(1) / 3} tam giác / {split.GetIndexCount(0) / 3} thân");
            }
            if (apply) { Undo.RecordObject(r, "Tô màu ray chi tiết"); r.sharedMaterials = new[] { M("Ray_ThanGi"), M("Ray_MatLan") }; changed++; }
        }
        if (apply && changed > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
        LastReport = (apply ? $"Đã đổi vật liệu {changed} chi tiết.\n" : "Liệt kê (chưa đổi):\n") + sb;
        Debug.Log("[BimRailColour] " + LastReport);
    }

    /// <summary>Bản sao lưới với 2 phần: 0 = thân, 1 = mặt lăn (tam giác hướng lên nằm sát đỉnh ray, theo toạ độ thế giới).</summary>
    static Mesh SplitHead(Mesh src, Transform t)
    {
        var v = src.vertices; var tris = src.triangles;
        if (v.Length == 0) return null;
        float top = float.MinValue;
        foreach (var p in v) top = Mathf.Max(top, t.TransformPoint(p).y);
        var body = new List<int>(); var head = new List<int>();
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = t.TransformPoint(v[tris[i]]), b = t.TransformPoint(v[tris[i + 1]]), c = t.TransformPoint(v[tris[i + 2]]);
            Vector3 nrm = Vector3.Cross(b - a, c - a);
            bool up = nrm.sqrMagnitude > 1e-12f && nrm.normalized.y > 0.55f;
            bool high = Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > top - 0.012f;
            (up && high ? head : body).AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
        }
        if (head.Count == 0 || body.Count == 0) return null;
        var m = Object.Instantiate(src); m.name = src.name + "_MatLan";
        m.subMeshCount = 2; m.SetTriangles(body, 0); m.SetTriangles(head, 1); m.RecalculateBounds();
        return m;
    }

    /// <summary>Chụp ảnh mô hình ray chi tiết (Logs/bimray_*.png) để kiểm tra màu.</summary>
    internal static void Shots(string dir)
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Transform module = null;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (module == null && t.name == ModuleName) module = t;
        if (module == null) return;
        var rs = module.GetComponentsInChildren<Renderer>(true);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        var go = new GameObject("BimRailShotCam"); var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 35f; cam.nearClipPlane = 0.02f; cam.farClipPlane = 500f;
        var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
        float d = b.size.magnitude * 1.1f;
        var views = new (string tag, Vector3 dir)[] { ("cheo", new Vector3(1f, 0.8f, -1f)), ("ngang", new Vector3(1f, 0.15f, 0.2f)), ("gan", new Vector3(0.4f, 0.6f, -0.5f)) };
        foreach (var v in views)
        {
            float k = v.tag == "gan" ? 0.45f : 1f;
            go.transform.position = b.center + v.dir.normalized * d * k;
            go.transform.LookAt(v.tag == "gan" ? b.center + Vector3.up * b.extents.y * 0.6f : b.center);
            cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "bimray_" + v.tag + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
    }

    [MenuItem("UTT/Ray kiểu mới/3. Tô màu ray chi tiết (scene Vòng đời)")]
    static void Menu() => Run(true);
}
