using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Quy trình tự động: nâng cấp ray (scene + tuyến Yên Tử) → dựng lại scene Thực hành bảo trì → build Web vào thư mục Vuild.
/// Không cần thao tác: tạo tệp "RayPipeline.go" ở thư mục gốc dự án (nội dung: danh sách bước, ví dụ
/// "scenes,stream,practice,build"; để trống = chạy hết). Unity tự phát hiện (kể cả khi cửa sổ không được chọn) và chạy.
/// Tiến độ ghi vào Logs/RayPipeline_status.txt.
/// </summary>
[InitializeOnLoad]
public static class RayPipeline
{
    const string TriggerName = "RayPipeline.go";
    const string AllSteps = "scenes,stream,practice,build";
    static double next;
    static bool running;
    static double runStarted;

    static string Root => Path.GetDirectoryName(Application.dataPath);
    static string StatusPath => Path.Combine(Root, "Logs", "RayPipeline_status.txt");

    static RayPipeline()
    {
        EditorApplication.update += Poll;
        // Ghi lỗi biên dịch ra tệp để kiểm tra từ xa.
        UnityEditor.Compilation.CompilationPipeline.compilationStarted += _ =>
        {
            try { File.WriteAllText(Path.Combine(Root, "Logs", "compile_errors.txt"), $"[{DateTime.Now:HH:mm:ss}] bắt đầu biên dịch\n"); } catch { }
        };
        UnityEditor.Compilation.CompilationPipeline.assemblyCompilationFinished += (asm, msgs) =>
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                foreach (var m in msgs)
                    if (m.type == UnityEditor.Compilation.CompilerMessageType.Error)
                        sb.AppendLine($"{Path.GetFileName(asm)}: {m.file}({m.line}): {m.message}");
                File.AppendAllText(Path.Combine(Root, "Logs", "compile_errors.txt"),
                    $"[{DateTime.Now:HH:mm:ss}] {Path.GetFileName(asm)}: {(sb.Length == 0 ? "OK" : "LỖI")}\n{sb}");
            }
            catch { }
        };
    }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        if (running) { if (EditorApplication.timeSinceStartup - runStarted < 3600) return; running = false; }
        next = EditorApplication.timeSinceStartup + 2.0;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
        // "RayPipeline.refresh": nạp lại tài nguyên / biên dịch script mà không cần chọn cửa sổ Unity.
        string rf = Path.Combine(Root, "RayPipeline.refresh");
        if (File.Exists(rf))
        {
            try { File.Delete(rf); } catch { }
            AssetDatabase.Refresh();
            return;
        }
        string trig = Path.Combine(Root, TriggerName);
        if (!File.Exists(trig)) trig = Path.Combine(Root, "RayPipeline.after"); // chỉ bản mới đọc tệp này
        if (!File.Exists(trig)) return;
        string steps;
        try { steps = File.ReadAllText(trig).Trim(); File.Delete(trig); }
        catch { return; }
        // Chạy ngay trong vòng update (không dùng delayCall: có thể bị mất khi Unity nạp lại script).
        running = true;
        Run(string.IsNullOrEmpty(steps) ? AllSteps : steps);
    }

    [MenuItem("UTT/Ray kiểu mới/Chạy hết (nâng cấp + dựng Thực hành + build web)")]
    static void RunAllMenu() { running = true; Run(AllSteps); }

    static void Log(string s)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StatusPath));
            File.AppendAllText(StatusPath, $"[{DateTime.Now:HH:mm:ss}] {s}\n");
        }
        catch { }
        Debug.Log("[RayPipeline] " + s);
    }

    static void Run(string steps)
    {
        runStarted = EditorApplication.timeSinceStartup;
        try { File.WriteAllText(StatusPath, ""); } catch { }
        Log("BẮT ĐẦU: " + steps);
        RailTrackUpgrade.Silent = true;
        RailPracticeSceneBuilder.Silent = true;
        try
        {
            foreach (var raw in steps.Split(','))
            {
                string step = raw.Trim().ToLowerInvariant();
                if (step.Length == 0) continue;
                Log("→ bước " + step);
                switch (step)
                {
                    case "scenes":
                        RailTrackUpgrade.UpgradeScenes();
                        Log("xong scenes:\n" + RailTrackUpgrade.LastReport);
                        break;
                    case "stream":
                        RailTrackUpgrade.UpgradeStreaming();
                        Log("xong stream:\n" + RailTrackUpgrade.LastReport);
                        break;
                    case "practice":
                        RailPracticeSceneBuilder.Build();
                        Log("xong practice:\n" + RailPracticeSceneBuilder.LastReport);
                        break;
                    case "build":
                        BuildWeb();
                        break;
                    case "shadercheck":
                    {
                        var sh = Shader.Find("UTT/Railway Vertex Colour Matte");
                        if (sh == null) { Log("shader: không tìm thấy"); break; }
                        var msgs = ShaderUtil.GetShaderMessages(sh);
                        Log($"shader: lỗi={ShaderUtil.ShaderHasError(sh)}, thông báo={msgs.Length}");
                        foreach (var m in msgs) Log($"  [{m.severity}] {m.message} (dòng {m.line}, {m.platform})");
                        if (ShaderUtil.ShaderHasError(sh)) throw new Exception("Shader lỗi");
                        break;
                    }
                    case "restore":
                        RailTrackUpgrade.RestoreStreaming();
                        Log("xong restore: " + RailTrackUpgrade.LastReport);
                        break;
                    case "probe":
                        Probe("Assets/ProjectLopHoc/Scenes/QuanLyVongDoiTaiSan.unity");
                        break;
                    case "playtest":
                        RayPlaytest.Begin();
                        Log("playtest: đang chạy trong Play mode, kết quả ở Logs/RayPlaytest.txt");
                        return; // Play mode bắt đầu: dừng các bước sau
                    case "snapbridge":
                        SnapObject("Assets/ProjectLopHoc/Generated/RuntimeZones/Zone_018.unity", "FixedInfrastructure_Bridge", "cau");
                        break;
                    case "trim":
                        RailPracticeSceneTrim.RunOnScene();
                        Log("xong trim:\n" + RailPracticeSceneTrim.LastReport);
                        RailPracticeSceneTrim.Shots(Path.Combine(Root, "Logs"));
                        Log("ảnh: Logs/trim_*.png");
                        break;
                    case "bimprobe":
                    case "bimcolor":
                        BimRailColour.Run(step == "bimcolor");
                        Log(BimRailColour.LastReport);
                        break;
                    case "zones":
                        RailTrackUpgrade.UpgradeZonePrefabs();
                        Log("xong zones:\n" + RailTrackUpgrade.LastReport);
                        break;
                    case "bimcatalog":
                        BimRailColour.ColourCatalog();
                        Log(BimRailColour.LastReport);
                        break;
                    case "catrecolour":
                        BimRailColour.RecolourCatalogOverviews();
                        Log(BimRailColour.LastReport);
                        break;
                    case "catshot":
                        BimRailColour.CatalogShots(Path.Combine(Root, "Logs"));
                        Log("ảnh: Logs/catalog_*.png");
                        break;
                    case "catprobe":
                        BimRailColour.ProbeCatalogColours();
                        Log(BimRailColour.LastReport);
                        break;
                    case "zoneshot":
                        BimRailColour.ZoneShots(Path.Combine(Root, "Logs"), "Zone_012");
                        Log("ảnh: Logs/zoneray_*.png");
                        break;
                    case "bimshot":
                        BimRailColour.Shots(Path.Combine(Root, "Logs"));
                        Log("ảnh: Logs/bimray_*.png");
                        break;
                    case "snapends":
                        SnapEnds();
                        break;
                    case "snap":
                        Snap("Assets/ProjectLopHoc/Scenes/QuanLyVongDoiTaiSan.unity", "Z021-TR-S00", "vongdoi");
                        Snap("Assets/ProjectLopHoc/Scenes/ThucHanhBaoTri.unity", "RailPractice_Track", "thuchanh");
                        break;
                    default:
                        Log("bỏ qua bước lạ: " + step);
                        break;
                }
            }
            Log("HOÀN TẤT");
        }
        catch (Exception ex)
        {
            Log("LỖI: " + ex);
        }
        finally
        {
            RailTrackUpgrade.Silent = false;
            RailPracticeSceneBuilder.Silent = false;
            EditorUtility.ClearProgressBar();
            running = false;
        }
    }

    /// <summary>Mở scene, đặt camera nhìn dọc đường ray tại đối tượng có tên bắt đầu bằng 'near', lưu ảnh PNG vào Logs/.</summary>
    static void Snap(string scenePath, string near, string tag)
    {
        if (!File.Exists(scenePath)) { Log("snap: thiếu " + scenePath); return; }
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        Renderer target = null;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                if (r.name.StartsWith(near) || (r.transform.parent != null && r.transform.parent.name.StartsWith(near))) { target = r; break; }
        if (target == null) { Log("snap: không thấy " + near); return; }
        var b = target.bounds;
        // trục dọc = cạnh dài nhất của khung bao trên mặt phẳng ngang
        Vector3 along = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
        var go = new GameObject("SnapCam");
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 55; cam.nearClipPlane = 0.05f; cam.farClipPlane = 3000;
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            var shots = new (Vector3 pos, Vector3 look, string name)[]
            {
                (b.center - along * 6f + Vector3.up * 1.7f + Vector3.Cross(Vector3.up, along) * 1.2f, b.center + along * 4f + Vector3.down * 0.2f, "gan"),
                (b.center - along * 1.2f + Vector3.up * 0.9f + Vector3.Cross(Vector3.up, along) * 1.6f, b.center + Vector3.down * 0.0f, "satday"),
                (b.center - along * 40f + Vector3.up * 4f, b.center + along * 60f, "xa"),
                (b.center + Vector3.up * 6f + along * 0.01f, b.center, "tren"),
            };
            foreach (var sh in shots)
            {
                cam.orthographic = sh.name == "tren"; cam.orthographicSize = 2.2f;
                go.transform.position = sh.pos;
                go.transform.LookAt(sh.look);
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                string path = Path.Combine(Root, "Logs", $"snap_{tag}_{sh.name}.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                Log("snap: " + path);
            }
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    static void Probe(string scenePath)
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        var sb = new System.Text.StringBuilder();
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                if (r.transform.Find("ChiTietRay") != null) list.Add(r);
        foreach (var r in list)
        {
            var b = r.bounds; string path = r.name; var t = r.transform.parent; while (t != null) { path = t.name + "/" + path; t = t.parent; }
            sb.AppendLine($"{path} act={r.gameObject.activeInHierarchy} en={r.enabled} c=({b.center.x:0.0},{b.center.y:0.00},{b.center.z:0.0}) s=({b.size.x:0.0},{b.size.z:0.0})");
        }
        int ov = 0;
        for (int i = 0; i < list.Count; i++)
            for (int j = i + 1; j < list.Count; j++)
            {
                var a = list[i].bounds; var c = list[j].bounds;
                if (!a.Intersects(c)) continue;
                var mn = Vector3.Max(a.min, c.min); var mx = Vector3.Min(a.max, c.max);
                float vol = Mathf.Max(0, mx.x - mn.x) * Mathf.Max(0, mx.z - mn.z);
                float small = Mathf.Min(a.size.x * a.size.z, c.size.x * c.size.z);
                if (vol > 0.3f * small) { ov++; if (ov < 30) sb.AppendLine($"CHỒNG: {list[i].name} ~ {list[j].name}"); }
            }
        sb.AppendLine("tổng chồng lấn: " + ov);
        File.WriteAllText(Path.Combine(Root, "Logs", "RayPipeline_probe.txt"), sb.ToString());
        Log("probe: " + list.Count + " đối tượng, chồng " + ov);
    }

    /// <summary>Ảnh nhìn về 2 đầu khu vực Thực hành (tầm mắt người đứng) để kiểm tra hàng rào che.</summary>
    static void SnapEnds()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/ProjectLopHoc/Scenes/ThucHanhBaoTri.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
        var mgr = UnityEngine.Object.FindFirstObjectByType<RailPracticeManager>();
        if (mgr == null) { Log("snapends: không có RailPracticeManager"); return; }
        Vector3 f = mgr.forward; f.y = 0; f.Normalize();
        Vector3 r = Vector3.Cross(Vector3.up, f);
        float eye = mgr.origin.y + 1.6f;
        Vector3 P(float s, float lat) { var p = mgr.origin + f * s + r * (lat + mgr.centerPoly[0]); p.y = eye; return p; }
        float zc = mgr.zoneCenterLat, zh = mgr.zoneHalfWidth - 1f;
        var shots = new (Vector3 pos, Vector3 look, string name)[]
        {
            (P(mgr.length - 12f, zc), P(mgr.length + 10f, zc) + Vector3.down * 1.2f, "cuoi_giua"),
            (P(mgr.length - 6f, zc - zh), P(mgr.length + 10f, zc + zh), "cuoi_canh1"),
            (P(mgr.length - 6f, zc + zh), P(mgr.length + 10f, zc - zh), "cuoi_canh2"),
            (P(12f, zc), P(-10f, zc) + Vector3.down * 1.2f, "dau_giua"),
            (P(6f, zc - zh), P(-10f, zc + zh), "dau_canh1"),
            (P(6f, zc + zh), P(-10f, zc - zh), "dau_canh2"),
        };
        var go = new GameObject("SnapCam");
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60; cam.nearClipPlane = 0.05f; cam.farClipPlane = 3000;
            var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
            foreach (var sh in shots)
            {
                go.transform.position = sh.pos; go.transform.LookAt(sh.look);
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(Root, "Logs", $"snapend_{sh.name}.png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            Log("snapends: xong");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    /// <summary>Ảnh nhìn dọc một đối tượng lớn (vd. cầu) từ trên mặt của nó.</summary>
    static void SnapObject(string scenePath, string name, string tag)
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        GameObject target = null;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (target == null && t.name == name) target = t.gameObject;
        if (target == null) { Log("snapobj: không thấy " + name); return; }
        var rs = target.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Log("snapobj: không có renderer"); return; }
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        Vector3 along = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
        // điểm cao nhất của mặt cầu gần tâm
        Vector3 top = b.center + Vector3.up * (b.extents.y + 5f);
        if (Physics.Raycast(top + Vector3.up * 20f, Vector3.down, out var hit, 200f)) top = hit.point;
        var go = new GameObject("SnapCam");
        try
        {
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60; cam.nearClipPlane = 0.05f; cam.farClipPlane = 3000;
            var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
            var shots = new (Vector3 pos, Vector3 look, string n)[]
            {
                (top + Vector3.up * 2.2f - along * 10f, top + along * 30f, "doc"),
                (top + Vector3.up * 40f - along * 60f + Vector3.Cross(Vector3.up, along) * 40f, top, "toan"),
            };
            foreach (var sh in shots)
            {
                go.transform.position = sh.pos; go.transform.LookAt(sh.look); cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(Root, "Logs", $"snap_{tag}_{sh.n}.png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            Log($"snapobj {tag}: {rs.Length} renderer, khung {b.size}, mặt trên y={top.y:0.0}");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    static void BuildWeb()
    {
        string outDir = Path.Combine(Root, "Vuild");
        BuildReport r;
        var profile = UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile();
        if (profile != null)
        {
            Log("build với profile: " + profile.name);
            r = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
            {
                buildProfile = profile,
                locationPathName = outDir,
                options = BuildOptions.None,
            });
        }
        else
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) list.Add(s.path);
            r = BuildPipeline.BuildPlayer(list.ToArray(), outDir, BuildTarget.WebGL, BuildOptions.None);
        }
        var sum = r.summary;
        Log($"build: {sum.result}, {sum.totalSize / 1048576.0:0} MB, {sum.totalTime:hh\\:mm\\:ss}, lỗi {sum.totalErrors}, cảnh báo {sum.totalWarnings}");
        if (sum.result != BuildResult.Succeeded) throw new Exception("Build web không thành công: " + sum.result);
    }
}
