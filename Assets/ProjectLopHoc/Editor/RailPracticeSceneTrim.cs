using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tối ưu scene Thực hành bảo trì: bỏ các đoạn ray nằm ngoài rào chắn và thay cột / dây điện cũ (khối gộp của tuyến BIM)
/// bằng cột điện mới dùng trong scene Yên Tử – Hạ Long (Prefabs/pole.prefab), kèm dây tiếp xúc + dây treo.
/// Chạy lại được nhiều lần (xoá kết quả cũ trước khi dựng).
/// </summary>
public static class RailPracticeSceneTrim
{
    const string Scene = "Assets/ProjectLopHoc/Scenes/ThucHanhBaoTri.unity";
    const string PolePrefab = "Assets/ProjectLopHoc/Prefabs/pole.prefab";
    const string WireMat = "Assets/ProjectLopHoc/Generated/StaticRailwayMap/Materials/StaticRailway_ContactWire.mat";
    const string WireMesh = "Assets/ProjectLopHoc/Generated/RailPractice/DayDien.asset";
    const string RootName = "RailPractice_CotDien";
    const float Span = 45f;        // giống Yên Tử: 15 đốt × 3 m
    const float MastLat = 2.6f;    // khoảng cách chân cột tới tim đường (khổ giới hạn ≥ 2,5 m)

    public static string LastReport = "";

    public static void RunOnScene()
    {
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var r = new System.Text.StringBuilder();
        Apply(scene, r);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        LastReport = r.ToString();
    }

    public static void Apply(Scene scene, System.Text.StringBuilder r)
    {
        var mgr = Object.FindObjectsByType<RailPracticeManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (mgr == null) throw new System.Exception("Không thấy RailPracticeManager trong scene.");

        // 1. Ray ngoài rào chắn
        int removed = 0;
        var overview = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "BimSegmentOverview");
        if (overview != null)
        {
            foreach (Transform c in overview.transform.Cast<Transform>().ToArray())
                if (c.name.StartsWith("Z021-")) { Object.DestroyImmediate(c.gameObject); removed++; }
            if (overview.transform.childCount == 0) Object.DestroyImmediate(overview);
        }
        var zone = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Zone_021_Editable");
        int legacy = 0;
        if (zone != null)
            foreach (var n in new[] { "Track_Right", "Track_Left", "DetailedModule_Right_Z021_M001", "Catenary_SingleMasts", "Continuous_Contact_Wire_Zone" })
            {
                var t = zone.transform.Find(n);
                if (t == null) continue;
                legacy += t.GetComponentsInChildren<Transform>(true).Length;
                Object.DestroyImmediate(t.gameObject);
                r.AppendLine("  bỏ " + n);
            }
        r.AppendLine($"• Bỏ {removed} đoạn ray BIM Z021 ngoài rào (cả các đoạn đã tắt trong rào) và {legacy} đối tượng ray / cột / dây cũ.");

