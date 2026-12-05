using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Chạy thử tự động scene Thực hành bảo trì trong Play mode: gọi lần lượt 4 chế độ (khảo sát/bảo trì ×
/// hướng dẫn/ngẫu nhiên), giả lập thao tác đúng/sai, ghi kết quả và mọi lỗi Console vào Logs/RayPlaytest.txt,
/// rồi tự thoát Play mode. Bắt đầu bằng bước "playtest" của RayPipeline.
/// </summary>
[InitializeOnLoad]
public static class RayPlaytest
{
    const string Key = "RayPlaytest.Active";
    const string ScenePath = "Assets/ProjectLopHoc/Scenes/ThucHanhBaoTri.unity";
    static double t0;
    static bool started;
    static readonly StringBuilder errors = new StringBuilder();
    static int errorCount;

    static string OutPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "RayPlaytest.txt");

    static RayPlaytest()
    {
        if (SessionState.GetBool(Key, false) && EditorApplication.isPlayingOrWillChangePlaymode) Hook();
        EditorApplication.playModeStateChanged += st =>
        {
            if (st == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false)) Hook();
        };
    }

    internal static void Begin()
    {
        EditorSceneManager.SaveOpenScenes();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        File.WriteAllText(OutPath, $"[{DateTime.Now:HH:mm:ss}] Bắt đầu chạy thử (vào Play mode)\n");
        SessionState.SetBool(Key, true);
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
        if (errorCount <= 40)
        {
            string first = stack?.Split('\n').Length > 0 ? stack.Split('\n')[0] : "";
            errors.AppendLine($"  [{type}] {msg.Split('\n')[0]}  @ {first}");
        }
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
        catch (Exception ex) { W("LỖI KIỂM THỬ: " + ex); }
        W($"Lỗi/ngoại lệ trong Console khi chạy: {errorCount}");
        if (errors.Length > 0) W("\n" + errors);
        W("KẾT THÚC");
        Application.logMessageReceived -= OnLog;
        SessionState.SetBool(Key, false);
        EditorApplication.isPlaying = false;
    }

    // ------------------------------------------------------------------
    const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static RailPracticeManager mgr;
    static object Call(string name, params object[] a)
    {
        var m = typeof(RailPracticeManager).GetMethod(name, BF);
        if (m == null) throw new Exception("Không có hàm " + name);
        return m.Invoke(mgr, a);
    }
    static object Get(string f) => typeof(RailPracticeManager).GetField(f, BF).GetValue(mgr);
    static void Set(string f, object v) => typeof(RailPracticeManager).GetField(f, BF).SetValue(mgr, v);
    static object F(object o, string f) => o.GetType().GetField(f, BF).GetValue(o);
    static IList Defects => (IList)Get("_defects");

    static void Pick(object d)
    {
        Set("_pickPart", F(d, "part"));
        Set("_pickPoint", (Vector3)F(d, "point"));
        Set("_pickOpen", true);
    }

    static void Check(bool ok, string what)
    {
        W((ok ? "  ĐẠT   " : "  LỖI   ") + what);
    }

    static void RunTests()
    {
        mgr = RailPracticeManager.Instance;
        if (mgr == null) { W("Không tìm thấy RailPracticeManager trong scene."); return; }
        W($"Có RailPracticeManager, {mgr.modules.Length} module.");

        // 1. Khảo sát – hướng dẫn
        Call("StartMode", 1);
        Check(Defects.Count == 8, $"Khảo sát HD: 8 lỗi mẫu (thực tế {Defects.Count})");
        int guard = 0;
        while (Call("CurrentStep") != null && guard++ < 20)
        {
            var cur = Call("CurrentStep");
            var type = (RailPracticeManager.Defect)F(cur, "type");
            // thử chọn sai loại trước, bước không được tăng
            int before = (int)Get("_step");
            Pick(cur); Call("ChooseDefect", (RailPracticeManager.Defect)(((int)type + 1) % 8));
            Check((int)Get("_step") == before, $"  chọn sai loại ở bước {before + 1} không qua bước");
            Pick(cur); Call("ChooseDefect", type);
        }
        Check((int)Get("_step") == 8, $"Khảo sát HD: hoàn thành 8/8 bước (bước = {Get("_step")})");

        // 2. Bảo trì – hướng dẫn
        Call("StartMode", 3);
        guard = 0;
        while (Call("CurrentStep") != null && guard++ < 20)
        {
            var cur = Call("CurrentStep");
            var type = (RailPracticeManager.Defect)F(cur, "type");
            Pick(cur); Call("ChooseRepair", (int)type + 1);
        }
        int repaired = 0; foreach (var d in Defects) if ((bool)F(d, "repaired")) repaired++;
        Check(repaired == 8, $"Bảo trì HD: sửa đủ 8/8 lỗi (đã sửa {repaired})");

        // 3. Khảo sát ngẫu nhiên nhiều lượt: số lỗi, dạng lỗi, không ngoại lệ
        var seenVariants = new System.Collections.Generic.HashSet<string>();
        var counts = new System.Collections.Generic.List<int>();
        for (int r = 0; r < 12; r++)
        {
            Call("StartMode", 2);
            counts.Add(Defects.Count);
            foreach (var d in Defects) seenVariants.Add($"{F(d, "type")}:{F(d, "variant")}");
        }
        Check(counts.TrueForAll(c => c >= 5 && c <= 8), $"Khảo sát NN: số lỗi mỗi lượt trong 5–8 ({string.Join(",", counts)})");
        W($"  Đã gặp {seenVariants.Count}/25 dạng lỗi qua 12 lượt.");

        // 4. Khảo sát ngẫu nhiên + nộp bài: đúng hết trừ 1 sai loại + 1 bỏ sót
        Call("StartMode", 2);
        int n = Defects.Count;
        for (int i = 0; i < n - 1; i++)
        {
            var d = Defects[i];
            var type = (RailPracticeManager.Defect)F(d, "type");
            Pick(d); Call("ChooseDefect", i == 0 ? (RailPracticeManager.Defect)(((int)type + 1) % 8) : type);
        }
        Call("Submit");
        Check((bool)Get("_haveReport"), "Nộp khảo sát: đã có phiếu báo cáo");

        // 5. Bảo trì theo phiếu
        Call("StartMode", 4);
        Check(Convert.ToInt32(Get("_phase")) == 1, "Vào được Bảo trì theo phiếu");
        // thử biện pháp sai trên lỗi đầu, rồi sửa đúng tất cả
        var d0 = Defects[0];
        Pick(d0); Call("ChooseRepair", ((int)(RailPracticeManager.Defect)F(d0, "type") + 1) % 8 + 1);
        Check((int)Get("_repairWrong") == 1, "Biện pháp sai bị tính 1 lần");
        foreach (var d in Defects)
        {
            Pick(d); Call("ChooseRepair", (int)(RailPracticeManager.Defect)F(d, "type") + 1);
        }
        repaired = 0; foreach (var d in Defects) if ((bool)F(d, "repaired")) repaired++;
        Check(repaired == n, $"Bảo trì theo phiếu: sửa được {repaired}/{n} lỗi (kể cả lỗi bỏ sót)");
        Call("FinishRepair");
        Check((bool)Get("_repairDone"), $"Nghiệm thu xong, điểm {Get("_repairScore")}");
        W("  Thanh tiến độ: " + ((TMPro.TextMeshProUGUI)Get("_progText")).text);
    }
}
