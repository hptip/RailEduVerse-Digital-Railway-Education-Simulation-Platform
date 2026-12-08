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
        System.Func<Vector3, Vector3> W = p => t != null ? t.TransformPoint(p) : p;
        foreach (var p in v) top = Mathf.Max(top, W(p).y);
        var body = new List<int>(); var head = new List<int>();
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = W(v[tris[i]]), b = W(v[tris[i + 1]]), c = W(v[tris[i + 2]]);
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

    /// <summary>Chụp ray của một khu vực BIM (Resources/RouteBimZones) sau khi nâng cấp: Logs/zoneray_*.png.</summary>
    internal static void ZoneShots(string dir, string zone)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ExternalBIM/ZoneBased/Resources/RouteBimZones/" + zone + ".prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var all = go.GetComponentsInChildren<RailSklModules>(true);
        Debug.Log($"[BimRailColour] {zone}: {all.Length} ray kiểu mới");
        var r = all.Length > 0 ? all[all.Length / 2].GetComponent<Renderer>() : null;
        if (r == null) throw new System.Exception(zone + ": không thấy ray kiểu mới (RailSklModules)");
        var b = r.bounds;
        var camGo = new GameObject("ZoneShotCam"); var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 40f; cam.nearClipPlane = 0.02f;
        var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
        Vector3 along = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
        var views = new (string tag, Vector3 off)[] { ("gan", Vector3.up * 1.2f + Vector3.Cross(along, Vector3.up) * 1.6f), ("xa", Vector3.up * 6f + Vector3.Cross(along, Vector3.up) * 9f) };
        foreach (var v in views)
        {
            camGo.transform.position = b.center + v.off; camGo.transform.LookAt(b.center);
            cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "zoneray_" + v.tag + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        }
        cam.targetTexture = null; Object.DestroyImmediate(rt);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); // không để lại scene tạm chưa lưu (tránh hộp thoại Save)
    }

    const string CatalogPath = "Assets/ProjectLopHoc/Generated/RailwayLifecycleBim/Catalog.asset";

    /// <summary>Mô hình chi tiết khi mở một khối (block) trong scene Vòng đời được dựng lúc chạy từ Catalog.parts
    /// (vốn chung 1 vật liệu xám): gán vật liệu đã tô màu theo loại chi tiết; ray tách mặt lăn sáng.</summary>
    internal static void ColourCatalog()
    {
        var cat = AssetDatabase.LoadAssetAtPath<RailwayBimCatalog>(CatalogPath);
        if (cat == null) throw new System.Exception("Không thấy " + CatalogPath);
        var sb = new StringBuilder(); var counts = new Dictionary<string, int>();
        string dir = "Assets/ProjectLopHoc/Generated/RailUpgrade";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/ProjectLopHoc/Generated", "RailUpgrade");
        foreach (var part in cat.parts)
        {
            if (part.mesh == null) continue;
            string t = part.type ?? "", n = Plain(part.name ?? "");
            Material m = t switch
            {
                "Anchor" => M("Nhua_DanHuong"), "GuidePlate" => M("Nhua_DanHuong"),
                "BasePlate" => M("CaoSu"), "Pad" => M("CaoSu"),
                "Bolt" => M("Thep_MaKem"), "Washer" => M("Thep_MaKem"),
                "Fastener" => M("Kep_SKL"), "SteelDetail" => M("Thep"),
                "Slab" => M("TamNen"), "Sleeper" => M("BeTong"), "Support" => M("BeTong"),
                _ => null
            };
            if (t == "Rail")
            {
                var src = part.mesh;
                if (src.subMeshCount < 2)
                {
                    var split = SplitHead(src, null);
                    if (split == null) { part.materials = new[] { M("Ray_ThanGi") }; continue; }
                    string mp = $"{dir}/QLVDTS_Catalog_{part.name}_MatLan.asset";
                    var exist = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
                    if (exist != null) { EditorUtility.CopySerialized(split, exist); split = exist; } else AssetDatabase.CreateAsset(split, mp);
                    part.mesh = split;
                }
                part.materials = new[] { M("Ray_ThanGi"), M("Ray_MatLan") };
                counts["Rail"] = counts.TryGetValue("Rail", out int rc) ? rc + 1 : 1;
                continue;
            }
            if (m == null) { sb.AppendLine($"  ! {part.name} ({t}): giữ nguyên"); continue; }
            part.materials = Enumerable.Repeat(m, Mathf.Max(1, part.mesh.subMeshCount)).ToArray();
            counts[t] = counts.TryGetValue(t, out int c) ? c + 1 : 1;
        }
        EditorUtility.SetDirty(cat); AssetDatabase.SaveAssets();
        foreach (var kv in counts) sb.Insert(0, $"  {kv.Key}: {kv.Value}\n");
        LastReport = "Danh mục chi tiết (Catalog.parts) đã tô màu:\n" + sb;
        Debug.Log("[BimRailColour] " + LastReport);
    }

    /// <summary>Liệt kê màu đỉnh của lưới khối / đoạn trong Catalog (để ánh xạ sang quy ước màu của shader ray kiểu mới).</summary>
    internal static void ProbeCatalogColours()
    {
        var cat = AssetDatabase.LoadAssetAtPath<RailwayBimCatalog>(CatalogPath);
        var sb = new StringBuilder();
        void One(string label, Mesh m)
        {
            if (m == null) { sb.AppendLine(label + ": không có lưới"); return; }
            var cols = m.colors32; var v = m.vertices;
            sb.AppendLine($"{label}: {m.vertexCount} đỉnh, {m.subMeshCount} phần, màu={cols.Length}");
            if (cols.Length == 0) return;
            var d = new Dictionary<string, (int n, float ymin, float ymax)>();
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i]; string k = $"{c.r},{c.g},{c.b}";
                d.TryGetValue(k, out var e); if (e.n == 0) { e.ymin = float.MaxValue; e.ymax = float.MinValue; }
                e.n++; e.ymin = Mathf.Min(e.ymin, v[i].y); e.ymax = Mathf.Max(e.ymax, v[i].y); d[k] = e;
            }
            foreach (var kv in d.OrderByDescending(x => x.Value.n).Take(14)) sb.AppendLine($"   {kv.Key}: {kv.Value.n} đỉnh, y {kv.Value.ymin:0.000}…{kv.Value.ymax:0.000}");
        }
        One("Khối " + cat.blocks[0].GetType().GetField("id")?.GetValue(cat.blocks[0]), cat.blocks[cat.blocks.Length / 2].overview);
        One("Đoạn", cat.segments[0].overview);
        LastReport = sb.ToString();
    }

    /// <summary>Lưới khối / đoạn trong Catalog: đổi màu đỉnh cũ (màu từng chi tiết của mô hình gốc) sang quy ước của shader
    /// "UTT/Railway Vertex Colour Matte" (tấm 150, bê tông 176, kẹp 38, thép 74, mạ kẽm 152, cao su 30, nhựa 50, ray 192).</summary>
    internal static void RecolourCatalogOverviews()
    {
        var cat = AssetDatabase.LoadAssetAtPath<RailwayBimCatalog>(CatalogPath);
        Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);
        var map = new Dictionary<int, Color32>
        {
            { Key(120, 120, 120), C(30, 30, 32) },      // tấm đệm ray → cao su
            { Key(200, 200, 200), C(152, 154, 158) },   // bu lông → mạ kẽm
            { Key(127, 127, 127), C(176, 175, 168) },   // khối đỡ → bê tông
            { Key(224, 223, 219), C(38, 39, 42) },      // kẹp SKL
            { Key(142, 142, 142), C(50, 50, 54) },      // chốt neo nhựa
            { Key(128, 128, 128), C(50, 50, 54) },      // tấm dẫn hướng
            { Key(131, 131, 131), C(74, 74, 77) },      // bản đế ray → thép
            { Key(69, 69, 69), C(74, 74, 77) },         // nêm ray → thép
            { Key(255, 0, 0), C(176, 175, 168) },       // gối đỡ ray → bê tông
            { Key(60, 60, 60), C(150, 150, 145) },      // nền bê tông → tấm
        };
        var done = new HashSet<Mesh>(); int meshes = 0, verts = 0;
        void Fix(Mesh m)
        {
            if (m == null || !done.Add(m)) return;
            var cols = m.colors32; var v = m.vertices; bool changed = false;
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i]; int k = Key(c.r, c.g, c.b);
                if (map.TryGetValue(k, out var n)) { n.a = c.a; cols[i] = n; changed = true; verts++; }
                else if (k == Key(192, 192, 192) && v[i].y < 0.335f) { cols[i] = C(176, 175, 168); changed = true; verts++; } // thanh ngang (cùng màu với ray) → bê tông
            }
            if (!changed) return;
            m.colors32 = cols; EditorUtility.SetDirty(m); meshes++;
        }
        foreach (var bl in cat.blocks) Fix(bl.overview);
        foreach (var sg in cat.segments) Fix(sg.overview);
        AssetDatabase.SaveAssets();
        LastReport = $"Đổi màu đỉnh {meshes} lưới khối/đoạn ({verts:N0} đỉnh).";
        Debug.Log("[BimRailColour] " + LastReport);
    }
    static int Key(int r, int g, int b) => (r << 16) | (g << 8) | b;

    /// <summary>Ảnh kiểm tra: lưới khối (trái) và mô hình chi tiết dựng từ Catalog.parts (phải) → Logs/catalog_*.png.</summary>
    internal static void CatalogShots(string dir)
    {
        var cat = AssetDatabase.LoadAssetAtPath<RailwayBimCatalog>(CatalogPath);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var bl = cat.blocks[cat.blocks.Length / 2];
        var a = new GameObject("Khoi"); a.AddComponent<MeshFilter>().sharedMesh = bl.overview; a.AddComponent<MeshRenderer>().sharedMaterials = bl.materials;
        var root = new GameObject("ChiTiet"); root.transform.position = new Vector3(3.2f, 0, 0);
        foreach (var p in cat.parts)
        {
            var g = new GameObject(p.name); g.transform.SetParent(root.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = p.mesh; g.AddComponent<MeshRenderer>().sharedMaterials = p.materials;
        }
        var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 40f; cam.nearClipPlane = 0.02f;
        var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
        var b = a.GetComponent<Renderer>().bounds; foreach (var r in root.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        var views = new (string tag, Vector3 pos, Vector3 look)[] { ("tong", b.center + new Vector3(0.3f, 3.2f, -4.2f), b.center), ("gan", root.transform.position + new Vector3(0.9f, 1.0f, 0.4f), root.transform.position + new Vector3(0.8f, 0.4f, 1.5f)) };
        foreach (var v in views)
        {
            camGo.transform.position = v.pos; camGo.transform.LookAt(v.look);
            cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "catalog_" + v.tag + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        }
        cam.targetTexture = null; Object.DestroyImmediate(rt);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); // không để lại scene tạm chưa lưu (tránh hộp thoại Save)
    }

    [MenuItem("UTT/Ray kiểu mới/3b. Tô màu mô hình chi tiết khi mở khối (Catalog)")]
    static void MenuCatalog() => ColourCatalog();

    [MenuItem("UTT/Ray kiểu mới/3. Tô màu ray chi tiết (scene Vòng đời)")]
    static void Menu() => Run(true);
}
