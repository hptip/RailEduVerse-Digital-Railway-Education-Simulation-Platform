using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Chạy thử tự động scene Thực hành bảo trì trong Play mode: gọi lần lượt các chế độ, giả lập thao tác đúng/sai,
/// kiểm tra bảng nhiệm vụ, bảng chọn lỗi, bảng kết quả, đốc công, sổ tay, bài được giao, dụng cụ;
/// chụp ảnh các bảng và các lỗi trên ray (Logs/rp_*.png); ghi kết quả và mọi lỗi Console vào Logs/RayPlaytest.txt,
/// rồi tự thoát Play mode. Bắt đầu bằng bước "playtest" của RayPipeline.
/// PlayerPrefs bài thực hành ghi (điểm cao nhất, đề được giao) được trả lại như cũ sau khi chạy.
/// </summary>
[InitializeOnLoad]
public static class RayPlaytest
{
    const string ActiveKey = "RayPlaytest.Active";
    const string ScenePath = "Assets/ProjectLopHoc/Scenes/ThucHanhBaoTri.unity";
    static double t0;
    static bool started;
    static readonly StringBuilder errors = new StringBuilder();
    static int errorCount, okCount, failCount;
    static Dictionary<string, object> prefs;

    static string Root => Path.GetDirectoryName(Application.dataPath);
    static string OutPath => Path.Combine(Root, "Logs", "RayPlaytest.txt");