        // 2. Cột điện mới
        var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (old != null) Object.DestroyImmediate(old);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PolePrefab) ?? throw new System.Exception("Thiếu " + PolePrefab);
        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);

        // Hình học cột trong hệ toạ độ của prefab: hướng tay xà và điểm treo dây
        var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var rends = probe.GetComponentsInChildren<Renderer>();
        Bounds all = rends[0].bounds; foreach (var x in rends) all.Encapsulate(x.bounds);
        var dirs = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        Vector3 arm = dirs.OrderByDescending(d => Mathf.Max(Vector3.Dot(all.max, d), Vector3.Dot(all.min, d))).First();
        float reach = Mathf.Max(Vector3.Dot(all.max, arm), Vector3.Dot(all.min, arm));
        float hangY = all.max.y, hangOut = reach;
        foreach (var x in rends)
        {
            float o = Mathf.Max(Vector3.Dot(x.bounds.max, arm), Vector3.Dot(x.bounds.min, arm));
            if (o > reach * 0.7f && x.bounds.min.y < hangY) { hangY = x.bounds.min.y; hangOut = Vector3.Dot(x.bounds.center, arm); }
        }
        Object.DestroyImmediate(probe);
        r.AppendLine($"• Cột mới: cao {all.max.y:0.00} m, tay xà vươn {reach:0.00} m theo {arm}, điểm treo dây cao {hangY:0.00} m cách cột {hangOut:0.00} m.");

        Vector3 fwd = mgr.forward.normalized, right = Vector3.Cross(Vector3.up, fwd).normalized;
        float CenterLat(float s) { var c = mgr.centerPoly; return c == null || c.Length < 4 ? 0f : c[0] + s * (c[1] + s * (c[2] + s * c[3])); }
        Vector3 Tan(float s) { var c = mgr.centerPoly; float d = c == null || c.Length < 4 ? 0f : c[1] + s * (2f * c[2] + s * 3f * c[3]); return (fwd + right * d).normalized; }
        Vector3 At(float s, float lat, float y) { var n = Vector3.Cross(Vector3.up, Tan(s)).normalized; var p = mgr.origin + fwd * s + right * CenterLat(s) + n * lat; p.y = y; return p; }

        float groundY = mgr.railTopY - 0.75f;
        var offs = mgr.trackOffsets != null && mgr.trackOffsets.Length > 0 ? mgr.trackOffsets : new[] { 0f };
        float mid = offs.Average();
        int nStart = -1, nEnd = Mathf.CeilToInt(mgr.length / Span) + 1;
        var wire = new List<(List<Vector3> contact, List<Vector3> top)>();
        int poles = 0;
        foreach (float tOff in offs)
        {
            float side = offs.Length > 1 ? Mathf.Sign(tOff - mid) : 1f;
            var contact = new List<Vector3>(); var top = new List<Vector3>();
            for (int i = nStart; i <= nEnd; i++)
            {
                float s = i * Span + (mgr.length - (nEnd + nStart) * Span) * 0.5f; // căn đều quanh khu vực
                Vector3 basePos = At(s, tOff + side * MastLat, groundY);
                var n = Vector3.Cross(Vector3.up, Tan(s)).normalized;
                Vector3 toTrack = -side * n;
                // xoay để tay xà hướng vào tim đường
                Quaternion rot = Quaternion.FromToRotation(arm, toTrack);
                rot = Quaternion.LookRotation(rot * Vector3.forward, Vector3.up);
                var p = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                p.name = $"CotDien_{(side > 0 ? "P" : "T")}_{i - nStart + 1:00}";
                p.transform.SetPositionAndRotation(basePos, rot);
                foreach (var col in p.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                foreach (var rr in p.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var cap = p.AddComponent<CapsuleCollider>(); // chặn người chơi đi xuyên chân cột
                cap.radius = 0.25f; cap.height = 4f; cap.center = new Vector3(0, 2f, 0);
                cap.center = Quaternion.Inverse(rot) * Vector3.zero + new Vector3(0, 2f, 0);
                Vector3 hang = basePos + toTrack * hangOut + Vector3.up * hangY;
                contact.Add(hang); top.Add(hang + Vector3.up * 1.1f);
                poles++;
            }
            wire.Add((contact, top));
        }

        // 3. Dây tiếp xúc (thẳng), dây treo (võng) và dây treo nối – gộp 1 mesh, 1 lần vẽ
        var verts = new List<Vector3>(); var tris = new List<int>();
        foreach (var (contact, top) in wire)
            for (int k = 0; k + 1 < contact.Count; k++)
            {
                Tube(verts, tris, contact[k], contact[k + 1], 0.014f);
                const int seg = 8;
                for (int q = 0; q < seg; q++)
                {
                    Vector3 a = Sag(top[k], top[k + 1], q / (float)seg), b = Sag(top[k], top[k + 1], (q + 1) / (float)seg);
                    Tube(verts, tris, a, b, 0.011f);
                }
                for (int q = 1; q < 6; q++)
                {
                    float u = q / 6f;
                    Tube(verts, tris, Vector3.Lerp(contact[k], contact[k + 1], u), Sag(top[k], top[k + 1], u), 0.005f);
                }
            }
        var mesh = new Mesh { name = "DayDien" };
        mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        if (File.Exists(WireMesh)) AssetDatabase.DeleteAsset(WireMesh);
        AssetDatabase.CreateAsset(mesh, WireMesh);
        var wg = new GameObject("DayDien");
        wg.transform.SetParent(root.transform, false);
        wg.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = wg.AddComponent<MeshRenderer>();
        mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(WireMat);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.AppendLine($"• Đặt {poles} cột mới ({Span:0} m/cột, cách tim đường {MastLat:0.0} m) và dây điện {verts.Count:N0} đỉnh (1 lần vẽ).");
    }

    static Vector3 Sag(Vector3 a, Vector3 b, float u) => Vector3.Lerp(a, b, u) + Vector3.down * (0.75f * 4f * u * (1f - u));

    static void Tube(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float rad)
    {
        Vector3 d = (b - a).normalized;
        Vector3 x = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized * rad;
        Vector3 y = Vector3.Cross(d, x).normalized * rad;
        int o = v.Count;
        Vector3[] ring = { x, y, -x, -y };
        foreach (var p in ring) v.Add(a + p);
        foreach (var p in ring) v.Add(b + p);
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            t.Add(o + i); t.Add(o + 4 + i); t.Add(o + 4 + j);
            t.Add(o + i); t.Add(o + 4 + j); t.Add(o + j);
        }
    }

    // Ảnh kiểm tra: trong khu rào nhìn dọc tuyến, và nhìn từ trên cao
    public static void Shots(string dir)
    {
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var mgr = Object.FindObjectsByType<RailPracticeManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).First();
        Vector3 f = mgr.forward.normalized, rgt = Vector3.Cross(Vector3.up, f).normalized;
        Vector3 o = mgr.origin; float L = mgr.length;
        float mid = mgr.trackOffsets.Average();
        var go = new GameObject("TrimCam");
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60; cam.nearClipPlane = 0.05f; cam.farClipPlane = 3000;
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt;
            var shots = new (Vector3 pos, Vector3 look, string name)[]
            {
                (o + f * 6f + rgt * (mid + 0.5f) + Vector3.up * 1.7f, o + f * 40f + rgt * mid + Vector3.up * 4.5f, "trongrao"),
                (o + f * (L * 0.5f) + rgt * (mid + 2f) + Vector3.up * 1.7f, o + f * (L * 0.5f + 8f) + rgt * (mid + 6f) + Vector3.up * 5f, "satcot"),
                (o - f * 35f + rgt * (mid - 30f) + Vector3.up * 28f, o + f * (L * 0.5f) + rgt * mid, "toancanh"),
            };
            foreach (var sh in shots)
            {
                go.transform.position = sh.pos; go.transform.LookAt(sh.look);
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, $"trim_{sh.name}.png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
        }
        finally { Object.DestroyImmediate(go); }
    }
}