    static RayPlaytest()
    {
        if (SessionState.GetBool(ActiveKey, false) && EditorApplication.isPlayingOrWillChangePlaymode) Hook();
        EditorApplication.playModeStateChanged += st =>
        {
            if (st == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false)) Hook();
        };
    }

    internal static void Begin()
    {
        EditorSceneManager.SaveOpenScenes();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        File.WriteAllText(OutPath, $"[{DateTime.Now:HH:mm:ss}] Bắt đầu chạy thử (vào Play mode)\n");
        SessionState.SetBool(ActiveKey, true);
        EditorApplication.isPlaying = true;
    }

    static void Hook()
    {
        if (started) return;
        started = true;
        t0 = EditorApplication.timeSinceStartup;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
    }

    static void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errorCount++;
        if (errorCount <= 40) errors.AppendLine($"  [{type}] {msg.Split('\n')[0]}  @ {stack?.Split('\n')[0]}");
    }

    static void W(string s)
    {
        try { File.AppendAllText(OutPath, $"[{DateTime.Now:HH:mm:ss}] {s}\n"); } catch { }
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (EditorApplication.timeSinceStartup - t0 < 10.0) return; // chờ scene khởi động
        EditorApplication.update -= Tick;
        try { RunTests(); }
        catch (Exception ex) { W("LỖI KIỂM THỬ: " + ex); failCount++; }
        if (mgr != null) { shot = 0; shotFrame = 0; EditorApplication.update += Shots; return; }
        Finish();
    }

    static void Finish()
    {
        RailPracticeManager.SkipToolAnimation = false;
        if (prefs != null) RestorePrefs(prefs);
        W($"Tổng: {okCount} ĐẠT, {failCount} LỖI · Lỗi/ngoại lệ trong Console khi chạy: {errorCount}");
        if (errors.Length > 0) W("\n" + errors);
        W("KẾT THÚC");
        Application.logMessageReceived -= OnLog;
        SessionState.SetBool(ActiveKey, false);
        EditorApplication.isPlaying = false;
    }

    // ------------------------------------------------------------------
    const BindingFlags BF = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static RailPracticeManager mgr;
    static object Call(string name, params object[] a)
    {
        foreach (var m in typeof(RailPracticeManager).GetMethods(BF))
            if (m.Name == name && m.GetParameters().Length == a.Length) return m.Invoke(mgr, a);
        throw new Exception("Không có hàm " + name);
    }
    static object Get(string f) => typeof(RailPracticeManager).GetField(f, BF).GetValue(mgr);
    static void Set(string f, object v) => typeof(RailPracticeManager).GetField(f, BF).SetValue(mgr, v);
    static object F(object o, string f) => o.GetType().GetField(f, BF).GetValue(o);
    static IList Defects => (IList)Get("_defects");
    static GameObject GO(string f) => Get(f) as GameObject;
    static string Txt(string f) => ((TMPro.TMP_Text)Get(f)).text;

    static void Pick(object d)
    {
        Set("_pickPart", F(d, "part"));
        Set("_pickPoint", (Vector3)F(d, "point"));
        Set("_pickOpen", true);
    }

    // Ghi một hư hỏng vào hồ sơ theo đúng quy trình: kiểm tra bằng dụng cụ → chụp ảnh → xác nhận loại → mức độ, đề xuất → lưu
    static void Survey(object d, RailPracticeManager.Defect type, bool measure = true, bool photo = true)
    {
        Pick(d); Call("OpenPick", F(d, "part"));
        var ev = (int[])typeof(RailPracticeManager).GetField("EvidenceTool", BF).GetValue(null);
        if (measure) Call("UseTool", ev[(int)type]);
        if (photo) Call("TakeDetailPhoto");
        Call("OpenTypeChoice");
        Call("ChooseDefect", type);
        int sev = (int)typeof(RailPracticeManager).GetMethod("TrueSev", BF).Invoke(null, new[] { d });
        Set("_pendingSev", sev); Set("_pendingProp", (int)type);
        Call("SaveRecord");
    }

    static void Check(bool ok, string what)
    {
        if (ok) okCount++; else failCount++;
        W((ok ? "  ĐẠT   " : "  LỖI   ") + what);
    }

    // PlayerPrefs mà bài thực hành ghi: chạy thử xong trả lại như cũ.
    static Dictionary<string, object> SnapshotPrefs()
    {
        var d = new Dictionary<string, object>();
        foreach (var k in PrefKeys())
            d[k] = !PlayerPrefs.HasKey(k) ? null : k.EndsWith("assignment") ? (object)PlayerPrefs.GetString(k) : PlayerPrefs.GetInt(k);
        return d;
    }

    static void RestorePrefs(Dictionary<string, object> d)
    {
        foreach (var kv in d)
        {
            if (kv.Value == null) PlayerPrefs.DeleteKey(kv.Key);
            else if (kv.Value is string str) PlayerPrefs.SetString(kv.Key, str);
            else PlayerPrefs.SetInt(kv.Key, (int)kv.Value);
        }
        PlayerPrefs.Save();
    }

    static IEnumerable<string> PrefKeys()
    {
        string user = string.IsNullOrEmpty(UttSession.Username) ? "guest" : UttSession.Username;
        for (int m = 1; m <= 5; m++) { yield return $"utt.rp.{user}.best{m}"; yield return $"utt.rp.{user}.n{m}"; }
        yield return "utt.rp.assignment";
    }

    static void RunTests()
    {
        mgr = RailPracticeManager.Instance;
        if (mgr == null) { W("Không tìm thấy RailPracticeManager trong scene."); failCount++; return; }
        W($"Có RailPracticeManager, {mgr.modules.Length} module.");
        prefs = SnapshotPrefs();
        RailPracticeManager.SkipToolAnimation = true;
        RunUiTests();
        RunCoreTests();
        RunExtraTests();
    }

    // ---------------- Giao diện, điều khiển ----------------
    static void RunUiTests()
    {
        W("— Giao diện và điều khiển —");
        string src = File.ReadAllText(Path.Combine(Root, "Assets/ProjectLopHoc/Scripts/RailPractice/RailPracticeManager.cs")) +
                     File.ReadAllText(Path.Combine(Root, "Assets/ProjectLopHoc/Scripts/RailPractice/RailPracticeExtras.cs"));
        foreach (var k in new[] { "mKey", "kKey", "rKey", "iKey", "qKey", "oKey", "jKey" })
            Check(!src.Contains("kb." + k), $"Bài thực hành không bắt phím {k.Substring(0, 1).ToUpper()} (chỉ còn chuột trái, N, Esc, Enter)");

        Check((bool)Get("_menuOpen"), "Vào scene: bảng nhiệm vụ mở sẵn");
        Check(RailPracticeManager.UiOpen, "Bảng đang mở được báo cho UttWebView (để hiện chuột, ẩn bảng phím)");
        Check(!(bool)Get("_guideOpen"), "Không có bảng hướng dẫn tự bật che màn hình");
        string board = Txt("_menuText");
        Check(board.Contains("Bảng nhiệm vụ") && board.Contains("Esc") && board.Contains("Enter"), "Bảng nhiệm vụ ghi rõ cách điều khiển");
        var acts = (IList)Get("_boardActions");
        Check(acts.Count == 8, $"Cột thao tác có {acts.Count} nút");
        var first = acts[0]; var label = (TMPro.TMP_Text)F(first, "Item2");
        Check(label.text.Contains("Bắt đầu"), $"Nút cam khi chưa nhận bài: \"{Strip(label.text)}\"");

        foreach (var name in new[] { "_pickPanel", "_repairPanel", "_menuPanel", "_resultPanel" })
        {
            var rt = (RectTransform)GO(name).transform;
            Check(rt.anchorMin == new Vector2(0.5f, 0.5f), $"{name} nằm giữa màn hình (không bị bảng phím bên phải che)");
        }
        int btns = GO("_pickPanel").GetComponentsInChildren<UnityEngine.UI.Button>(true).Length;
        Check(btns == 11, $"Bảng chọn lỗi có đủ 8 loại + Bình thường + Sổ tay + Đóng ({btns} nút)");
        var b0 = GO("_pickPanel").GetComponentsInChildren<UnityEngine.UI.Button>(true)[0];
        Check(((RectTransform)b0.transform).sizeDelta.y >= 56f, "Nút chọn lỗi đủ to để bấm (cả bằng tia VR)");

        // Enter trên bảng nhiệm vụ = bắt đầu bài gợi ý
        Call("BoardPrimary");
        Check(!(bool)Get("_menuOpen") && Defects.Count > 0, $"Enter trên bảng nhiệm vụ bắt đầu bài gợi ý ({Defects.Count} lỗi)");
        Check(GO("_stepPanel").activeSelf, "Bảng bước bên trái hiện khi đang làm");
    }

    static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");

    // ---------------- Luồng chơi ----------------
    static void RunCoreTests()
    {
        W("— Luồng chơi —");
        Call("StartMode", 1);
        Check(Defects.Count == 8, $"Khảo sát HD: 8 lỗi mẫu (thực tế {Defects.Count})");
        var d0 = Defects[0];
        Check((RailPracticeManager.Defect)F(d0, "type") == RailPracticeManager.Defect.MissingClip, "Bước 1 là Mất kẹp SKL");
        Check(((IList)F(d0, "spawned")).Count >= 2, "Mất kẹp có dấu vết nhìn thấy được (vệt gỉ + lỗ vít trống)");
        // Bấm vào chỗ có lỗi (kể cả chỗ chi tiết đã mất, chỉ còn bản đệm / lỗ vít) phải nhận đúng chi tiết lỗi
        foreach (var d in Defects)
        {
            Vector3 pt = (Vector3)F(d, "point");
            var t = (RailPracticeManager.Defect)F(d, "type");
            foreach (var off in new[] { Vector3.zero, Vector3.down * 0.03f, mgr.forward * 0.06f, -mgr.forward * 0.06f, Vector3.Cross(Vector3.up, mgr.forward) * 0.05f })
            {
                object[] args = { pt + off, null };
                bool ok = (bool)typeof(RailPracticeManager).GetMethod("ResolvePart", BF).Invoke(mgr, args);
                bool match = ok && (bool)typeof(RailPracticeManager).GetMethod("Matches", BF).Invoke(null, new[] { d, args[1] });
                if (!match) { Check(false, $"Bấm gần lỗi {t} lệch {off} không nhận đúng chi tiết"); goto nextDefect; }
            }
            Check(true, $"Bấm vào chỗ lỗi {t} (và lệch 3–6 cm) nhận đúng chi tiết có lỗi");
            nextDefect:;
        }
        // bấm vào chi tiết: mở bảng chọn lỗi ở giữa màn hình
        Check(GO("_briefPanel").activeSelf && Txt("_briefText").Contains("Phạm vi"), "Bắt đầu khảo sát: hiện phiếu giao nhiệm vụ (phạm vi, trình tự)");
        GO("_briefPanel").SetActive(false);
        Pick(d0); Call("OpenPick", F(d0, "part"));
        Check(GO("_inspectPanel").activeSelf && Txt("_inspectTitle").Contains("Kiểm tra chi tiết") && !GO("_pickPanel").activeSelf,
            "Bấm vào cụm kẹp: mở bảng KIỂM TRA (không tự xác nhận hư hỏng)");
        Check(!((UnityEngine.UI.Button)Get("_confirmBtn")).interactable, "Chưa đo: nút Xác nhận hư hỏng bị khoá");
        Call("OpenTypeChoice");
        Check(!GO("_pickPanel").activeSelf, "Chưa đo thì không mở được bước xác nhận");
        Call("UseTool", 0);
        Check(((UnityEngine.UI.Button)Get("_confirmBtn")).interactable && Txt("_inspectLog").Contains("KHÔNG ĐẠT"), "Quan sát chỗ mất kẹp: kết quả KHÔNG ĐẠT, mở khoá xác nhận");
        Call("UseTool", 1);
        Check(Txt("_inspectLog").Contains("bu lông"), "Dùng sai dụng cụ (cờ lê lực cho kẹp): có giải thích");
        Call("ClosePick");
        // chi tiết bình thường: đo ra đạt
        var normalBolt = Activator.CreateInstance(F(d0, "part").GetType());
        foreach (var d in Defects) { if ((RailPracticeManager.Defect)F(d, "type") == RailPracticeManager.Defect.LooseBolt) { normalBolt = F(d, "part"); break; } }
        string loose = (string)Call("Measure", 1, normalBolt);
        Check(loose.Contains("KHÔNG ĐẠT") && loose.Contains("N·m"), "Cờ lê lực trên bu lông lỏng: mô-men dưới yêu cầu");
        int guard = 0;
        while (Call("CurrentStep") != null && guard++ < 20)
        {
            var cur = Call("CurrentStep");
            var type = (RailPracticeManager.Defect)F(cur, "type");
            int before = (int)Get("_step");
            Pick(cur); Call("ChooseDefect", (RailPracticeManager.Defect)(((int)type + 1) % 8));
            Check((int)Get("_step") == before, $"  chọn sai loại ở bước {before + 1} không qua bước");
            Call("ClosePick");
            Survey(cur, type);
            if ((int)Get("_step") == before) { Check(false, $"  bước {before + 1}: làm đúng quy trình mà không qua bước"); break; }
        }
        Check((int)Get("_step") == 8, $"Khảo sát HD: hoàn thành 8/8 bước");

        Call("StartMode", 3);
        guard = 0;
        while (Call("CurrentStep") != null && guard++ < 20)
        {
            var cur = Call("CurrentStep");
            Pick(cur); Call("ChooseRepair", (int)(RailPracticeManager.Defect)F(cur, "type") + 1);
            if (guard == 1)
            {
                var proc = Get("_proc");
                Check(proc != null && GO("_procPanel").activeSelf && !(bool)F(cur, "repaired"), "Chọn đúng biện pháp: mở Quy trình xử lý, chi tiết CHƯA được sửa ngay");
                proc.GetType().GetField("idx").SetValue(proc, 1); Call("EnterStep");
                Call("OpenPrep"); Call("ConfirmPrep");
                Check((int)F(proc, "errors") == 1 && (int)F(proc, "idx") == 1, "Chuẩn bị thiếu dụng cụ: báo thiếu, tính thao tác sai, chưa qua bước");
                Check(Txt("_procText").Contains("Quy trình xử lý") && Txt("_procText").Contains("Chuẩn bị"), "Bảng quy trình liệt kê các bước");
            }
            // Làm từng bước; bước "kiểm tra lại" đi đúng đường người dùng: bấm chi tiết → bảng kiểm tra → dụng cụ
            int g2 = 0;
            while (Get("_proc") != null && g2++ < 40)
            {
                var pr = Get("_proc"); var stp = pr.GetType().GetProperty("Cur").GetValue(pr);
                if (stp == null) break;
                string kind = F(stp, "kind").ToString();
                if (kind != "Verify") { Call("ProcSimulateStep"); continue; }
                int idx0 = (int)F(pr, "idx");
                var rec = F(pr, "rec");
                if (guard == 2)
                {
                    // tình huống người dùng gặp: huỷ quy trình ở bước kiểm tra lại → bài hướng dẫn không được kẹt
                    int stepBefore = (int)Get("_step");
                    Call("CancelProcedure", true);
                    Check(Get("_proc") == null && (int)Get("_step") == stepBefore + 1, "  Huỷ ở bước kiểm tra lại: kết thúc quy trình, bài hướng dẫn qua bước (không kẹt mũi tên)");
                    break;
                }
                Call("ClosePick"); Pick(rec); Set("_pickOpen", false); Call("OpenPick", F(rec, "part"));
                Check(GO("_inspectPanel").activeSelf, $"  Kiểm tra lại ({F(rec, "type")}): bấm chi tiết mở bảng kiểm tra");
                Call("UseTool", (int)F(stp, "tool"));
                bool moved = Get("_proc") == null || (int)F(pr, "idx") != idx0;
                Check(moved, $"  Kiểm tra lại ({F(rec, "type")}): dùng đúng dụng cụ → qua bước");
                if (!moved) { Call("ProcSimulateAll"); break; }
            }
        }
        int repaired = 0; foreach (var d in Defects) if ((bool)F(d, "repaired")) repaired++;
        Check(repaired == 8, $"Bảo trì HD: sửa đủ 8/8 lỗi");
        int leftover = 0; foreach (var d in Defects) leftover += ((IList)F(d, "spawned")).Count;
        Check(leftover == 0, "Sửa xong không còn sót dấu vết lỗi trên đường");

        var counts = new List<int>();
        var seen = new HashSet<string>();
        for (int r = 0; r < 12; r++)
        {
            Call("StartMode", 2);
            counts.Add(Defects.Count);
            foreach (var d in Defects) seen.Add($"{F(d, "type")}:{F(d, "variant")}");
        }
        Check(counts.TrueForAll(c => c >= 5 && c <= 8), $"Khảo sát NN: số lỗi mỗi lượt 5–8 ({string.Join(",", counts)})");
        W($"  Đã gặp {seen.Count}/25 dạng lỗi qua 12 lượt.");

        Call("StartMode", 2);
        int n = Defects.Count;
        for (int i = 0; i < n - 1; i++)
        {
            var d = Defects[i];
            var type = (RailPracticeManager.Defect)F(d, "type");
            Survey(d, i == 0 ? (RailPracticeManager.Defect)(((int)type + 1) % 8) : type, true, i != 1);
        }
        Call("TakeWidePhoto");
        Check(((IList)Get("_widePhotos")).Count == 1, "Chụp ảnh tổng thể (P) từ môi trường 3D");
        Check(((IList)Get("_marks")).Count == n - 1, $"Hồ sơ có {n - 1} mục hư hỏng");
        Call("ShowMenu", true);
        var acts = (IList)Get("_boardActions");
        Check(Strip(((TMPro.TMP_Text)F(acts[0], "Item2")).text).Contains("Hồ sơ khảo sát"), "Đang khảo sát: nút cam là Hồ sơ khảo sát");
        Call("BoardPrimary");
        Check(GO("_dossierPanel").activeSelf && Txt("_dossierText").Contains("ảnh tổng thể") && ((RawImage)Get("_dossierPhoto")).texture != null,
            "Hồ sơ khảo sát: danh sách mục, ảnh chi tiết của mục đang chọn");
        Call("SubmitDossier");
        Check((bool)Get("_haveReport") && GO("_resultPanel").activeSelf, "Nộp phiếu từ bảng nhiệm vụ: có phiếu báo cáo, hiện bảng kết quả");
        Check(Strip(((TMPro.TMP_Text)F(Get("_resPrimary"), "Item2")).text).Contains("Sang bảo trì"), "Bảng kết quả có nút đi tiếp: Sang bảo trì theo phiếu");
        Check(Txt("_resultText").Contains("căn cứ đo") && Txt("_resultText").Contains("thiếu ảnh"), "Kết quả chấm từng tiêu chí: căn cứ đo, mức độ, đề xuất, ảnh");
        Check(PlayerPrefs.HasKey("utt.rp." + (string)typeof(RailPracticeManager).GetProperty("UserKey", BF).GetValue(null) + ".last_dossier"), "Hồ sơ khảo sát được lưu trên máy");
        Call("ResultPrimary");
        Check(Convert.ToInt32(Get("_phase")) == 1 && !GO("_resultPanel").activeSelf, "Enter trên bảng kết quả: vào Bảo trì theo phiếu");

        var e0 = Defects[0];
        Pick(e0); Call("ChooseRepair", ((int)(RailPracticeManager.Defect)F(e0, "type") + 1) % 8 + 1);
        Check((int)Get("_repairWrong") == 1, "Biện pháp sai bị tính 1 lần");
        foreach (var d in Defects) { Pick(d); Call("ChooseRepair", (int)(RailPracticeManager.Defect)F(d, "type") + 1); Call("ProcSimulateAll"); }
        Check(Get("_proc") == null, "Mọi quy trình bảo trì hoàn tất đúng trình tự");
        repaired = 0; foreach (var d in Defects) if ((bool)F(d, "repaired")) repaired++;
        Check(repaired == n, $"Bảo trì theo phiếu: sửa được {repaired}/{n} lỗi (kể cả lỗi bỏ sót)");
        Call("ShowMenu", true);
        Call("BoardPrimary");
        Check((bool)Get("_repairDone"), $"Nghiệm thu từ bảng nhiệm vụ, điểm {Get("_repairScore")}");
        Call("ShowResult", false);
        Call("ResultPrimary");
        Check(Convert.ToInt32(Get("_phase")) == 0 && Defects.Count >= 5, "Sau nghiệm thu: nút cam mở lượt khảo sát mới");
    }

    // ---------------- Phần mở rộng ----------------
    static void RunExtraTests()
    {
        W("— Đốc công, sổ tay, bài được giao, dụng cụ —");
        var worker = ((GameObject)Get("_npc"))?.transform.Find("Than/OldWorker");
        Check(worker != null, "Đã nạp OldWorker từ GLB thay vì dùng hình khối dự phòng");
        if (worker != null)
        {
            var renderers = worker.GetComponentsInChildren<Renderer>();
            Check(renderers.Length > 0, "OldWorker có renderer đang hoạt động");
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                var head = Array.Find(worker.GetComponentsInChildren<Transform>(), t => t.name == "mixamorig:Head_06");
                Check(head != null && head.position.y - bounds.min.y > bounds.size.y * .7f &&
                    head.position.y < bounds.max.y, "Xương đầu nằm trong phần trên của mô hình đốc công");
                Check(Mathf.Abs(bounds.size.y - 1.75f) < 0.02f, $"Chiều cao đốc công {bounds.size.y:F3} m");
                Check(Mathf.Abs(bounds.min.y - worker.parent.position.y) < 0.02f, "Chân đốc công sát gốc thân");
            }
        }
        Check(Get("_npc") != null && Get("_worldBoard") != null && Get("_mapPanel") != null, "Có đốc công, bảng nhiệm vụ trong khu vực, sơ đồ");
        var prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var defShader = prim.GetComponent<Renderer>().sharedMaterial.shader;
        UnityEngine.Object.Destroy(prim);
        int bad = 0;
        foreach (var root in new[] { (GameObject)Get("_npc"), (GameObject)Get("_worldBoard") })
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial == null || r.sharedMaterial.shader == defShader && mgr.obstacleMaterial != null && mgr.obstacleMaterial.shader != defShader) bad++;
        Check(bad == 0, $"Đốc công và bảng nhiệm vụ dùng vật liệu có trong bản build (không bị hồng trên Web) – {bad} chi tiết sai");
        foreach (var r in ((GameObject)Get("_npc")).GetComponentsInChildren<Renderer>(true)) { W($"  Shader đốc công: {r.sharedMaterial?.shader?.name}"); break; }

        Call("OpenBook", 5);
        Check(GO("_bookPanel").activeSelf && Txt("_bookText").Contains("Nứt ray") && Txt("_bookText").Contains("Trình tự"), "Sổ tay mở đúng mục Nứt ray");
        Call("CloseBook");
        // sổ tay mở từ bảng chọn lỗi: đóng thì quay lại bảng chọn lỗi
        Call("StartMode", 2);
        GO("_briefPanel").SetActive(false);
        Pick(Defects[0]); Call("OpenPick", F(Defects[0], "part"));
        Call("OpenBookFromPick");
        Check(GO("_bookPanel").activeSelf && !(bool)Get("_pickOpen"), "Bảng kiểm tra → Sổ tay");
        Call("CloseBook");
        Check((bool)Get("_pickOpen") && GO("_inspectPanel").activeSelf, "Đóng sổ tay: quay lại đúng bảng kiểm tra");
        Call("ClosePick");

        Call("NpcReact", "Thử lời nói", true);
        Check(((TMPro.TextMeshPro)Get("_npcBubble")).text == "Thử lời nói", "Đốc công nói (bong bóng lời nói)");
        Call("OpenNpc");
        Call("NpcChoice", 1);
        Check(Txt("_npcAnswer").Length > 20, "Đốc công trả lời 'cần làm gì'");
        Call("CloseExtraPanels");

        var a = new RailPracticeManager.PracticeAssignment { id = 0, title = "Đề chạy thử", counts = new[] { 2, 0, 1, 0, 1, 1, 0, 1 }, seed = 424242, time_limit_min = 5 };
        Set("_latestAssign", a);
        Call("StartMode", 5);
        var first = new List<string>();
        foreach (var d in Defects) first.Add($"{F(F(d, "part"), "module")}:{F(F(d, "part"), "index")}:{F(d, "type")}:{F(d, "variant")}");
        Check(Defects.Count == 6, $"Bài được giao: đủ 6 lỗi theo đề");
        Call("StartMode", 5);
        var second = new List<string>();
        foreach (var d in Defects) second.Add($"{F(F(d, "part"), "module")}:{F(F(d, "part"), "index")}:{F(d, "type")}:{F(d, "variant")}");
        Check(string.Join("|", first) == string.Join("|", second), "Bài được giao: mọi sinh viên cùng một bộ lỗi");
        Call("UpdateHud"); Call("UpdateAssignmentTimer");
        Check(Txt("_hud").Contains("Bài được giao") && Txt("_hud").Contains("Còn"), "Thanh trên hiện tên bài được giao và thời gian còn lại");
        foreach (var d in Defects) Survey(d, (RailPracticeManager.Defect)F(d, "type"));
        Call("Submit");
        Check((int)Call("Best", 5) == 100 && !(bool)Get("_assignActive"), "Nộp bài được giao đúng hết: 100 điểm");

        Set("_draftCounts", new[] { 0, 0, 0, 0, 0, 0, 0, 0 });
        Call("CycleDraft", 0); Call("CycleDraft", 0); Call("CycleDraft", 5);
        Check(Txt("_assignText").Contains("Tổng:</b> 3 lỗi"), "Bảng ra đề: cộng đúng số lỗi");

        Call("FindPlayer");
        var player = Get("_player") as Component;
        if (player == null) W("  (không có nhân vật trong Play mode – bỏ qua thử dịch chuyển)");
        else
        {
            Call("TeleportChoice", 2);
            Vector3 p = player.transform.position;
            Check(Mathf.Abs(Vector3.Dot(p - mgr.origin, mgr.forward) - mgr.length * 0.5f) < 2f, "Dịch chuyển tới giữa đường phải");
        }

        RailPracticeManager.SkipToolAnimation = false;
        bool doneCalled = false;
        Call("PlayToolAction", 3, mgr.origin, (Action)(() => doneCalled = true));
        var cam = Camera.main;
        Check(cam == null || ((bool)Get("_toolBusy") && cam.transform.Find("DungCu") != null && !doneCalled), "Sửa chữa có cầm dụng cụ, chờ thao tác xong mới áp dụng");
        RailPracticeManager.SkipToolAnimation = true;
    }

    // ---------------- Ảnh chụp ----------------
    static int shot, shotFrame;
    static void Shots()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Shots; return; }
        if (++shotFrame < 20) return;
        shotFrame = 0;
        string dir = Path.Combine(Root, "Logs");
        try
        {
            switch (shot)
            {
                case 0:
                    var npc = (GameObject)Get("_npc");
                    if (npc != null)
                    {
                        var target = npc.transform.position + Vector3.up * 1.05f;
                        var plate = (Transform)Get("_nameplate");
                        var rotation = plate.rotation;
                        plate.rotation = Quaternion.LookRotation(-npc.transform.forward);
                        try { Render(Path.Combine(dir, "rp_doccong.png"), target + npc.transform.forward * 2.3f, target, false); }
                        finally { plate.rotation = rotation; }
                    }
                    Set("_toolBusy", false);
                    Call("StartMode", 1); // bài hướng dẫn: đủ 8 loại lỗi theo thứ tự
                    break;
                case 1: Pick(Defects[0]); Call("OpenPick", F(Defects[0], "part")); break;
                case 2: SaveInspect(Path.Combine(dir, "rp_loi1_matkep.png")); CloseUp(dir, "rp_xa1_matkep.png", 0); Call("ClosePick"); break;
                case 3: Pick(Defects[1]); Call("OpenPick", F(Defects[1], "part")); break;
                case 4: SaveInspect(Path.Combine(dir, "rp_loi2_keplech.png")); CloseUp(dir, "rp_xa2_keplech.png", 1); Call("ClosePick"); break;
                case 5: Pick(Defects[2]); Call("OpenPick", F(Defects[2], "part")); break;
                case 6: SaveInspect(Path.Combine(dir, "rp_loi3_thieubulong.png")); CloseUp(dir, "rp_xa3_thieubulong.png", 2); Call("ClosePick"); break;
                case 7: Pick(Defects[3]); Call("OpenPick", F(Defects[3], "part")); break;
                case 8: SaveInspect(Path.Combine(dir, "rp_loi4_bulonglong.png")); CloseUp(dir, "rp_xa4_bulonglong.png", 3); Call("ClosePick"); break;
                case 9: Pick(Defects[4]); Call("OpenPick", F(Defects[4], "part")); break;
                case 10: SaveInspect(Path.Combine(dir, "rp_loi5_demxo.png")); CloseUp(dir, "rp_xa5_demxo.png", 4); Call("ClosePick"); break;
                case 11: Pick(Defects[5]); Call("OpenPick", F(Defects[5], "part")); break;
                case 12: SaveInspect(Path.Combine(dir, "rp_loi6_nutray.png")); CloseUp(dir, "rp_xa6_nutray.png", 5); Call("ClosePick"); break;
                case 13: Pick(Defects[6]); Call("OpenPick", F(Defects[6], "part")); break;
                case 14: SaveInspect(Path.Combine(dir, "rp_loi7_sutme.png")); CloseUp(dir, "rp_xa7_sutme.png", 6); Call("ClosePick"); break;
                case 15: Pick(Defects[7]); Call("OpenPick", F(Defects[7], "part")); break;
                case 16: SaveInspect(Path.Combine(dir, "rp_loi8_vatcan.png")); CloseUp(dir, "rp_xa8_vatcan.png", 7); Call("ClosePick"); break;
                case 17: Call("ShowMenu", true); break;
                case 18: Render(Path.Combine(dir, "rp_ui_bangnhiemvu.png"), Eye(0, 2f), Look(0), true); break;
                case 19: Call("ShowMenu", false); GO("_briefPanel").SetActive(false); Pick(Defects[0]); Call("OpenPick", F(Defects[0], "part")); Call("UseTool", 0); Call("TakeDetailPhoto"); break;
                case 20: Render(Path.Combine(dir, "rp_ui_kiemtra.png"), Eye(0, 1.3f), Look(0), true); break;
                case 21: Call("OpenTypeChoice"); Call("ChooseDefect", (RailPracticeManager.Defect)F(Defects[0], "type")); Set("_pendingSev", 1); Set("_pendingProp", 0); Call("RefreshConfirm"); break;
                case 22: Render(Path.Combine(dir, "rp_ui_xacnhan.png"), Eye(0, 1.3f), Look(0), true); break;
                case 23: Call("ClosePick"); Call("StartMode", 2); break;
                case 24: Render(Path.Combine(dir, "rp_ui_phieugiao.png"), Eye(0, 2f), Look(0), true); break;
                case 25: GO("_briefPanel").SetActive(false); Survey(Defects[0], (RailPracticeManager.Defect)F(Defects[0], "type")); Call("TakeWidePhoto"); Call("OpenDossier"); break;
                case 26: Render(Path.Combine(dir, "rp_ui_hoso.png"), Eye(0, 2f), Look(0), true); break;
                case 27: Call("SubmitDossier"); break;
                case 28: Render(Path.Combine(dir, "rp_ui_ketqua.png"), Eye(0, 2f), Look(0), true); break;
                case 29: Call("ShowResult", true); GO("_resultPanel").SetActive(false); break;
                case 30: Render(Path.Combine(dir, "rp_ui_dangchoi.png"), Eye(0, 3f), Look(0), true); break;
                case 31: Call("StartMode", 3); Pick(Defects[0]); Call("ChooseRepair", 1); { var pr = Get("_proc"); pr.GetType().GetField("idx").SetValue(pr, 3); Call("EnterStep"); } break;
                case 32: Render(Path.Combine(dir, "rp_ui_quytrinh_lap.png"), Eye(0, 1.6f), Look(0), true); break;
                case 33: { var pr = Get("_proc"); pr.GetType().GetField("idx").SetValue(pr, 1); Call("EnterStep"); Call("OpenPrep"); } break;
                case 34: Render(Path.Combine(dir, "rp_ui_xedungcu.png"), Eye(0, 1.6f), Look(0), true); break;
                case 35: Call("CancelProcedure", false); break;
                default:
                    EditorApplication.update -= Shots;
                    Finish();
                    return;
            }
        }
        catch (Exception ex) { W("Lỗi khi chụp: " + ex.Message); EditorApplication.update -= Shots; Finish(); return; }
        shot++;
    }

    static Vector3 Look(int i) => (Vector3)F(Defects[Mathf.Min(i, Defects.Count - 1)], "point");
    static Vector3 Eye(int i, float back)
    {
        Vector3 p = Look(i);
        return p - mgr.forward * back + Vector3.up * 1.45f + Vector3.Cross(Vector3.up, mgr.forward) * 0.5f;
    }

    // Lỗi thứ i của bài hướng dẫn, nhìn từ khoảng 1,6 m như người đứng cạnh đường cúi nhìn
    static void CloseUp(string dir, string name, int i)
    {
        if (i >= Defects.Count) return;
        Render(Path.Combine(dir, name), Eye(i, 1.1f), Look(i), false);
    }

    static void SaveInspect(string path)
    {
        var rt = typeof(RailPracticeManager).GetField("_inspectRT", BF).GetValue(mgr) as RenderTexture;
        if (rt == null) return;
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.Destroy(tex);
    }

    static void Render(string path, Vector3 eye, Vector3 look, bool ui)
    {
        const int w = 1600, h = 900;
        var go = new GameObject("ChupThu");
        var cam = go.AddComponent<Camera>();
        cam.transform.position = eye;
        cam.transform.rotation = Quaternion.LookRotation(look - eye, Vector3.up);
        cam.fieldOfView = 60f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 600f;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        Canvas canvas = null; RenderMode old = RenderMode.ScreenSpaceOverlay;
        if (ui)
        {
            foreach (var c in mgr.GetComponentsInChildren<Canvas>(true)) if (c.isRootCanvas) { canvas = c; break; }
            if (canvas != null) { old = canvas.renderMode; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.5f; Canvas.ForceUpdateCanvases(); }
        }
        cam.Render();
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        if (canvas != null) { canvas.renderMode = old; canvas.worldCamera = null; }
        cam.targetTexture = null;
        UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(tex); UnityEngine.Object.Destroy(go);
    }
}
